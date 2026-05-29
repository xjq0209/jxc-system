using Microsoft.EntityFrameworkCore;
using JxcApi.Models;

namespace JxcApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<ContractTemplate> ContractTemplates => Set<ContractTemplate>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<InventoryLog> InventoryLogs => Set<InventoryLog>();
    public DbSet<StockCheck> StockChecks => Set<StockCheck>();
    public DbSet<StockCheckItem> StockCheckItems => Set<StockCheckItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ── 唯一索引 ──
        modelBuilder.Entity<Product>(e => { e.HasIndex(p => p.Code).IsUnique(); });
        modelBuilder.Entity<Customer>(e => { e.HasIndex(c => c.Code).IsUnique(); });
        modelBuilder.Entity<Order>(e => { e.HasIndex(o => o.Code).IsUnique(); });
        modelBuilder.Entity<User>(e => { e.HasIndex(u => u.Username).IsUnique(); });
        modelBuilder.Entity<Inventory>(e =>
        {
            e.HasIndex(i => new { i.ProductId, i.WarehouseId }).IsUnique();
        });

        // ── 全局防护：禁止级联删除 ──
        // 所有外键关系改为 Restrict，防止误删操作连带清空关联数据
        foreach (var foreignKey in modelBuilder.Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }

        // ── 例外：以下关系可以级联删除（子表数据独立存在无意义） ──
        // Order → OrderItems（订单下的商品明细）
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.Items)
            .OnDelete(DeleteBehavior.Cascade);

        // StockCheck → StockCheckItems（盘点下的商品明细）
        modelBuilder.Entity<StockCheckItem>()
            .HasOne(sci => sci.StockCheck)
            .WithMany(sc => sc.Items)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
