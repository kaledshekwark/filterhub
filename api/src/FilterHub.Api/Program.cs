using System.Text.Json;
using System.Text.Json.Serialization;
using FilterHub.Api.Auth;
using FilterHub.Api.Errors;
using FilterHub.Api.Health;
using FilterHub.Api.Media;
using FilterHub.Api.Middleware;
using FilterHub.Api.OpenApi;
using FilterHub.Api.RateLimiting;
using FilterHub.Api.Validation;
using FilterHub.Application;
using FilterHub.Infrastructure;
using FilterHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddMedia(builder.Configuration, builder.Environment);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAppRateLimiting(builder.Configuration);

static void ConfigureJson(JsonSerializerOptions json)
{
    json.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow; // unknown properties are a 400, not silently ignored
    json.Converters.Add(new JsonStringEnumConverter());
}

builder.Services.AddControllers(options => options.Filters.Add<FluentValidationFilter>())
    // Otherwise routing answers an upload with the wrong content type with 415 before it checks who is calling.
    .ConfigureApiBehaviorOptions(options => options.SuppressConsumesConstraintForFormFileParameters = true)
    .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions)); // used by OpenAPI and ProblemDetails

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx => ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddDocumentTransformer<HealthDocumentTransformer>();
    options.AddOperationTransformer<AuthorizeOperationTransformer>();
    options.AddOperationTransformer<CamelCaseQueryTransformer>();
    options.AddOperationTransformer<FileUploadTransformer>();
});

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

const string WebCorsPolicy = "web";
builder.Services.AddCors(options => options.AddPolicy(WebCorsPolicy, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials())); // the refresh cookie needs credentials

var app = builder.Build();

app.UseMiddleware<RequestTimingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(); // empty 401/403/404 responses get a ProblemDetails body
app.UseMiddleware<SecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMediaFiles();
app.UseCors(WebCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi(); // /openapi/v1.json
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "FilterHub API v1");
    options.RoutePrefix = "docs";
    options.DocumentTitle = "FilterHub API";
});

app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });
app.MapControllers();

// dotnet run --project api/src/FilterHub.Api -- reset-dev-passwords
if (args.Contains("reset-dev-passwords"))
{
    if (!app.Environment.IsDevelopment())
    {
        await Console.Error.WriteLineAsync("reset-dev-passwords only runs in the Development environment.");
        Environment.ExitCode = 1;
        return;
    }

    using var scope = app.Services.CreateScope();
    try
    {
        await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().ResetPasswordsAsync();
        Console.WriteLine("Demo admin and editor passwords were reset.");
    }
    catch (InvalidOperationException ex)
    {
        await Console.Error.WriteLineAsync(ex.Message);
        Environment.ExitCode = 1;
    }

    return;
}

if (app.Environment.IsDevelopment() && app.Configuration.GetValue("Seed:Enabled", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync();
}

await app.RunAsync();

/// <summary>Exposed so WebApplicationFactory can boot the app in integration tests.</summary>
public partial class Program;
