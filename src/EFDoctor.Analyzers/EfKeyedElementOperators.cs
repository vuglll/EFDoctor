using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EFDoctor.Analyzers;

/// <summary>
/// <c>MinBy</c>, <c>MaxBy</c>, and their EF Core async forms, which return the element with the
/// smallest or largest key. EF Core translates them from version 11, the first with
/// <c>MaxByAsync</c>.
/// </summary>
internal static class EfKeyedElementOperators
{
    /// <summary>
    /// Whether the call is one of the four operators, on an EF Core version that translates them.
    /// An overload with a comparer has no async counterpart and no translation, so it doesn't count.
    /// The caller checks that the operator's source is a query.
    /// </summary>
    public static bool IsMatch(IInvocationOperation invocation, INamedTypeSymbol efExtensions)
    {
        var method = EfQueryOperationAnalysis.NormalizeMethod(invocation.TargetMethod);
        if (method.Name is not ("MinBy" or "MaxBy" or "MinByAsync" or "MaxByAsync")
            || efExtensions.GetMembers("MaxByAsync").IsEmpty)
        {
            return false;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.Name == "comparer")
            {
                return false;
            }
        }

        return SymbolEqualityComparer.Default.Equals(method.ContainingType, efExtensions)
            || (method.ContainingType.Name is "Queryable" or "Enumerable"
                && method.ContainingNamespace.ToDisplayString() == "System.Linq");
    }
}
