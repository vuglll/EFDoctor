using Microsoft.EntityFrameworkCore;

namespace Workspace.SnapshotData;

public sealed class Order
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Email { get; set; } = "";
}

public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
}

public static class OrderQueries
{
    // The snapshot indexes TenantId, but not Email.
    public static List<Order> ByEmail(ShopContext db, string email) => db.Orders.Where(o => o.Email == email).ToList();

    public static List<Order> ByTenant(ShopContext db, int tenant) => db.Orders.Where(o => o.TenantId == tenant).ToList();
}
