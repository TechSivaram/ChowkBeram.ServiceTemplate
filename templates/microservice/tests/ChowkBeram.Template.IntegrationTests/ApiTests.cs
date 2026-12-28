using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using ChowkBeram.Template.API;
using ChowkBeram.Template.API.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using ChowkBeram.Template.Persistence.Contexts;
using ChowkBeram.Template.Service.Interfaces;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace ChowkBeram.Template.IntegrationTests;

public sealed class ApiTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.invalid";
    private const string Audience = "test-api";
    private readonly RSA signingKey = RSA.Create(2048);
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:18").Build();
    private WebApplicationFactory<Program> factory = null!;

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();
        await using var db = new ServiceDbContext(new DbContextOptionsBuilder<ServiceDbContext>()
            .UseNpgsql(postgres.GetConnectionString()).Options);
        await db.Database.MigrateAsync();
        factory = new TestHost(postgres.GetConnectionString(), new RsaSecurityKey(signingKey.ExportParameters(false)));
    }

    public async Task DisposeAsync()
    {
        if (factory is not null)
            await factory.DisposeAsync();
        signingKey.Dispose();
        await postgres.DisposeAsync();
    }

    private sealed class TestHost(string connection, SecurityKey key, string environment = "Production") : WebApplicationFactory<Program>
    {
        // Supply startup settings before the entry point registers Common.Security.
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connection,
                    ["Security:Jwt:Authority"] = Issuer,
                    ["Security:Jwt:Audience"] = Audience,
                    ["PathBase"] = "/test"
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services =>
            {
                services.AddControllers().AddApplicationPart(typeof(AuthorizationProbeController).Assembly);
                // Deferred host arguments turn policy parent sections into empty strings.
                // Keep Common.Security's strict JSON policies intact and add only the test probe here.
                services.AddAuthorizationBuilder().AddPolicy("Test.Admin", policy =>
                    policy.RequireAuthenticatedUser().RequireRole("admin"));
            });
            builder.ConfigureServices(services =>
                services.PostConfigure<JwtBearerOptions>("Bearer", options =>
                {
                    var metadata = new OpenIdConnectConfiguration { Issuer = Issuer };
                    metadata.SigningKeys.Add(key);
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
                }));
        }
    }

    [Fact]
    public async Task ScopedServiceParticipatesInContextTransaction()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiceDbContext>();
        var items = scope.ServiceProvider.GetRequiredService<IItemService>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var created = await items.CreateAsync(new("transaction"), default);
        var id = created.Value!.Id;
        Assert.NotEqual(Guid.Empty, id);
        Assert.NotNull(await items.FindAsync(id, default));
        await transaction.RollbackAsync();
        Assert.Null(await items.FindAsync(id, default));
    }

    [Fact]
    public async Task OpenApiUsesHttpContracts()
    {
        using var development = new TestHost(postgres.GetConnectionString(),
            new RsaSecurityKey(signingKey.ExportParameters(false)), "Development");
        using var client = development.CreateClient();
        var schema = await client.GetStringAsync("/openapi/v1.json");
        Assert.Contains("ItemResponse", schema);
        Assert.DoesNotContain("ItemEntity", schema);
        Assert.DoesNotContain("ServiceDbContext", schema);
    }

    [Fact]
    public async Task DefaultPolicyAndRolesAreEnforced()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/test-auth")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/test-auth/role")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token("admin"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/test-auth")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/test-auth/role")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token("other", role: "admin"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/test-auth/role")).StatusCode);
    }

    private string Token(string scope, string fault = "", string role = "reader")
    {
        using var wrongKey = RSA.Create(2048);
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = fault == "issuer" ? "https://other.invalid" : Issuer,
            Audience = fault == "audience" ? "other" : Audience,
            TokenType = fault == "type" ? "JWT" : "at+jwt",
            Subject = new ClaimsIdentity([new Claim("sub", "tester"), new Claim("scope", scope), new Claim("roles", role)]),
            NotBefore = now.AddHours(-2),
            IssuedAt = now.AddHours(-2),
            Expires = fault == "expired" ? now.AddHours(-1) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(fault == "signature" ? wrongKey : signingKey), SecurityAlgorithms.RsaSha256)
        });
    }

    [Fact]
    public async Task ProbesReflectDatabaseAvailability()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        await postgres.StopAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task BearerBoundaryAndScopes()
    {
        using var client = factory.CreateClient();
        const string status = "/api/v1/status";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(status)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/items", new { name = "one" })).StatusCode);
        foreach (var fault in new[] { "signature", "issuer", "audience", "expired", "type" })
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("items.read", fault));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(status)).StatusCode);
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("items.read"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(status)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/items", new { name = "one" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }

    [Fact]
    public async Task ValidationAndPersistenceThroughPrefixedApi()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("items.read items.write"));
        const string route = "/test/api/v1/items";
        var invalid = await client.PostAsJsonAsync(route, new { name = " " });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        var created = await client.PostAsJsonAsync(route, new { name = " example " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await created.Content.ReadFromJsonAsync<ItemResponse>();
        Assert.NotNull(item);
        Assert.Equal("example", item.Name);
        Assert.Equal($"{route}/{item.Id}", created.Headers.Location!.AbsolutePath);
        var saved = await client.GetFromJsonAsync<ItemResponse>(created.Headers.Location);
        Assert.Equal(item.Id, saved!.Id);
        Assert.Equal(item.Name, saved.Name);
        Assert.Equal(TimeSpan.Zero, saved.CreatedUtc.Offset);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{route}/{Guid.NewGuid()}")).StatusCode);
    }
}
