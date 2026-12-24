using EFDoctor.Analyzers;
using EFDoctor.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EFDoctor.Analyzers.Tests;

// EF Core 11 translates MinBy and MaxBy, and adds MinByAsync and MaxByAsync. The rules recognize
// them only there: on EF Core 10, the same query throws whatever the rule would recommend.
public sealed class KeyedElementOperatorTests
{
    [Theory]
    [Trait("Spec", "efd010-sync-db-call-in-async/MaxBy without an async counterpart")]
    [Trait("Spec", "efd020-multiple-enumeration/MaxBy on EF Core 10")]
    [Trait("Spec", "efd024-include-filtered-in-memory/MaxBy with a comparer")]
    [Trait("Spec", "efd026-update-on-tracked-entity/MaxBy with a comparer")]
    [Trait("Spec", "efd032-untracked-change-lost/MaxBy with a comparer")]
    [Trait("Spec", "efd038-stale-tracked-entities/MaxBy with a comparer")]
    [MemberData(nameof(SynchronousCases))]
    public async Task ComparerOverloadIsNotRecognized(string rule, string member)
    {
        Assert.Empty(await AnalyzeAsync(rule, member.Replace("KEY)", "KEY, comparer)", StringComparison.Ordinal)));
    }

    public static TheoryData<string, string> SynchronousCases() => new()
    {
        { "EFD010", "static async Task<object?> Run(ShopContext db, IComparer<decimal> comparer) { await Task.Yield(); return db.Orders.MaxBy(KEY); }" },
        { "EFD010", "static async Task<object?> Run(ShopContext db, IComparer<decimal> comparer) { await Task.Yield(); return db.Orders.Where(o => o.Open).MinBy(KEY); }" },
        { "EFD019", "static object? Run(ShopContext db, IComparer<decimal> comparer) => db.Orders.ToList().MaxBy(KEY);" },
        { "EFD019", "static async Task<object?> Run(ShopContext db, IComparer<decimal> comparer) => (await db.Orders.ToListAsync()).MinBy(KEY);" },
        { "EFD020", "static object Run(ShopContext db, IComparer<decimal> comparer) { var q = db.Orders.Where(o => o.Open); var top = q.MaxBy(KEY); return (top, q.ToList()); }" },
        { "EFD024", "static object Run(ShopContext db, IComparer<decimal> comparer) { var order = db.Orders.Include(o => o.Lines).MaxBy(KEY)!; return order.Lines.Where(l => l.Shipped).ToList(); }" },
        { "EFD026", "static void Run(ShopContext db, IComparer<decimal> comparer) { var order = db.Orders.MaxBy(KEY)!; order.Status = 2; db.Update(order); }" },
        { "EFD032", "static void Run(ShopContext db, IComparer<decimal> comparer) { var order = db.Orders.AsNoTracking().MaxBy(KEY)!; order.Status = 2; db.SaveChanges(); }" },
        { "EFD038", "static object Run(ShopContext db, IComparer<decimal> comparer) { var order = db.Orders.MaxBy(KEY)!; db.Orders.ExecuteUpdate(s => s.SetProperty(o => o.Status, 2)); return order.Status; }" },
    };

    [Theory]
    [InlineData("db.Orders.ToList().MaxBy(o => o.Total, comparer)")]
#if !NET11_0_OR_GREATER
    [InlineData("db.Orders.ToList().MaxBy(o => o.Total)")]
#endif
    public async Task Efd019LeavesUntranslatableReducersAlone(string expression)
    {
        Assert.Empty(await AnalyzeAsync("EFD019", $"static object? Run(ShopContext db, IComparer<decimal> comparer) => {expression};"));
    }

#if NET11_0_OR_GREATER
    [Theory]
    [Trait("Spec", "efd010-sync-db-call-in-async/MaxBy in an async method")]
    [MemberData(nameof(SynchronousCases))]
    public async Task SynchronousFormIsRecognized(string rule, string member)
    {
        Assert.Equal(rule, Assert.Single(await AnalyzeAsync(rule, member)).Id);
    }

    [Theory]
    [Trait("Spec", "efd020-multiple-enumeration/MaxByAsync and ToListAsync")]
    [Trait("Spec", "efd024-include-filtered-in-memory/Include filtered after MaxByAsync")]
    [Trait("Spec", "efd026-update-on-tracked-entity/Update after MaxByAsync")]
    [Trait("Spec", "efd032-untracked-change-lost/Untracked entity from MaxByAsync")]
    [Trait("Spec", "efd038-stale-tracked-entities/Bulk update after MaxByAsync")]
    [InlineData("EFD016", "static Task<Order?> Run(ShopContext db, CancellationToken token) => db.Orders.MaxByAsync(KEY)!;")]
    [InlineData("EFD018", "static void Run(ShopContext db) { db.Orders.MaxByAsync(KEY); }")]
    [InlineData("EFD020", "static async Task<object> Run(ShopContext db) { var q = db.Orders.Where(o => o.Open); var top = await q.MaxByAsync(KEY); return (top, await q.ToListAsync()); }")]
    [InlineData("EFD024", "static async Task<object> Run(ShopContext db) { var order = await db.Orders.Include(o => o.Lines).MaxByAsync(KEY); return order!.Lines.Where(l => l.Shipped).ToList(); }")]
    [InlineData("EFD026", "static async Task Run(ShopContext db) { var order = await db.Orders.MaxByAsync(KEY); order!.Status = 2; db.Update(order); }")]
    [InlineData("EFD032", "static async Task Run(ShopContext db) { var order = await db.Orders.AsNoTracking().MinByAsync(KEY); order!.Status = 2; await db.SaveChangesAsync(); }")]
    [InlineData("EFD038", "static async Task<object> Run(ShopContext db) { var order = await db.Orders.MaxByAsync(KEY); await db.Orders.ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, 2)); return order!.Status; }")]
    public async Task AsyncFormIsRecognized(string rule, string member)
    {
        Assert.Equal(rule, Assert.Single(await AnalyzeAsync(rule, member)).Id);
    }

