using EFDoctor.Analyzers;
using EFDoctor.CodeFixes;

namespace EFDoctor.Analyzers.Tests;

public sealed class MoveIntoQueryCodeFixTests
{
    [Fact]
    public void FixesTheAnalyzersDiagnosticId()
    {
        Assert.Equal(PrematureQueryMaterializationAnalyzer.DiagnosticId, Assert.Single(new MoveIntoQueryCodeFixProvider().FixableDiagnosticIds));
    }

    [Theory]
    [Trait("Spec", "analyzer-code-fixes/Synchronous operator moved")]
    [InlineData("IEnumerable<Order>", "db.Orders.ToList().Where(o => o.Open)", "db.Orders.Where(o => o.Open).ToList()")]
    [InlineData("IEnumerable<int>", "db.Orders.ToArray().Select(o => o.Id)", "db.Orders.Select(o => o.Id).ToArray()")]
    [InlineData("IEnumerable<Order>", "db.Orders.ToList().OrderBy(o => o.Id)", "db.Orders.OrderBy(o => o.Id).ToList()")]
    [InlineData("IEnumerable<Order>", "db.Orders.Where(o => o.Open).ToList().Skip(10)", "db.Orders.Where(o => o.Open).Skip(10).ToList()")]
    [InlineData("int", "db.Orders.ToList().Where(o => o.Open).Count()", "db.Orders.Where(o => o.Open).ToList().Count()")]
    public async Task MovesTheOperatorBeforeTheMaterializer(string type, string expression, string expected)
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(Sync(type, expression), new PrematureQueryMaterializationAnalyzer(), new MoveIntoQueryCodeFixProvider());

        Assert.Equal(Sync(type, expected), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }

    [Theory]
    [Trait("Spec", "analyzer-code-fixes/Awaited operator moved")]
    [InlineData("IEnumerable<Order>", "(await db.Orders.ToListAsync(token)).Take(10)", "await db.Orders.Take(10).ToListAsync(token)")]
    [InlineData("IEnumerable<int>", "(await db.Orders.ToArrayAsync()).Select(o => o.Id)", "await db.Orders.Select(o => o.Id).ToArrayAsync()")]
    [InlineData("int", "(await db.Orders.ToListAsync(token)).Where(o => o.Open).Count()", "(await db.Orders.Where(o => o.Open).ToListAsync(token)).Count()")]
    public async Task MovesTheOperatorBeforeAnAwaitedMaterializer(string type, string expression, string expected)
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(Async(type, expression), new PrematureQueryMaterializationAnalyzer(), new MoveIntoQueryCodeFixProvider());

        Assert.Equal(Async(type, expected), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }

    [Theory]
    [Trait("Spec", "analyzer-code-fixes/Type change could break the code")]
    [InlineData("static IEnumerable<Order> Run(ShopContext db) => db.Orders.ToList().OrderBy(o => o.Id).ThenBy(o => o.Open);")]
    [InlineData("static IOrderedEnumerable<Order> Run(ShopContext db) => db.Orders.ToList().OrderBy(o => o.Id);")]
    [InlineData("static IEnumerable<Order> Run(ShopContext db) { var open = db.Orders.ToList().Where(o => o.Open); open = open.Skip(1); return open; }")]
    [InlineData("static IEnumerable<Order> Run(ShopContext db) => Enumerable.Where(db.Orders.ToList(), o => o.Open);")]
    public async Task WithholdsTheFixWhenTheTypeChangeCouldBreakTheCode(string member)
    {
        var source = Source(member);

        Assert.NotEmpty(await AnalyzerTestHarness.AnalyzeAsync(
            source,
            analyzer: new PrematureQueryMaterializationAnalyzer(),
            diagnosticId: PrematureQueryMaterializationAnalyzer.DiagnosticId));
        Assert.Null(await CodeFixTestHarness.ApplyAsync(source, new PrematureQueryMaterializationAnalyzer(), new MoveIntoQueryCodeFixProvider()));
    }

    [Fact]
    public async Task FixAllMovesEveryOperator()
    {
        var source = Source("static object Run(ShopContext db) => (db.Orders.ToList().Where(o => o.Open), db.Orders.ToArray().Take(5));");

        var fixedSource = await CodeFixTestHarness.FixAllAsync(source, new PrematureQueryMaterializationAnalyzer(), new MoveIntoQueryCodeFixProvider());

        Assert.Equal(Source("static object Run(ShopContext db) => (db.Orders.Where(o => o.Open).ToList(), db.Orders.Take(5).ToArray());"), fixedSource);
    }

    private static string Sync(string type, string expression) => Source($"static {type} Run(ShopContext db) => {expression};");

    private static string Async(string type, string expression) => Source($"static async Task<{type}> Run(ShopContext db, CancellationToken token) => {expression};");

    private static string Source(string member) => $$"""
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading;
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

        static class Subject
        {
            {{member}}
        }
        """;
}
