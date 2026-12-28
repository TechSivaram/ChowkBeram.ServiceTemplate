using ChowkBeram.Common.Observability;
using ChowkBeram.Common.Security;
using ChowkBeram.Common.Web;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace ChowkBeram.Template.API;

using ChowkBeram.Template.Service;

public sealed class Program
{
    public static async Task Main(string[] args)
    {
        var version = typeof(Program).Assembly.GetName().Version;
        if (Environment.GetEnvironmentVariable("OTEL_RESOURCE_ATTRIBUTES") is null)
            Environment.SetEnvironmentVariable("OTEL_RESOURCE_ATTRIBUTES", $"service.version={version}");
        await using var app = Build(WebApplication.CreateBuilder(args));
        app.Logger.LogInformation("Starting {Service} version {Version}", "ChowkBeram.Template", version);
        await app.RunAsync();
    }

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
        builder.Services.AddControllers();
        builder.Services.AddOpenApi();
        builder.Services.AddChowkBeramWeb();
        builder.Services.AddChowkBeramSecurity(config);
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());
        builder.Services.AddChowkBeramObservability(config["OTEL_SERVICE_NAME"] ?? "ChowkBeram.Template", config);
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        });
        builder.Services.AddServiceLayer(config);

        var app = builder.Build();
        if (config["Proxy:Address"] is { Length: > 0 } address)
        {
            var options = new ForwardedHeadersOptions
            {
                ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                    Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
                ForwardLimit = 1
            };
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            options.KnownProxies.Add(System.Net.IPAddress.Parse(address));
            app.UseForwardedHeaders(options);
        }
        if (config["PathBase"] is { Length: > 0 } prefix)
            app.UsePathBase(prefix);
        app.UseRouting();
        app.UseChowkBeramWeb();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready")
        }).AllowAnonymous();

        app.MapControllers();
        if (app.Environment.IsDevelopment())
            app.MapOpenApi().AllowAnonymous();

        return app;
    }
}
