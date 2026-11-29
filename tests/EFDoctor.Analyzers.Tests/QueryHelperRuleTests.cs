using EFDoctor.Analyzers;

namespace EFDoctor.Analyzers.Tests;

// A composing helper is followed by the rules that use the origin proof, and not by the rules that
// report an absence.
public sealed class QueryHelperRuleTests
{
    private const string Query = "db.Orders.WhereIf(open, o => o.Open).ToList()";

    [Fact]
    [Trait("Spec", "query-chain-local-tracking/Rules that report an absence do not follow a helper")]
    public async Task Efd010FollowsAHelperAndEfd005DoesNot()
    {
        var source = Source($"static async Task<List<Order>> Run(ShopContext db, bool open) {{ await Task.Yield(); return {Query}; }}");

        var efd010 = await AnalyzerTestHarness.AnalyzeAsync(source, analyzer: new SyncDatabaseCallInAsyncAnalyzer(), diagnosticId: SyncDatabaseCallInAsyncAnalyzer.DiagnosticId);
        var efd005 = await AnalyzerTestHarness.AnalyzeAsync(source, analyzer: new UnboundedQueryMaterializationAnalyzer(), diagnosticId: UnboundedQueryMaterializationAnalyzer.DiagnosticId);

        Assert.Contains("ToList", Assert.Single(efd010).Properties[DiagnosticPropertyNames.Evidence] ?? "", StringComparison.Ordinal);
        Assert.Empty(efd005);
    }

    [Fact]
    [Trait("Spec", "query-chain-local-tracking/Helper that replaces or reshapes the query is not followed")]
    public async Task Efd010DoesNotFollowAHelperThatReplacesTheQuery()
    {
        var source = Source("static async Task<List<Order>> Run(ShopContext db, bool open) { await Task.Yield(); return db.Orders.Replaced(db).ToList(); }");

        Assert.Empty(await AnalyzerTestHarness.AnalyzeAsync(source, analyzer: new SyncDatabaseCallInAsyncAnalyzer(), diagnosticId: SyncDatabaseCallInAsyncAnalyzer.DiagnosticId));
    }

    private static string Source(string member) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;

        sealed class Order
        {
            public int Id { get; set; }
            public bool Open { get; set; }
        }

        sealed class ShopContext : DbContext
        {
            public DbSet<Order> Orders => Set<Order>();
        }

        static class QueryExtensions
        {
            public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, bool condition, Expression<Func<T, bool>> predicate) =>
                condition ? query.Where(predicate) : query;

            public static IQueryable<Order> Replaced(this IQueryable<Order> query, ShopContext db) => db.Orders.Take(1);
        }

        static class Subject
        {
            {{member}}
        }
        """;
}
