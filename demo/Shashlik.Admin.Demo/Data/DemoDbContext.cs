using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Demo.Data;

public class Product : IHasCreatedTime, IHasUpdatedTime
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(128)]
    public string Name { get; set; } = string.Empty;

    [StringLength(64)]
    public string Category { get; set; } = "默认分类";

    public decimal Price { get; set; }

    public int Stock { get; set; }

    public bool IsOnSale { get; set; } = true;

    [StringLength(500)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class DemoDbContext : DbContext
{
    public DemoDbContext(DbContextOptions<DemoDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity is IHasCreatedTime c && c.CreatedAt == default) c.CreatedAt = now;
                if (entry.Entity is IHasUpdatedTime u) u.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified && entry.Entity is IHasUpdatedTime u)
            {
                u.UpdatedAt = now;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
