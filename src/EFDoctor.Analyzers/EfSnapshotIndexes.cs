using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EFDoctor.Analyzers;

// The indexes and keys of model snapshots in other projects, for EFD036. A snapshot often lives in
// a migrations project apart from the queries, so the `efdoctor` CLI reads every snapshot in a scan
// and passes the others to each project through a global analyzer option.
public static class EfSnapshotIndexes
{
    public const string SnapshotIndexesOption = "efdoctor.snapshot_indexes";

    private const string ModelSnapshotMetadataName = "Microsoft.EntityFrameworkCore.Infrastructure.ModelSnapshot";

    // Separators that can't occur in a C# type or property name.
    private const char SnapshotSeparator = '\u001E';
    private const char EntitySeparator = '\u001D';
    private const char FieldSeparator = '\u001F';
    private const char ColumnSeparator = '\u001C';

    // One serialized entry per snapshot in the compilation.
    public static ImmutableArray<string> Collect(Compilation compilation, CancellationToken cancellationToken)
    {
        var modelSnapshot = compilation.GetTypeByMetadataName(ModelSnapshotMetadataName);
        if (modelSnapshot is null)
        {
            return ImmutableArray<string>.Empty;
        }

        var entries = ImmutableArray.CreateBuilder<string>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var root = tree.GetRoot(cancellationToken);
            SemanticModel? model = null;
            foreach (var declaration in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (declaration.Identifier.ValueText != "BuildModel")
                {
                    continue;
                }

                model ??= compilation.GetSemanticModel(tree);
                if (model.GetDeclaredSymbol(declaration, cancellationToken) is not IMethodSymbol method
                    || !MissingForeignKeyIndexAnalyzer.IsSnapshotBuildModel(method, modelSnapshot)
                    || model.GetOperation(declaration, cancellationToken) is not { } body)
                {
                    continue;
                }

                var collector = new MissingForeignKeyIndexAnalyzer.SnapshotCollector();
                collector.Visit(body);
                entries.Add(Serialize(method.ContainingType.Name, collector.Entities));
            }
        }

        return entries.ToImmutable();
    }

    public static string Join(IEnumerable<string> entries) => string.Join(SnapshotSeparator.ToString(), entries);

    // The snapshots passed in the analyzer option, or none.
    internal static IEnumerable<(string Name, IReadOnlyDictionary<string, MissingForeignKeyIndexAnalyzer.EntityRecord> Entities)> FromOptions(AnalyzerConfigOptions globalOptions)
    {
        if (!globalOptions.TryGetValue(SnapshotIndexesOption, out var value) || string.IsNullOrEmpty(value))
        {
            yield break;
        }

        foreach (var entry in value.Split(SnapshotSeparator))
        {
            if (TryParse(entry, out var snapshot))
            {
                yield return snapshot;
            }
        }
    }

    // `name ␝ entity ␟ base ␟ inconclusive ␟ set ␜ set …`, where each set lists its columns
    // joined by commas; only the leading column of a set is ever read.
    private static string Serialize(string name, IReadOnlyDictionary<string, MissingForeignKeyIndexAnalyzer.EntityRecord> entities)
    {
        var builder = new StringBuilder(name);
        foreach (var pair in entities.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            builder.Append(EntitySeparator)
                .Append(pair.Key).Append(FieldSeparator)
                .Append(pair.Value.BaseEntityName).Append(FieldSeparator)
                .Append(pair.Value.IsCoverageInconclusive ? '1' : '0').Append(FieldSeparator)
                .Append(string.Join(ColumnSeparator.ToString(), pair.Value.CoveringPropertySets.Select(static set => set[0])));
        }

        return builder.ToString();
    }

    private static bool TryParse(string entry, out (string Name, IReadOnlyDictionary<string, MissingForeignKeyIndexAnalyzer.EntityRecord> Entities) snapshot)
    {
        var parts = entry.Split(EntitySeparator);
        var entities = new Dictionary<string, MissingForeignKeyIndexAnalyzer.EntityRecord>(StringComparer.Ordinal);
        snapshot = (parts[0], entities);
        if (parts[0].Length == 0)
        {
            return false;
        }

        foreach (var part in parts.Skip(1))
        {
            var fields = part.Split(FieldSeparator);
            if (fields.Length != 4 || fields[0].Length == 0)
            {
                return false;
            }

            var record = new MissingForeignKeyIndexAnalyzer.EntityRecord
            {
                BaseEntityName = fields[1].Length == 0 ? null : fields[1],
                IsCoverageInconclusive = fields[2] == "1",
            };
            foreach (var column in fields[3].Split(new[] { ColumnSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                record.CoveringPropertySets.Add(ImmutableArray.Create(column));
            }

            entities[fields[0]] = record;
        }

        return true;
    }
}
