using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace ServiceSeed.Tests;

using ServiceSeed.Api;
using ServiceSeed.BL;

public sealed class ApiTests
{
    private static async Task<WebApplication> StartAsync(string database, bool testIdentity = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = database;
        builder.Configuration["Security:Jwt:Authority"] = "https://issuer.example.invalid";
        builder.Configuration["Security:Jwt:Audience"] = "integration-test";
        if (testIdentity)
        {
            builder.Services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestIdentity>("Fixture", null);
            builder.Services.PostConfigure<AuthenticationOptions>(options => options.DefaultScheme = "Fixture");
        }

        var app = Program.Build(builder);
        await app.StartAsync();
        return app;
    }

    [Fact]
    public async Task LiveIsPublicAndUnauthenticatedApiUsesRealBearerChallenge()
    {
        await using var app = await StartAsync("Host=127.0.0.1;Port=1;Timeout=1");
        using var client = app.GetTestClient();
        using var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        using var response = await client.GetAsync($"/items/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
        using var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    [Trait("Database", "Postgres")]
    public async Task AppliesScopesAndRoundTripsThroughPostgres()
    {
        var database = Environment.GetEnvironmentVariable("ConnectionStrings__TestPostgres")
            ?? throw new InvalidOperationException("Provide a disposable test database with db/001_items.sql applied.");
        await using var app = await StartAsync(database, testIdentity: true);
        using var client = app.GetTestClient();
        using var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Scopes", "items.read");
        using var denied = await client.PostAsJsonAsync("/items", new CreateItem("sample"));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var missing = await client.GetAsync($"/items/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Test-Scopes");
        client.DefaultRequestHeaders.Add("X-Test-Scopes", "items.read items.write");
        using var invalid = await client.PostAsJsonAsync("/items", new CreateItem("  "));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var created = await client.PostAsJsonAsync("/items", new CreateItem("  sample "));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await created.Content.ReadFromJsonAsync<Item>();
        Assert.Equal("sample", saved!.Name);
        Assert.Equal($"/items/{saved.Id}", created.Headers.Location!.OriginalString);
        Assert.Equal(saved, await client.GetFromJsonAsync<Item>(created.Headers.Location));
    }

    private sealed class TestIdentity(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[] { new Claim("scope", Request.Headers["X-Test-Scopes"].ToString()) };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
