using Shashlik.Admin.Models;
using Shashlik.Admin.Services;
using Xunit;

namespace Shashlik.Admin.Tests;

public class AdminPermissionMatcherTests
{
    [Theory]
    [InlineData("/admin", "admin", "/")]
    [InlineData("/admin/", "admin", "/")]
    [InlineData("/admin/products", "admin", "/products")]
    [InlineData("/admin/products/", "admin", "/products")]
    [InlineData("/admin/products/create?id=1", "admin", "/products/create")]
    [InlineData("/products*", "admin", "/products*")]
    [InlineData("products*", "admin", "/products*")]
    [InlineData("/admin/products*", "admin", "/products*")]
    [InlineData("*", "admin", "*")]
    [InlineData("/backend/orders/12", "backend", "/orders/12")]
    public void NormalizePath_HandlesVariousFormats(string input, string prefix, string expected)
    {
        var actual = AdminPermissionMatcher.NormalizePath(input, prefix);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null, "GET", true)]
    [InlineData("", "POST", true)]
    [InlineData("*", "DELETE", true)]
    [InlineData("GET", "get", true)]
    [InlineData("GET,POST", "POST", true)]
    [InlineData("GET, POST", "DELETE", false)]
    public void IsMethodMatch_WorksAsExpected(string? ruleMethods, string httpMethod, bool expected)
    {
        Assert.Equal(expected, AdminPermissionMatcher.IsMethodMatch(ruleMethods, httpMethod));
    }

    [Theory]
    [InlineData("", "*", "GET", "/admin/users", true)]
    [InlineData("", "/admin/products*", "GET", "/admin/products", true)]
    [InlineData("", "/admin/products*", "POST", "/admin/products/create", true)]
    [InlineData("", "/admin/products*", "GET", "/admin/products/edit/42", true)]
    [InlineData("", "/admin/products*", "GET", "/admin/users", false)]
    [InlineData("", "products*", "GET", "/admin/products/detail/1", true)]
    [InlineData("GET", "/admin/products*", "GET", "/admin/products", true)]
    [InlineData("GET", "/admin/products*", "POST", "/admin/products/create", false)]
    [InlineData("", "/admin/users\n/admin/roles*", "GET", "/admin/roles/edit/2", true)]
    [InlineData("", "/admin/users\r\n/admin/roles*", "GET", "/admin/users", true)]
    [InlineData("", "/admin/users\r\n/admin/roles*", "GET", "/admin/users/create", false)]
    public void IsMatch_EvaluatesMethodAndMultilineWildcardRules(
        string httpMethodRule,
        string httpPathRule,
        string reqMethod,
        string reqPath,
        bool expected)
    {
        var perm = new AdminPermission
        {
            Name = "Test",
            Slug = "test",
            HttpMethod = httpMethodRule,
            HttpPath = httpPathRule
        };

        var matched = AdminPermissionMatcher.IsMatch(perm, reqMethod, reqPath, "admin");
        Assert.Equal(expected, matched);
    }
}
