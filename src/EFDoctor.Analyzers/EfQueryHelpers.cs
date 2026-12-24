using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EFDoctor.Analyzers;

// A query helper in the same compilation, such as `WhereIf(this IQueryable<T> q, bool c, …) =>
// c ? q.Where(…) : q`, keeps its source's origin and element type when every value it returns
// composes its first parameter through element-preserving query operators only. The origin proof
// follows such a call; the composition inside it is unknown at the call site, like a
// conditionally composed local's.
internal static class EfQueryHelpers
{
    private const int MaxLocalDepth = 4;

    private static readonly ConditionalWeakTable<Compilation, ConcurrentDictionary<IMethodSymbol, bool>> Cache = new();

    public static bool TryGetHelperSource(
        IInvocationOperation invocation,
        INamedTypeSymbol queryable,
        INamedTypeSymbol efExtensions,
        out IOperation source)
    {
        source = null!;
        var method = EfQueryOperationAnalysis.NormalizeMethod(invocation.TargetMethod);
        if (!method.IsStatic
            || method.Parameters.IsEmpty
            || method.DeclaringSyntaxReferences.Length != 1
            || invocation.SemanticModel?.Compilation is not { } compilation
            || !IsQueryOf(method.ReturnType, method.Parameters[0].Type)
            || invocation.Arguments.FirstOrDefault(static argument => argument.Parameter?.Ordinal == 0)?.Value is not { } value)
        {
            return false;
        }

        var composes = Cache.GetValue(compilation, static _ => new ConcurrentDictionary<IMethodSymbol, bool>(SymbolEqualityComparer.Default))
            .GetOrAdd(method, candidate => ComposesFirstParameter(candidate, compilation, queryable, efExtensions));
        if (!composes)
        {
            return false;
        }

        source = value;
        return true;
    }

    // `IQueryable<T> M(this IQueryable<T> source, …)`, with the same `T`.
    private static bool IsQueryOf(ITypeSymbol returnType, ITypeSymbol parameterType) =>
        returnType is INamedTypeSymbol { Name: "IQueryable", Arity: 1 } returned
        && parameterType is INamedTypeSymbol { Name: "IQueryable", Arity: 1 } parameter
        && returned.ContainingNamespace?.ToDisplayString() == "System.Linq"
        && parameter.ContainingNamespace?.ToDisplayString() == "System.Linq"
        && SymbolEqualityComparer.Default.Equals(returned.TypeArguments[0], parameter.TypeArguments[0]);

    private static bool ComposesFirstParameter(IMethodSymbol method, Compilation compilation, INamedTypeSymbol queryable, INamedTypeSymbol efExtensions)
    {
        var syntax = method.DeclaringSyntaxReferences[0].GetSyntax();
        if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree))
        {
            return false;
        }

#pragma warning disable RS1030 // The helper's body is in another method, so the analyzer's model doesn't cover it.
        var body = compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax);
#pragma warning restore RS1030
        if (body is null)
        {
            return false;
        }

        var parameter = method.Parameters[0];
        // Only the method's own returns, not those of a lambda or local function in it.
        var returns = body.DescendantsAndSelf().OfType<IReturnOperation>()
            .Where(static operation => operation.ReturnedValue is not null && !IsInNestedFunction(operation))
            .ToList();

        if (returns.Count == 0
            || WritesParameterOrLocalsUnsafely(body))
        {
            return false;
        }

        return returns.All(operation => Composes(operation.ReturnedValue!, parameter, body, queryable, efExtensions, depth: 0));
    }

    private static bool IsInNestedFunction(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Composes(IOperation value, IParameterSymbol parameter, IOperation body, INamedTypeSymbol queryable, INamedTypeSymbol efExtensions, int depth)
    {
        value = EfQueryOperationAnalysis.Unwrap(value);
        switch (value)
        {
            case IParameterReferenceOperation reference:
                return SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter);
            case ILocalReferenceOperation local when depth < MaxLocalDepth:
                // Every value the local is given composes the parameter.
                var writes = LocalWrites(body, local.Local).ToList();
                return writes.Count > 0
                    && writes.All(write => Composes(write, parameter, body, queryable, efExtensions, depth + 1));
            case IConditionalOperation { WhenFalse: { } whenFalse } conditional:
                return Composes(conditional.WhenTrue, parameter, body, queryable, efExtensions, depth)
                    && Composes(whenFalse, parameter, body, queryable, efExtensions, depth);
            case IInvocationOperation invocation:
                var method = EfQueryOperationAnalysis.NormalizeMethod(invocation.TargetMethod);
                var containingType = method.ContainingType.OriginalDefinition;
                var preservesElement =
                    (SymbolEqualityComparer.Default.Equals(containingType, queryable)
                        && EfQueryOperationAnalysis.ElementPreservingQueryableMethods.Contains(method.Name))
                    || (EfQueryOperationAnalysis.BoundNeutralEfMethods.Contains(method.Name)
                        && (SymbolEqualityComparer.Default.Equals(containingType, efExtensions)
                            || method.ContainingNamespace.ToDisplayString() == "Microsoft.EntityFrameworkCore"));
                return preservesElement
                    && EfQueryOperationAnalysis.GetInvocationSource(invocation) is { } source
                    && Composes(source, parameter, body, queryable, efExtensions, depth);
            default:
                return false;
        }
    }

    private static IEnumerable<IOperation> LocalWrites(IOperation body, ILocalSymbol local)
    {
        foreach (var operation in body.DescendantsAndSelf())
        {
            switch (operation)
            {
                case IVariableDeclaratorOperation declarator when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local):
                    if (declarator.Initializer?.Value is { } initializer)
                    {
                        yield return initializer;
                    }

                    break;
                case ISimpleAssignmentOperation { Target: ILocalReferenceOperation target } assignment
                    when SymbolEqualityComparer.Default.Equals(target.Local, local):
                    yield return assignment.Value;
                    break;
            }
        }
    }

    // A `ref`/`out` argument, a compound or coalescing assignment, or an assignment to the
    // parameter itself, any of which could swap the query for another.
    private static bool WritesParameterOrLocalsUnsafely(IOperation body) =>
        body.DescendantsAndSelf().Any(static operation => operation switch
        {
            IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } => true,
            ICompoundAssignmentOperation or ICoalesceAssignmentOperation or IDeconstructionAssignmentOperation => true,
            ISimpleAssignmentOperation { Target: IParameterReferenceOperation } => true,
            _ => false,
        });
}
