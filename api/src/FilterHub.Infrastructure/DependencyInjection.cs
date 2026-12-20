using FilterHub.Application.Abstractions;
using FilterHub.Application.Catalogue;
using FilterHub.Application.Media;
using FilterHub.Application.Orders;
using FilterHub.Application.Settings;
using FilterHub.Infrastructure.Media;
using FilterHub.Infrastructure.Persistence;
using FilterHub.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FilterHub.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "FilterHub";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. Set it with user-secrets or the ConnectionStrings__{ConnectionStringName} environment variable.");

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IBannerRepository, BannerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<ISettingRepository, SettingRepository>();
        services.AddSingleton<IMediaStorage, FileSystemMediaStorage>();
        services.AddScoped<DevelopmentSeeder>();
        return services;
    }
}
