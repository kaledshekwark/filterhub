using FilterHub.Application.Media;
using FilterHub.Infrastructure.Media;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace FilterHub.Api.Media;

public static class MediaSetup
{
    public static IServiceCollection AddMedia(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.Configure<MediaOptions>(configuration.GetSection(MediaOptions.SectionName));
        services.PostConfigure<MediaOptions>(o => o.RootPath = Path.GetFullPath(o.RootPath, environment.ContentRootPath));
        return services;
    }

    /// <summary>Serves the processed images publicly under /media.</summary>
    public static IApplicationBuilder UseMediaFiles(this WebApplication app)
    {
        var root = app.Services.GetRequiredService<IOptions<MediaOptions>>().Value.RootPath;
        Directory.CreateDirectory(root);
        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(root),
            RequestPath = MediaRules.UrlPrefix.TrimEnd('/'),

            // Names are random and files never change, so browsers may cache them for a year.
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable",
        });
    }
}
