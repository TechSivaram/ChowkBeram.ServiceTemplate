using ChowkBeram.Common.Data;
using ChowkBeram.Common.Observability;
using ChowkBeram.Common.Security;
using ChowkBeram.Common.Web;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ServiceSeed.Api;

using ServiceSeed.BL;
using ServiceSeed.DL;

public static class Program
{
    public static async Task Main(string[] args)
    {
        await using var app = Build(WebApplication.CreateBuilder(args));
        await app.RunAsync();
    }

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        if (string.IsNullOrWhiteSpace(config.GetConnectionString("DefaultConnection")))
            throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection.");

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
        builder.Services.AddChowkBeramWeb();
        builder.Services.AddChowkBeramSecurity(config);
        builder.Services.AddChowkBeramObservability(config["OTEL_SERVICE_NAME"] ?? "ServiceSeed", config);
        builder.Services.AddChowkBeramPostgres<ServiceDbContext>(config);
        builder.Services.AddScoped<IItemStore>(services => services.GetRequiredService<ServiceDbContext>());
        builder.Services.AddScoped<ItemService>();
        builder.Services.AddHealthChecks().AddCheck<SchemaCheck>("postgres", tags: ["ready"],
            timeout: TimeSpan.FromSeconds(4));

        var app = builder.Build();
        app.UseChowkBeramWeb();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready")
        }).AllowAnonymous();

        app.MapGet("/items/{id:guid}", async (Guid id, ItemService items, CancellationToken ct) =>
        {
            var item = await items.FindAsync(id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        }).RequireAuthorization("Items.Read");

        app.MapPost("/items", async (CreateItem request, ItemService items, CancellationToken ct) =>
        {
            var result = await items.CreateAsync(request.Name, ct);
            if (!result.IsSuccess)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [result.Error.Message] });

            var item = result.Value!;
            return Results.Created($"/items/{item.Id}", item);
        }).RequireAuthorization("Items.Write");

        return app;
    }
}

public sealed record CreateItem(string? Name);

internal sealed class SchemaCheck(ServiceDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await db.CheckSchemaAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
