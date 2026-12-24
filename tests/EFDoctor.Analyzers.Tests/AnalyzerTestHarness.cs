using System.Collections.Immutable;
using System.Reflection;
using EFDoctor.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EFDoctor.Analyzers.Tests;

internal static class AnalyzerTestHarness
{
    private static readonly HashSet<string> OptionalProviderAssemblyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.EntityFrameworkCore.SqlServer.dll",
        "Npgsql.EntityFrameworkCore.PostgreSQL.dll",
        "Pomelo.EntityFrameworkCore.MySql.dll",
    };

    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        bool includeEntityFramework = true,
        bool includeRelational = false,
        bool includeSqlServer = false,
        bool includeNpgsql = false,
        bool includeMySql = false,
        ReportDiagnostic? configuredSeverity = null,
        DiagnosticAnalyzer? analyzer = null,
        string diagnosticId = SaveChangesInLoopAnalyzer.DiagnosticId,
        IReadOnlyDictionary<string, string>? globalOptions = null,
        bool includeTestFramework = false)
    {
        var compilation = CreateCompilation(source, includeEntityFramework, includeRelational, includeSqlServer, includeNpgsql, includeMySql, configuredSeverity, diagnosticId, includeTestFramework);
        var analyzerOptions = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new GlobalOptionsProvider(globalOptions)),
            onAnalyzerException: null,
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);

        return await compilation
            .WithAnalyzers(ImmutableArray.Create(analyzer ?? new SaveChangesInLoopAnalyzer()), analyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
    }

    // Separates the sources of several syntax trees in one fixture string.
    internal const string TreeSeparator = "\n//---- next tree ----\n";

    // AutoMapper's two ProjectTo forms, declared in source so tests need no AutoMapper package.
    // Append it to a fixture as its own tree: `source + AnalyzerTestHarness.AutoMapperStub`.
    internal const string AutoMapperStub = TreeSeparator + """
        namespace AutoMapper
        {
            public interface IConfigurationProvider { }

            public interface IMapper
            {
                IConfigurationProvider ConfigurationProvider { get; }

                System.Linq.IQueryable<TDestination> ProjectTo<TDestination>(
                    System.Linq.IQueryable source,
                    object parameters = null,
                    params System.Linq.Expressions.Expression<System.Func<TDestination, object>>[] membersToExpand);
            }
        }

        namespace AutoMapper.QueryableExtensions
        {
            public static class Extensions
            {
                public static System.Linq.IQueryable<TDestination> ProjectTo<TDestination>(
                    this System.Linq.IQueryable source,
                    AutoMapper.IConfigurationProvider configuration,
                    params System.Linq.Expressions.Expression<System.Func<TDestination, object>>[] membersToExpand) =>
                    throw new System.NotSupportedException();
            }
        }

        namespace Mapster
        {
            public sealed class TypeAdapterConfig { }

            public static class Extensions
            {
                public static System.Linq.IQueryable<TDestination> ProjectToType<TDestination>(this System.Linq.IQueryable source, TypeAdapterConfig config = null) =>
                    throw new System.NotSupportedException();
            }
        }

        namespace Unrelated
        {
            public static class Projections
            {
                public static System.Linq.IQueryable<TDestination> ProjectTo<TDestination>(this System.Linq.IQueryable source) =>
                    throw new System.NotSupportedException();
            }
        }
        """;

    // Analyzes several source files as one compilation, for rules that join information across files.
    public static Task<ImmutableArray<Diagnostic>> AnalyzeTreesAsync(
        IEnumerable<string> sources,
        bool includeRelational = false,
        DiagnosticAnalyzer? analyzer = null,
        string diagnosticId = SaveChangesInLoopAnalyzer.DiagnosticId) =>
        AnalyzeAsync(string.Join(TreeSeparator, sources), includeRelational: includeRelational, analyzer: analyzer, diagnosticId: diagnosticId);

    public static ImmutableArray<Diagnostic> GetCompilationDiagnostics(
        string source,
        bool includeEntityFramework = true,
        bool includeRelational = false,
        bool includeSqlServer = false,
        bool includeNpgsql = false,
        bool includeMySql = false)
    {
        return CreateCompilation(source, includeEntityFramework, includeRelational, includeSqlServer, includeNpgsql, includeMySql, null, SaveChangesInLoopAnalyzer.DiagnosticId, includeTestFramework: false)
            .GetDiagnostics();
    }

    public static string ContextSource(string member, string additionalTypes = "") => $$"""
        using System;
        using System.Collections.Generic;
        using System.Diagnostics.CodeAnalysis;
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;

        sealed class TestContext : DbContext
        {
        }

        {{additionalTypes}}

        static class Subject
        {
            {{member}}

            private static async IAsyncEnumerable<int> Stream()
            {
                await Task.Yield();
                yield return 1;
            }
        }
        """;

    public static string SnapshotSource(string body, string additionalTypes = "", bool generated = true) => $$"""
        {{(generated ? "// <auto-generated />" : string.Empty)}}
        using System;
        using System.Diagnostics.CodeAnalysis;
        using Microsoft.EntityFrameworkCore;
        using Microsoft.EntityFrameworkCore.Infrastructure;

        sealed class TestContext : DbContext
        {
        }

        {{additionalTypes}}

        sealed class TestSnapshot : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
                {{body}}
            }
        }
        """;

    // The test host's own assemblies include the test framework, and a compilation that references
    // one is a test project, which the analyzers skip. Fixtures stand for production code.
    private static IEnumerable<MetadataReference> TrustedPlatformReferences(bool includeTestFramework)
    {
        var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            ?? throw new InvalidOperationException("Trusted platform assemblies are unavailable.");
        return paths
            .Where(static path => !OptionalProviderAssemblyNames.Contains(Path.GetFileName(path)))
            .Where(path => includeTestFramework || !IsTestFrameworkAssembly(Path.GetFileNameWithoutExtension(path)))
            .Select(static path => MetadataReference.CreateFromFile(path));
    }

    private static bool IsTestFrameworkAssembly(string name) =>
        name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Microsoft.VisualStudio.TestPlatform", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Microsoft.TestPlatform", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("testhost", StringComparison.OrdinalIgnoreCase);

    private sealed class GlobalOptionsProvider(IReadOnlyDictionary<string, string>? values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(values);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options(null);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(null);

        private sealed class Options(IReadOnlyDictionary<string, string>? values) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                value = string.Empty;
                return values is not null && values.TryGetValue(key, out value!);
            }
        }
    }

    internal static CSharpCompilation CreateCompilation(
        string source,
        bool includeEntityFramework,
        bool includeRelational,
        bool includeSqlServer,
        bool includeNpgsql,
        bool includeMySql,
        ReportDiagnostic? configuredSeverity,
        string diagnosticId,
        bool includeTestFramework = false)
    {
        var syntaxTrees = source.Split(TreeSeparator)
            .Select(static (text, index) => CSharpSyntaxTree.ParseText(
                text,
                new CSharpParseOptions(LanguageVersion.Preview),
                path: index == 0 ? "/tests/Fixture.cs" : $"/tests/Fixture{index}.cs"))
            .ToArray();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithNullableContextOptions(NullableContextOptions.Enable);
        if (configuredSeverity is not null)
        {
            options = options.WithSpecificDiagnosticOptions(
                new Dictionary<string, ReportDiagnostic>
                {
                    [diagnosticId] = configuredSeverity.Value,
                });
        }

        var references = TrustedPlatformReferences(includeTestFramework).ToList();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (includeEntityFramework)
        {
            AddAssemblyAndDependencies(typeof(DbContext).Assembly, references, visited);
        }

        if (includeRelational || includeSqlServer || includeNpgsql || includeMySql)
        {
            AddAssemblyAndDependencies(typeof(ModelSnapshot).Assembly, references, visited);
        }

        if (includeSqlServer)
        {
            AddAssemblyAndDependencies(typeof(SqlServerDbContextOptionsExtensions).Assembly, references, visited);
        }

        if (includeNpgsql)
        {
            AddAssemblyAndDependencies(typeof(NpgsqlDbContextOptionsBuilderExtensions).Assembly, references, visited);
        }

        if (includeMySql)
        {
            AddAssemblyAndDependencies(typeof(MySqlDbContextOptionsBuilderExtensions).Assembly, references, visited);
        }

        return CSharpCompilation.Create(
            "AnalyzerFixture",
            syntaxTrees,
            references,
            options);
    }

    private static void AddAssemblyAndDependencies(
        Assembly assembly,
        ICollection<MetadataReference> references,
        ISet<string> visited)
    {
        if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location) || !visited.Add(assembly.FullName!))
        {
            return;
        }

        references.Add(MetadataReference.CreateFromFile(assembly.Location));
        foreach (var name in assembly.GetReferencedAssemblies())
        {
            try
            {
                AddAssemblyAndDependencies(Assembly.Load(name), references, visited);
            }
            catch (FileNotFoundException)
            {
                // A compilation only needs the dependencies reachable in the local test runtime.
            }
        }
    }
}
