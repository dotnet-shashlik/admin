using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Shashlik.Admin.Models;

public interface IHasCreatedTime
{
    DateTime CreatedAt { get; set; }
}

public interface IHasUpdatedTime
{
    DateTime UpdatedAt { get; set; }
}

[Index(nameof(Username), IsUnique = true)]
public class AdminUser : IHasCreatedTime, IHasUpdatedTime
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(128)]
    public string Username { get; set; } = string.Empty;

    [Required, StringLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(128)]
    public string Name { get; set; } = string.Empty;

    [StringLength(256)]
    public string? Avatar { get; set; }

    public bool IsEnabled { get; set; } = true;

    public List<AdminRoleUser> RoleUsers { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Index(nameof(Slug), IsUnique = true)]
public class AdminRole : IHasCreatedTime, IHasUpdatedTime
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(64)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(64)]
    public string Slug { get; set; } = string.Empty;

    public List<AdminRoleUser> RoleUsers { get; set; } = new();
    public List<AdminRoleMenu> RoleMenus { get; set; } = new();
    public List<AdminRolePermission> RolePermissions { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class AdminMenu : IHasCreatedTime, IHasUpdatedTime
{
    [Key]
    public int Id { get; set; }

    public int? ParentId { get; set; }

    public AdminMenu? Parent { get; set; }

    [Required, StringLength(64)]
    public string Title { get; set; } = string.Empty;

    [StringLength(64)]
    public string? Icon { get; set; }

    /// <summary>
    /// 相对路径（如 "" 表示仪表盘，"users" 表示 /admin/users）或绝对路径
    /// </summary>
    [StringLength(128)]
    public string? Uri { get; set; }

    public int Sort { get; set; }

    public List<AdminMenu> Children { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Index(nameof(Slug), IsUnique = true)]
public class AdminPermission : IHasCreatedTime, IHasUpdatedTime
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(64)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(64)]
    public string Slug { get; set; } = string.Empty;

    [StringLength(64)]
    public string? HttpMethod { get; set; }

    [StringLength(256)]
    public string? HttpPath { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class AdminOperationLog : IHasCreatedTime
{
    [Key]
    public long Id { get; set; }

    public int? UserId { get; set; }

    [StringLength(128)]
    public string? Username { get; set; }

    [Required, StringLength(256)]
    public string Path { get; set; } = string.Empty;

    [Required, StringLength(16)]
    public string Method { get; set; } = string.Empty;

    [StringLength(64)]
    public string? Ip { get; set; }

    public string? Input { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class AdminRoleUser : IHasCreatedTime
{
    [Key]
    public int Id { get; set; }

    public int RoleId { get; set; }
    public AdminRole Role { get; set; } = null!;

    public int UserId { get; set; }
    public AdminUser User { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}

public class AdminRoleMenu : IHasCreatedTime
{
    [Key]
    public int Id { get; set; }

    public int RoleId { get; set; }
    public AdminRole Role { get; set; } = null!;

    public int MenuId { get; set; }
    public AdminMenu Menu { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}

public class AdminRolePermission : IHasCreatedTime
{
    [Key]
    public int Id { get; set; }

    public int RoleId { get; set; }
    public AdminRole Role { get; set; } = null!;

    public int PermissionId { get; set; }
    public AdminPermission Permission { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
