using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin;

/// <summary>
/// Shashlik.Admin 服务构建器接口，供数据库提供程序与扩展插件链式注册服务
/// </summary>
public interface IShashlikAdminBuilder
{
    IServiceCollection Services { get; }
    ShashlikAdminOptions Options { get; }
}

public static class ShashlikAdminBuilderExtensions
{
    public static IServiceCollection AddAdminResource<TResource>(this IServiceCollection services)
        where TResource : class, IAdminResource
    {
        services.AddSingleton<IAdminResource, TResource>();
        return services;
    }

    public static IShashlikAdminBuilder AddResource<TResource>(this IShashlikAdminBuilder builder)
        where TResource : class, IAdminResource
    {
        builder.Services.AddAdminResource<TResource>();
        return builder;
    }
}
