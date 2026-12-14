using System.Text.RegularExpressions;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

/// <summary>
/// 路由级 RBAC 权限匹配器（支持 HTTP 方法逗号分隔、多行路径规则、* 通配符及前缀自动归一化）
/// </summary>
public static class AdminPermissionMatcher
{
    public static bool IsMatch(AdminPermission permission, string httpMethod, string requestPath, string normalizedPrefix)
    {
        if (!IsMethodMatch(permission.HttpMethod, httpMethod))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(permission.HttpPath))
        {
            return false;
        }

        var relRequestPath = NormalizePath(requestPath, normalizedPrefix);
        var rules = permission.HttpPath.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var rawRule in rules)
        {
            if (IsPathRuleMatch(rawRule, relRequestPath, normalizedPrefix))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsPathRuleMatch(string rawRule, string normalizedRequestRelativePath, string normalizedPrefix)
    {
        var rule = rawRule.Trim();
        if (string.IsNullOrEmpty(rule)) return false;
        if (rule == "*") return true;

        var normalizedRule = NormalizePath(rule, normalizedPrefix);
        if (normalizedRule == "*" || normalizedRule == "/*") return true;

        var pattern = "^" + Regex.Escape(normalizedRule).Replace("\\*", ".*") + "$";
        return Regex.IsMatch(normalizedRequestRelativePath, pattern, RegexOptions.IgnoreCase);
    }

    public static bool IsMethodMatch(string? ruleMethods, string httpMethod)
    {
        if (string.IsNullOrWhiteSpace(ruleMethods)) return true;

        var methods = ruleMethods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (methods.Length == 0) return true;

        foreach (var m in methods)
        {
            if (m == "*" || m.Equals(httpMethod, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 将请求路径或规则路径统一规范化为相对于后台前缀的路径（以 / 开头，去除末尾 /）
    /// 例如 prefix="admin" 时："/admin/products*"、"/products*"、"products*" 均规范化为 "/products*"
    /// </summary>
    public static string NormalizePath(string path, string normalizedPrefix)
    {
        var p = path.Trim();
        if (string.IsNullOrEmpty(p) || p == "/") return "/";
        if (p == "*") return "*";

        // 剥离查询字符串（如果有）
        var qIdx = p.IndexOf('?');
        if (qIdx >= 0) p = p[..qIdx];

        if (!p.StartsWith('/'))
        {
            p = "/" + p;
        }

        if (!string.IsNullOrEmpty(normalizedPrefix))
        {
            var prefixSegment = "/" + normalizedPrefix;
            if (p.Equals(prefixSegment, StringComparison.OrdinalIgnoreCase))
            {
                return "/";
            }

            if (p.StartsWith(prefixSegment + "/", StringComparison.OrdinalIgnoreCase))
            {
                p = p[prefixSegment.Length..];
            }
            else if (p.StartsWith(prefixSegment + "*", StringComparison.OrdinalIgnoreCase))
            {
                p = p[prefixSegment.Length..];
            }
        }

        if (p == "*") return "*";
        if (p.Length > 1 && p.EndsWith('/'))
        {
            p = p.TrimEnd('/');
        }

        return p;
    }
}
