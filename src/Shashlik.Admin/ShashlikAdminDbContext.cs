using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Models;

namespace Shashlik.Admin;

public abstract class ShashlikAdminDbContext : DbContext
{
    protected ShashlikAdminDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();
    public DbSet<AdminMenu> AdminMenus => Set<AdminMenu>();
    public DbSet<AdminPermission> AdminPermissions => Set<AdminPermission>();
    public DbSet<AdminOperationLog> AdminOperationLogs => Set<AdminOperationLog>();
    public DbSet<AdminRoleUser> AdminRoleUsers => Set<AdminRoleUser>();
    public DbSet<AdminRoleMenu> AdminRoleMenus => Set<AdminRoleMenu>();
    public DbSet<AdminRolePermission> AdminRolePermissions => Set<AdminRolePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AdminMenu>(b =>
        {
            b.HasOne(x => x.Parent)
                .WithMany(x => x.Children)
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AdminRoleUser>(b =>
        {
            b.HasIndex(x => new { x.RoleId, x.UserId }).IsUnique();
        });

        modelBuilder.Entity<AdminRoleMenu>(b =>
        {
            b.HasIndex(x => new { x.RoleId, x.MenuId }).IsUnique();
        });

        modelBuilder.Entity<AdminRolePermission>(b =>
        {
            b.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyTimestamps()
    {
        var now = DateTime.Now;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity is IHasCreatedTime created && created.CreatedAt == default)
                {
                    created.CreatedAt = now;
                }
                if (entry.Entity is IHasUpdatedTime updated)
                {
                    updated.UpdatedAt = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                if (entry.Entity is IHasUpdatedTime updated)
                {
                    updated.UpdatedAt = now;
                }
            }
        }
    }
}
