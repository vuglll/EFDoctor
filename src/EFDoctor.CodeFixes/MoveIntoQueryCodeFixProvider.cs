using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EFDoctor.CodeFixes;

// EFD004: the operator applied to a materialized query moves before the materializer, so EF Core
// composes it into SQL: `source.ToList().Where(p)` becomes `source.Where(p).ToList()`.
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MoveIntoQueryCodeFixProvider))]
[Shared]
public sealed class MoveIntoQueryCodeFixProvider : CodeFixProvider
{
    public const string DiagnosticId = "EFD004";

    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(DiagnosticId);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            if (!TryGetRewrite(root, diagnostic, model, context.CancellationToken, out var consumer, out var replacement))
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Move into the query",
                    _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(consumer, replacement))),
                    equivalenceKey: nameof(MoveIntoQueryCodeFixProvider)),
                diagnostic);
        }
    }

    private static bool TryGetRewrite(
        SyntaxNode root,
        Diagnostic diagnostic,
        SemanticModel model,
        CancellationToken cancellationToken,
        out InvocationExpressionSyntax consumer,
        out ExpressionSyntax replacement)
    {
        consumer = null!;
        replacement = null!;
        var materializer = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
            .AncestorsAndSelf()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault(static candidate => candidate.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToList" or "ToArray" or "ToListAsync" or "ToArrayAsync" });
        if (materializer?.Expression is not MemberAccessExpressionSyntax { Expression: var source } materializerAccess)
        {
            return false;
        }

        var isAsync = materializerAccess.Name.Identifier.ValueText.EndsWith("Async", System.StringComparison.Ordinal);

        // The materialized value: `source.ToList()`, or `(await source.ToListAsync())`.
        ExpressionSyntax value = materializer;
        if (isAsync)
        {
            if (value.Parent is not AwaitExpressionSyntax awaited || awaited.Parent is not ParenthesizedExpressionSyntax parenthesized)
            {
                return false;
            }

            value = parenthesized;
        }

        if (value.Parent is not MemberAccessExpressionSyntax { Name: var operatorName } operatorAccess
            || operatorAccess.Expression != value
            || operatorAccess.Parent is not InvocationExpressionSyntax call
            || call.Expression != operatorAccess
            || BreaksOnTypeChange(call, operatorName.Identifier.ValueText, model, cancellationToken))
        {
            return false;
        }

        // `source.Operator(args)`, then the materializer with its own arguments.
        var moved = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, source.WithoutTrailingTrivia(), operatorName.WithoutTrivia()),
            call.ArgumentList);
        ExpressionSyntax result = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, moved, materializerAccess.Name.WithoutTrivia()),
            materializer.ArgumentList);
        if (isAsync)
        {
            result = SyntaxFactory.AwaitExpression(result);
            if (call.Parent is MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or ConditionalAccessExpressionSyntax)
            {
                result = SyntaxFactory.ParenthesizedExpression(result);
            }
        }

        consumer = call;
        replacement = result.WithTriviaFrom(call);
        return true;
    }

    // The fixed expression is the materialized `List<T>` or `T[]` instead of the operator's
    // `IEnumerable<T>` or `IOrderedEnumerable<T>`.
    private static bool BreaksOnTypeChange(InvocationExpressionSyntax call, string operatorName, SemanticModel model, CancellationToken cancellationToken)
    {
        if (operatorName is "OrderBy" or "OrderByDescending")
        {
            if (call.Parent is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ThenBy" or "ThenByDescending" }
                || model.GetTypeInfo(call, cancellationToken).ConvertedType is INamedTypeSymbol { Name: "IOrderedEnumerable" })
            {
                return true;
            }
        }

        // `var result = …;` gets the new type, so a later `result = other;` may no longer compile.
        if (call.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            && declarator.Parent is VariableDeclarationSyntax { Type.IsVar: true }
            && model.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol local)
        {
            var body = declarator.Ancestors().FirstOrDefault(static node => node is BlockSyntax or ArrowExpressionClauseSyntax);
            return body is not null
                && body.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(assignment =>
                    SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol, local));
        }

        return false;
    }
}
