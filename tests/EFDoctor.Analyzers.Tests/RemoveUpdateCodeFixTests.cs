using EFDoctor.Analyzers;
using EFDoctor.CodeFixes;

namespace EFDoctor.Analyzers.Tests;

public sealed class RemoveUpdateCodeFixTests
{
    [Fact]
    public void FixesTheAnalyzersDiagnosticId()
    {
        Assert.Equal(UpdateOnTrackedEntityAnalyzer.DiagnosticId, Assert.Single(new RemoveUpdateCodeFixProvider().FixableDiagnosticIds));
    }

    [Theory]
    [Trait("Spec", "analyzer-code-fixes/Update statement removed")]
    [InlineData("db.Update(order);")]
    [InlineData("db.Orders.Update(order);")]
    [InlineData("db.Update<Order>(order);")]
    public async Task RemovesTheUpdateStatement(string update)
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(Body($"""
            var order = db.Orders.First(o => o.Id == id);
                    order.Status = 2;
                    {update}
                    db.SaveChanges();
            """), new UpdateOnTrackedEntityAnalyzer(), new RemoveUpdateCodeFixProvider());

        Assert.Equal(Body("""
            var order = db.Orders.First(o => o.Id == id);
                    order.Status = 2;
                    db.SaveChanges();
            """), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }

    [Fact]
    [Trait("Spec", "analyzer-code-fixes/Update statement removed")]
    public async Task KeepsTheCommentsBeforeTheStatement()
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(Body("""
            var order = db.Orders.First(o => o.Id == id);
                    // Mark the order as shipped.
                    db.Update(order);
                    db.SaveChanges();
            """), new UpdateOnTrackedEntityAnalyzer(), new RemoveUpdateCodeFixProvider());

        Assert.Equal(Body("""
            var order = db.Orders.First(o => o.Id == id);
                    // Mark the order as shipped.
                    db.SaveChanges();
            """), fixedSource);
    }

    [Fact]
    [Trait("Spec", "analyzer-code-fixes/Update statement removed")]
    public async Task RemovesTheLastStatementOfTheBlock()
    {
        var fixedSource = await CodeFixTestHarness.ApplyAsync(Body("""
            var order = db.Orders.First(o => o.Id == id);
                    db.Update(order);
            """), new UpdateOnTrackedEntityAnalyzer(), new RemoveUpdateCodeFixProvider());

        Assert.Equal(Body("""
            var order = db.Orders.First(o => o.Id == id);
            """), fixedSource);
        CodeFixTestHarness.AssertCompiles(fixedSource!);
    }

    [Fact]
    public async Task FixAllRemovesEveryUpdate()
    {
        var source = Body("""
            var order = db.Orders.First(o => o.Id == id);
                    var other = db.Orders.Single(o => o.Id == id + 1);
                    db.Update(order);
                    db.Orders.Update(other);
                    db.SaveChanges();
            """);

        var fixedSource = await CodeFixTestHarness.FixAllAsync(source, new UpdateOnTrackedEntityAnalyzer(), new RemoveUpdateCodeFixProvider());

        Assert.Equal(Body("""
            var order = db.Orders.First(o => o.Id == id);
                    var other = db.Orders.Single(o => o.Id == id + 1);
                    db.SaveChanges();
            """), fixedSource);
    }

    [Theory]
    [Trait("Spec", "analyzer-code-fixes/Update value used or statement not in a block")]
    [InlineData("var entry = db.Update(order);")]
    [InlineData("if (id > 0) db.Update(order);")]
    public async Task WithholdsTheFixWhenRemovalWouldChangeTheCode(string update)
    {
        var source = Body($"""
            var order = db.Orders.First(o => o.Id == id);
                    {update}
            """);

        Assert.Single(await AnalyzerTestHarness.AnalyzeAsync(
            source,
            includeRelational: true,
            analyzer: new UpdateOnTrackedEntityAnalyzer(),
            diagnosticId: UpdateOnTrackedEntityAnalyzer.DiagnosticId));
        Assert.Null(await CodeFixTestHarness.ApplyAsync(source, new UpdateOnTrackedEntityAnalyzer(), new RemoveUpdateCodeFixProvider()));
    }

    private static string Body(string statements) => $$"""
        using System.Linq;
        using Microsoft.EntityFrameworkCore;

        sealed class Order
        {
            public int Id { get; set; }
            public int Status { get; set; }
        }

        sealed class ShopContext : DbContext
        {
            public DbSet<Order> Orders => Set<Order>();
        }

        static class Subject
        {
            static void Run(ShopContext db, int id)
            {
                {{statements}}
            }
        }
        """;
}
