using Microsoft.EntityFrameworkCore;

namespace Workspace.Net11;

public sealed class Order
{
    public int Id { get; set; }
}

public sealed class ShopContext : DbContext
{
    public DbSet<Order> Orders => Set<Order>();
}

public static class Cases
{
    public static void SavePerItem(ShopContext context)
    {
        // Collection expression arguments are C# 15 syntax.
        List<Order> orders = [with(capacity: 2), new Order(), new Order()];
        foreach (var order in orders)
        {
            context.Orders.Add(order);
            context.SaveChanges();
        }
    }

    // The factory is generated, so its type resolves only when the generator runs.
    public static void SavePerItemThroughGeneratedCode(IEnumerable<Order> orders)
    {
        using var generated = GeneratedContextFactory.Create();
        foreach (var order in orders)
        {
            generated.Orders.Add(order);
            generated.SaveChanges();
        }
    }
}
