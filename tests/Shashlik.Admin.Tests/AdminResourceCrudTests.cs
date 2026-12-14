using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Builders;
using Shashlik.Admin.Models;
using Shashlik.Admin.Resources;
using Xunit;

namespace Shashlik.Admin.Tests;

public class AdminResourceCrudTests
{
    private sealed class TestUserResource : AdminResource<AdminUser>
    {
        public override string Slug => "test-users";
        public override string Title => "测试用户";
        public string? LastSavedExtra { get; private set; }

        protected override void ConfigureGrid(GridBuilder<AdminUser> grid)
        {
            grid.Column(x => x.Id, "ID").Sortable();
            grid.Column(x => x.Username, "用户名").Sortable().Searchable();
            grid.Column(x => x.Name, "姓名").Searchable();
            grid.Column(x => x.IsEnabled, "状态").Badge(x => x.IsEnabled ? ("正常", "success") : ("禁用", "danger"));
            grid.Filter(f =>
            {
                f.Like(x => x.Name, "姓名");
                f.Equal(x => x.IsEnabled, "状态");
            });
            grid.DefaultOrderBy(x => x.Id, descending: false);
            grid.PageSize(2);
        }

        protected override void ConfigureForm(FormBuilder<AdminUser> form)
        {
            form.Text(x => x.Username, "用户名").Required().MaxLength(16);
            form.Text(x => x.Name, "姓名").Required();
            form.Switch(x => x.IsEnabled, "启用").Default("true");
            form.Text("Extra", "扩展");
        }

        protected override Task OnSavedAsync(IServiceProvider sp, AdminUser entity, Dictionary<string, string?> formValues, bool isCreate)
        {
            formValues.TryGetValue("Extra", out var extra);
            LastSavedExtra = extra;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task QueryGridAsync_SupportsSearchFilterSortAndPagination()
    {
        using var harness = new AdminTestHarness();
        harness.Db.AdminUsers.AddRange(
            new AdminUser { Username = "alice", Name = "Alice Wang", PasswordHash = "h", IsEnabled = true },
            new AdminUser { Username = "bob", Name = "Bob Li", PasswordHash = "h", IsEnabled = false },
            new AdminUser { Username = "charlie", Name = "Charlie Chen", PasswordHash = "h", IsEnabled = true }
        );
        await harness.Db.SaveChangesAsync();

        var resource = new TestUserResource();

        // 分页：默认每页 2 条，总共 3 条
        var page1 = await resource.QueryGridAsync(harness.Services, new GridQueryRequest { Page = 1 }, 15);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Rows.Count);
        Assert.Equal("alice", page1.Rows[0].Cells[1].Text);
        Assert.Equal(("正常", "success"), page1.Rows[0].Cells[3]);

        // 关键词搜索
        var search = await resource.QueryGridAsync(harness.Services, new GridQueryRequest { Keyword = "bob" }, 15);
        Assert.Single(search.Rows);
        Assert.Equal("bob", search.Rows[0].Cells[1].Text);
        Assert.Equal(("禁用", "danger"), search.Rows[0].Cells[3]);

        // Equal 筛选 + 倒序排序
        var filtered = await resource.QueryGridAsync(harness.Services, new GridQueryRequest
        {
            SortBy = "Username",
            SortDesc = true,
            Filters = new Dictionary<string, string?> { ["IsEnabled"] = "true" }
        }, 15);
        Assert.Equal(2, filtered.TotalCount);
        Assert.Equal("charlie", filtered.Rows[0].Cells[1].Text);
        Assert.Equal("alice", filtered.Rows[1].Cells[1].Text);
    }

    [Fact]
    public async Task CreateUpdateDelete_ValidatesFieldsAndInvokesHooks()
    {
        using var harness = new AdminTestHarness();
        var resource = new TestUserResource();

        // 必填与长度校验失败
        var invalid = await resource.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Username"] = "this_username_is_way_too_long",
            ["Name"] = ""
        });
        Assert.False(invalid.Success);
        Assert.True(invalid.Errors.ContainsKey("Username"));
        Assert.True(invalid.Errors.ContainsKey("Name"));

        // 创建成功并触发 4 参 OnSavedAsync
        var created = await resource.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Username"] = "tester",
            ["Name"] = "测试员",
            ["IsEnabled"] = "true",
            ["Extra"] = "hook-ok"
        });
        Assert.True(created.Success);
        Assert.NotNull(created.SavedKey);
        Assert.Equal("hook-ok", resource.LastSavedExtra);

        // 更新成功
        var updated = await resource.UpdateAsync(harness.Services, created.SavedKey!, new Dictionary<string, string?>
        {
            ["Username"] = "tester",
            ["Name"] = "高级测试员",
            ["IsEnabled"] = "false"
        });
        Assert.True(updated.Success);
        var entity = await harness.Db.AdminUsers.AsNoTracking().SingleAsync(x => x.Username == "tester");
        Assert.Equal("高级测试员", entity.Name);
        Assert.False(entity.IsEnabled);

        // 删除成功
        var (deleted, err) = await resource.DeleteAsync(harness.Services, created.SavedKey!);
        Assert.True(deleted);
        Assert.Null(err);
        Assert.Empty(harness.Db.AdminUsers);
    }
}