    [Theory]
    [Trait("Spec", "efd028-client-method-in-query/Application method in a key selector")]
    [InlineData("static Task<Order?> Run(ShopContext db) => db.Orders.MaxByAsync(o => Score(o))!; static decimal Score(Order order) => order.Total * 2;")]
    [InlineData("static object? Run(ShopContext db) => db.Orders.MinBy(o => Score(o)); static decimal Score(Order order) => order.Total * 2;")]
    public async Task Efd028ChecksTheKeySelector(string member)
    {
        Assert.Contains("'Score'", Assert.Single(await AnalyzeAsync("EFD028", member)).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "efd028-client-method-in-query/Mapped property as the key")]
    public async Task Efd028AcceptsAMappedKey()
    {
        Assert.Empty(await AnalyzeAsync("EFD028", "static Task<Order?> Run(ShopContext db) => db.Orders.MaxByAsync(KEY)!;"));
    }

    [Theory]
    [InlineData("o => o.Discount")]
    [InlineData("o => o.Note")]
    [InlineData("o => o.Parent!.Total")]
    [InlineData("o => o.Total * 2")]
    public async Task Efd019NeedsANonNullableMappedKey(string key)
    {
        Assert.Empty(await AnalyzeAsync("EFD019", $"static object? Run(ShopContext db) => db.Orders.ToList().MaxBy({key});"));
    }

    [Fact]
    public async Task Efd010FixAwaitsMaxByAsync()
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(
            Source("static async Task<object?> Run(ShopContext db, CancellationToken token) { await Task.Yield(); return db.Orders.MaxBy(KEY); }"),
            new SyncDatabaseCallInAsyncAnalyzer(),
            new AwaitAsyncCounterpartCodeFixProvider());

        Assert.Equal(Source("static async Task<object?> Run(ShopContext db, CancellationToken token) { await Task.Yield(); return await db.Orders.MaxByAsync(KEY, token); }"), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }

    [Theory]
    [InlineData("db.Orders.ToList().MaxBy(KEY)", "db.Orders.MaxBy(KEY)")]
    [InlineData("(await db.Orders.ToListAsync(token)).MinBy(KEY)", "await db.Orders.MinByAsync(KEY, token)")]
    public async Task Efd019FixMovesMaxByIntoTheQuery(string expression, string expected)
    {
        static string Member(string value) => Source($"static async Task<object?> Run(ShopContext db, CancellationToken token) {{ await Task.Yield(); return {value}; }}");

        var fixedSource = await CodeFixTestHarness.ApplyAsync(Member(expression), new MaterializeThenReduceAnalyzer(), new ReduceInQueryCodeFixProvider());

        Assert.Equal(Member(expected), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }
#else
    [Theory]
    [Trait("Spec", "efd010-sync-db-call-in-async/MaxBy without an async counterpart")]
    [Trait("Spec", "efd020-multiple-enumeration/MaxBy on EF Core 10")]
    [MemberData(nameof(SynchronousCases))]
    public async Task EfCore10ReportsNothing(string rule, string member)
    {
        Assert.Empty(await AnalyzeAsync(rule, member));
    }
#endif

    private static async Task<IReadOnlyList<Microsoft.CodeAnalysis.Diagnostic>> AnalyzeAsync(string rule, string member)
    {
        DiagnosticAnalyzer analyzer = rule switch
        {
            "EFD010" => new SyncDatabaseCallInAsyncAnalyzer(),
            "EFD016" => new CancellationTokenNotPassedAnalyzer(),
            "EFD018" => new UnawaitedAsyncEfOperationAnalyzer(),
            "EFD019" => new MaterializeThenReduceAnalyzer(),
            "EFD020" => new MultipleEnumerationAnalyzer(),
            "EFD024" => new IncludeFilteredInMemoryAnalyzer(),
            "EFD026" => new UpdateOnTrackedEntityAnalyzer(),
            "EFD028" => new ClientMethodInQueryAnalyzer(),
            "EFD032" => new UntrackedChangeLostAnalyzer(),
            "EFD038" => new StaleTrackedEntitiesAnalyzer(),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "No analyzer for the rule."),
        };
        var source = Source(member);
        CodeFixTestHarness.AssertCompiles(source);
        return await AnalyzerTestHarness.AnalyzeAsync(source, includeRelational: true, analyzer: analyzer, diagnosticId: rule);
    }

    private static string Source(string member) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;

        sealed class Line
        {
            public int Id { get; set; }
            public bool Shipped { get; set; }
        }

        sealed class Order
        {
            public int Id { get; set; }
            public decimal Total { get; set; }
            public decimal? Discount { get; set; }
            public string? Note { get; set; }
            public int Status { get; set; }
            public bool Open { get; set; }
            public Order? Parent { get; set; }
            public List<Line> Lines { get; set; } = new();
        }

        sealed class ShopContext : DbContext
        {
            public DbSet<Order> Orders => Set<Order>();
        }

        static class Subject
        {
            {{member.Replace("KEY", "o => o.Total", StringComparison.Ordinal)}}
        }
        """;
}
