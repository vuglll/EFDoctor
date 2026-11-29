using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EFDoctor.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SaveChangesInLoopAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "EFD001";
    public const string RuleTitle = "SaveChanges executed inside a loop";
    public const string Confidence = "high";
    public const string Impact = "Saving within a loop can create repeated database round trips and prevent effective batching.";
    public const string Remediation = "Consider collecting changes and saving once after the loop. Retain per-item saves when intentional per-item transactions, immediate generated-key requirements, partial-failure boundaries, or strict consistency requirements justify them.";
    public const string DocumentationKey = "EFD001";

    public const string ConfidenceProperty = DiagnosticPropertyNames.Confidence;
    public const string EvidenceProperty = DiagnosticPropertyNames.Evidence;
    public const string ImpactProperty = DiagnosticPropertyNames.LikelyImpact;
    public const string RemediationProperty = DiagnosticPropertyNames.SuggestedRemediation;
    public const string DocumentationProperty = DiagnosticPropertyNames.DocumentationReference;

    private const string DbContextMetadataName = "Microsoft.EntityFrameworkCore.DbContext";
    private const string Message = "This EF Core save executes inside a loop and may cause repeated database round trips";

    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        RuleTitle,
        Message,
        "Performance",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Reports semantically resolved EF Core SaveChanges calls that execute once per item in supported loop bodies; loops that save once per chunk, page, or threshold-flushed batch are not reported.",
        helpLinkUri: EfHelpLinks.For(DiagnosticId));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(StartCompilation);
    }

    private static void StartCompilation(CompilationStartAnalysisContext context)
    {
        if (!EfAnalysisScope.Includes(context.Options, context.Compilation))
        {
            return;
        }

        var dbContext = context.Compilation.GetTypeByMetadataName(DbContextMetadataName);
        if (dbContext is null)
        {
            return;
        }

        context.RegisterOperationAction(
            operationContext => AnalyzeInvocation(operationContext, dbContext),
            OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol dbContext)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsEfCoreSaveMethod(invocation.TargetMethod, dbContext))
        {
            return;
        }

        if (invocation.SemanticModel is not { } model
            || FindEnclosingLoop(invocation.Syntax, model, context.CancellationToken) is not { } loop
            || SavesOncePerBatch(loop, invocation.Syntax, model, context.CancellationToken))
        {
            return;
        }

        var method = invocation.TargetMethod.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
        var loopKind = GetLoopKind(loop);
        var properties = ImmutableDictionary<string, string?>.Empty
            .Add(DiagnosticPropertyNames.Confidence, Confidence)
            .Add(DiagnosticPropertyNames.Evidence, $"Invocation resolves to '{method}' and is lexically inside a {loopKind} loop.")
            .Add(DiagnosticPropertyNames.LikelyImpact, Impact)
            .Add(DiagnosticPropertyNames.SuggestedRemediation, Remediation)
            .Add(DiagnosticPropertyNames.DocumentationReference, DocumentationKey);

        context.ReportDiagnostic(EfDiagnostic.Create(Rule, invocation.Syntax.GetLocation(), properties));
    }

    private static bool IsEfCoreSaveMethod(IMethodSymbol method, INamedTypeSymbol dbContext)
    {
        if (method.IsStatic || (method.Name != "SaveChanges" && method.Name != "SaveChangesAsync"))
        {
            return false;
        }

        for (IMethodSymbol? candidate = method; candidate is not null; candidate = candidate.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate.ContainingType.OriginalDefinition, dbContext))
            {
                return true;
            }
        }

        return false;
    }

    private static SyntaxNode? FindEnclosingLoop(SyntaxNode invocation, SemanticModel model, CancellationToken cancellationToken)
    {
        for (var current = invocation.Parent; current is not null; current = current.Parent)
        {
            if (IsSupportedLoop(current)
                && !IteratesOptionalValue(current, model, cancellationToken)
                && !IsRetryLoop(current, invocation, model, cancellationToken))
            {
                return current;
            }

            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or BaseMethodDeclarationSyntax or AccessorDeclarationSyntax)
            {
                return null;
            }
        }

        return null;
    }

    // `foreach (var order in maybeOrder)` over an option type, such as LanguageExt's `Option<T>`,
    // runs at most once: it's how such code writes "if found". It isn't repetition, so the search
    // goes on to an enclosing loop.
    private static bool IteratesOptionalValue(SyntaxNode loop, SemanticModel model, CancellationToken cancellationToken) =>
        loop is CommonForEachStatementSyntax forEach
        && model.GetTypeInfo(forEach.Expression, cancellationToken).Type is INamedTypeSymbol { Arity: 1 } type
        && OptionTypeNames.Contains(type.Name);

    private static readonly ImmutableHashSet<string> OptionTypeNames = ImmutableHashSet.Create("Option", "Maybe", "Optional");

    // A loop that only retries the same save: the save is guarded by a try/catch, the loop ends
    // once it succeeds, and an attempt counter compared with a constant bounds it. It saves the
    // same unit of work again only after a failure, so the search goes on to an enclosing loop.
    private static bool IsRetryLoop(SyntaxNode loop, SyntaxNode save, SemanticModel model, CancellationToken cancellationToken)
    {
        if (loop is not (WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax)
            || GetGuardingTry(save, loop) is not { } guard)
        {
            return false;
        }

        var condition = loop switch
        {
            WhileStatementSyntax @while => @while.Condition,
            DoStatementSyntax @do => @do.Condition,
            ForStatementSyntax @for => @for.Condition,
            _ => null,
        };

        return EndsOnSuccess(guard, save, condition, model, cancellationToken)
            && IsBoundedByConstant(loop, guard, condition, model, cancellationToken);
    }

    // The nearest try statement whose try block contains the save, when it has a catch clause and
    // sits directly in this loop, with no other loop in between.
    private static TryStatementSyntax? GetGuardingTry(SyntaxNode save, SyntaxNode loop)
    {
        for (var current = save; current.Parent is { } parent && parent != loop; current = parent)
        {
            if (IsSupportedLoop(parent))
            {
                return null;
            }

            if (parent is TryStatementSyntax @try && @try.Block == current)
            {
                return @try.Catches.Count > 0 ? @try : null;
            }
        }

        return null;
    }

    private static bool EndsOnSuccess(
        TryStatementSyntax guard,
        SyntaxNode save,
        ExpressionSyntax? condition,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var statements = guard.Block.Statements;
        var index = IndexOfStatementContaining(statements, save);
        if (index < 0)
        {
            return false;
        }

        if (statements[index] is ReturnStatementSyntax)
        {
            return true;
        }

        for (var next = index + 1; next < statements.Count; next++)
        {
            switch (statements[next])
            {
                case BreakStatementSyntax:
                case ReturnStatementSyntax:
                    return true;
                case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
                    when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                        && assignment.Right.IsKind(SyntaxKind.TrueLiteralExpression)
                        && model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is ILocalSymbol { Type.SpecialType: SpecialType.System_Boolean } flag
                        && condition is not null
                        && ConditionRequiresFalse(condition, flag, model, cancellationToken):
                    return true;
            }
        }

        return false;
    }

    private static int IndexOfStatementContaining(SyntaxList<StatementSyntax> statements, SyntaxNode node)
    {
        for (var index = 0; index < statements.Count; index++)
        {
            if (statements[index].Span.Contains(node.Span))
            {
                return index;
            }
        }

        return -1;
    }

    // `!flag` or `flag == false` as the condition or one of its top-level `&&` terms.
    private static bool ConditionRequiresFalse(ExpressionSyntax condition, ILocalSymbol flag, SemanticModel model, CancellationToken cancellationToken)
    {
        while (condition is ParenthesizedExpressionSyntax parenthesized)
        {
            condition = parenthesized.Expression;
        }

        return condition switch
        {
            BinaryExpressionSyntax conjunction when conjunction.IsKind(SyntaxKind.LogicalAndExpression) =>
                ConditionRequiresFalse(conjunction.Left, flag, model, cancellationToken)
                || ConditionRequiresFalse(conjunction.Right, flag, model, cancellationToken),
            PrefixUnaryExpressionSyntax negation when negation.IsKind(SyntaxKind.LogicalNotExpression) =>
                IsLocal(negation.Operand, flag, model, cancellationToken),
            BinaryExpressionSyntax equals when equals.IsKind(SyntaxKind.EqualsExpression) =>
                (IsLocal(equals.Left, flag, model, cancellationToken) && equals.Right.IsKind(SyntaxKind.FalseLiteralExpression))
                || (IsLocal(equals.Right, flag, model, cancellationToken) && equals.Left.IsKind(SyntaxKind.FalseLiteralExpression)),
            _ => false,
        };
    }

    private static bool IsLocal(ExpressionSyntax expression, ILocalSymbol local, SemanticModel model, CancellationToken cancellationToken) =>
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression, cancellationToken).Symbol, local);

    // An attempt counter, a local incremented in the loop, compared with a constant integer in
    // the loop condition, in a catch filter, or in an `if` inside a catch clause that throws.
    private static bool IsBoundedByConstant(
        SyntaxNode loop,
        TryStatementSyntax guard,
        ExpressionSyntax? condition,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var places = new List<SyntaxNode>();
        if (condition is not null)
        {
            places.Add(condition);
        }

        foreach (var @catch in guard.Catches)
        {
            if (@catch.Filter is { } filter)
            {
                places.Add(filter.FilterExpression);
            }

            places.AddRange(@catch.Block.DescendantNodes().OfType<IfStatementSyntax>()
                .Where(static @if => @if.Statement.DescendantNodesAndSelf().Any(static node => node is ThrowStatementSyntax or ThrowExpressionSyntax))
                .Select(static @if => @if.Condition));
        }

        return places
            .SelectMany(static place => place.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>())
            .Any(comparison => IsCounterBound(comparison, loop, model, cancellationToken));
    }

    private static bool IsCounterBound(BinaryExpressionSyntax comparison, SyntaxNode loop, SemanticModel model, CancellationToken cancellationToken)
    {
        if (!comparison.IsKind(SyntaxKind.LessThanExpression)
            && !comparison.IsKind(SyntaxKind.LessThanOrEqualExpression)
            && !comparison.IsKind(SyntaxKind.GreaterThanExpression)
            && !comparison.IsKind(SyntaxKind.GreaterThanOrEqualExpression))
        {
            return false;
        }

        return (IsCounter(comparison.Left, loop, model, cancellationToken) && IsIntegerConstant(comparison.Right, model, cancellationToken))
            || (IsCounter(comparison.Right, loop, model, cancellationToken) && IsIntegerConstant(comparison.Left, model, cancellationToken));
    }

    // `attempts`, or `++attempts` / `attempts++` written in the comparison itself.
    private static bool IsCounter(ExpressionSyntax side, SyntaxNode loop, SemanticModel model, CancellationToken cancellationToken)
    {
        while (side is ParenthesizedExpressionSyntax parenthesized)
        {
            side = parenthesized.Expression;
        }

        side = side switch
        {
            PrefixUnaryExpressionSyntax prefix => prefix.Operand,
            PostfixUnaryExpressionSyntax postfix => postfix.Operand,
            _ => side,
        };

        return side is IdentifierNameSyntax identifier
            && model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol
            && IsIncrementedWithin(identifier.Identifier.ValueText, loop);
    }

    private static bool IsIntegerConstant(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellationToken) =>
        model.GetConstantValue(expression, cancellationToken) is { HasValue: true, Value: int or long or short or byte or uint or ulong or ushort or sbyte };

    // The innermost loop saves once per batch when one iteration handles a chunk or page,
    // or when the save only runs once a threshold of processed items is reached.
    private static bool SavesOncePerBatch(SyntaxNode loop, SyntaxNode save, SemanticModel model, CancellationToken cancellationToken)
    {
        if (loop is ForEachStatementSyntax forEach)
        {
            if (IsCollectionType(model.GetForEachStatementInfo(forEach).ElementType))
            {
                return true;
            }
        }
        else if (DeclaresCollectionInCondition(loop, model, cancellationToken)
            || IteratesPageLoadedInBody(loop, save, model, cancellationToken))
        {
            return true;
        }

        return IsInsideThresholdFlush(loop, save);
    }

    private static bool DeclaresCollectionInCondition(SyntaxNode loop, SemanticModel model, CancellationToken cancellationToken)
    {
        IEnumerable<SyntaxNode> parts = loop switch
        {
            WhileStatementSyntax @while => new[] { @while.Condition },
            DoStatementSyntax @do => new[] { @do.Condition },
            ForStatementSyntax @for => @for.Initializers.Cast<SyntaxNode>()
                .Concat(@for.Condition is null ? Array.Empty<SyntaxNode>() : new SyntaxNode[] { @for.Condition }),
            _ => Array.Empty<SyntaxNode>(),
        };

        foreach (var node in parts.SelectMany(static part => part.DescendantNodesAndSelf()))
        {
            var type = node switch
            {
                SingleVariableDesignationSyntax designation =>
                    (model.GetDeclaredSymbol(designation, cancellationToken) as ILocalSymbol)?.Type,
                AssignmentExpressionSyntax assignment
                    when model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is ILocalSymbol local => local.Type,
                _ => null,
            };
            if (IsCollectionType(type))
            {
                return true;
            }
        }

        return false;
    }

    // `while (true) { var page = …; foreach (var item in page) { … } Save(); }`
    private static bool IteratesPageLoadedInBody(SyntaxNode loop, SyntaxNode save, SemanticModel model, CancellationToken cancellationToken)
    {
        var body = loop switch
        {
            WhileStatementSyntax @while => @while.Statement,
            DoStatementSyntax @do => @do.Statement,
            ForStatementSyntax @for => @for.Statement,
            _ => null,
        };
        if (body is null)
        {
            return false;
        }

        foreach (var inner in body.DescendantNodes().OfType<CommonForEachStatementSyntax>())
        {
            if (inner.Span.End <= save.SpanStart
                && GetRootIdentifier(inner.Expression) is { } identifier
                && model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local
                && IsCollectionType(local.Type)
                && local.DeclaringSyntaxReferences.Any(reference => body.Span.Contains(reference.Span)))
            {
                return true;
            }
        }

        return false;
    }

    // `page`, `page.Where(...)`, or `page.AsAsyncEnumerable()` all iterate the page.
    private static IdentifierNameSyntax? GetRootIdentifier(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case IdentifierNameSyntax identifier:
                    return identifier;
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }:
                    expression = access.Expression;
                    continue;
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static bool IsInsideThresholdFlush(SyntaxNode loop, SyntaxNode save)
    {
        for (var current = save; current != loop && current.Parent is { } parent; current = parent)
        {
            if (parent is IfStatementSyntax @if
                && @if.Statement == current
                && @if.Condition.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>().Any(comparison => IsThreshold(comparison, loop)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsThreshold(BinaryExpressionSyntax comparison, SyntaxNode loop)
    {
        if (!comparison.IsKind(SyntaxKind.GreaterThanOrEqualExpression)
            && !comparison.IsKind(SyntaxKind.GreaterThanExpression)
            && !comparison.IsKind(SyntaxKind.EqualsExpression))
        {
            return false;
        }

        return IsCounterSide(comparison.Left, loop) || IsCounterSide(comparison.Right, loop);
    }

    private static bool IsCounterSide(ExpressionSyntax side, SyntaxNode loop)
    {
        while (side is ParenthesizedExpressionSyntax parenthesized)
        {
            side = parenthesized.Expression;
        }

        return side switch
        {
            BinaryExpressionSyntax modulo when modulo.IsKind(SyntaxKind.ModuloExpression) => IsCounterSide(modulo.Left, loop),
            IdentifierNameSyntax identifier => IsIncrementedWithin(identifier.Identifier.ValueText, loop),
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText is "Count" or "Length",
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Count" } } => true,
            _ => false,
        };
    }

    private static bool IsIncrementedWithin(string name, SyntaxNode loop) =>
        loop.DescendantNodes().Any(node => node switch
        {
            PostfixUnaryExpressionSyntax postfix => IsName(postfix.Operand, name),
            PrefixUnaryExpressionSyntax prefix
                when prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression) => IsName(prefix.Operand, name),
            AssignmentExpressionSyntax assignment
                when assignment.IsKind(SyntaxKind.AddAssignmentExpression) || assignment.IsKind(SyntaxKind.SubtractAssignmentExpression) => IsName(assignment.Left, name),
            _ => false,
        });

    private static bool IsName(ExpressionSyntax expression, string name) =>
        expression is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == name;

    private static bool IsCollectionType(ITypeSymbol? type) =>
        type is not null
        && type.SpecialType != SpecialType.System_String
        && (type is IArrayTypeSymbol
            || type.AllInterfaces.Any(static @interface => @interface.SpecialType == SpecialType.System_Collections_IEnumerable));

    private static bool IsSupportedLoop(SyntaxNode node)
    {
        return node is ForStatementSyntax
            or ForEachStatementSyntax
            or ForEachVariableStatementSyntax
            or WhileStatementSyntax
            or DoStatementSyntax;
    }

    private static string GetLoopKind(SyntaxNode loop)
    {
        return loop switch
        {
            ForStatementSyntax => "for",
            ForEachStatementSyntax forEach when !forEach.AwaitKeyword.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.None) => "await foreach",
            ForEachStatementSyntax or ForEachVariableStatementSyntax => "foreach",
            WhileStatementSyntax => "while",
            DoStatementSyntax => "do/while",
            _ => "supported",
        };
    }
}
