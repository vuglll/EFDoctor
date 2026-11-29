using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EFDoctor.CodeFixes;

// EFD026: `Update` on an entity the context already tracks is removed; the change tracker
// already sees the changes.
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RemoveUpdateCodeFixProvider))]
[Shared]
public sealed class RemoveUpdateCodeFixProvider : CodeFixProvider
{
    public const string DiagnosticId = "EFD026";

    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(DiagnosticId);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            if (!TryGetStatement(root, diagnostic, out var statement))
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Remove the Update call",
                    _ => Task.FromResult(context.Document.WithSyntaxRoot(Remove(root, statement))),
                    equivalenceKey: nameof(RemoveUpdateCodeFixProvider)),
                diagnostic);
        }
    }

    // Removes the statement with its own line, and moves any comments before it onto the next
    // token, so the code reads as if the line had never been there.
    private static SyntaxNode Remove(SyntaxNode root, ExpressionStatementSyntax statement)
    {
        var leading = statement.GetLeadingTrivia();
        var comments = leading.Any(static trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            ? leading.Reverse().SkipWhile(static trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse().ToList()
            : new List<SyntaxTrivia>();
        var target = new SyntaxAnnotation();
        var annotation = new SyntaxAnnotation();
        var annotated = root.ReplaceSyntax(
            new SyntaxNode[] { statement },
            (original, _) => original.WithAdditionalAnnotations(target),
            new[] { statement.GetLastToken().GetNextToken() },
            (original, _) => original.WithAdditionalAnnotations(annotation),
            Enumerable.Empty<SyntaxTrivia>(),
            (original, _) => original);
        var removed = annotated.RemoveNode(annotated.GetAnnotatedNodes(target).Single(), SyntaxRemoveOptions.KeepUnbalancedDirectives)!;
        if (comments.Count == 0)
        {
            return removed;
        }

        var token = removed.GetAnnotatedTokens(annotation).Single();
        return removed.ReplaceToken(token, token.WithLeadingTrivia(comments.Concat(token.LeadingTrivia)));
    }

    // The statement `x.Update(entity);` itself, when it sits in a block or switch section, so
    // removing it leaves valid code with the same structure.
    private static bool TryGetStatement(SyntaxNode root, Diagnostic diagnostic, out ExpressionStatementSyntax statement)
    {
        statement = null!;
        var invocation = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
            .AncestorsAndSelf()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault();
        if (invocation?.Parent is not ExpressionStatementSyntax expressionStatement
            || expressionStatement.Parent is not (BlockSyntax or SwitchSectionSyntax))
        {
            return false;
        }

        statement = expressionStatement;
        return true;
    }
}
