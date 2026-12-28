using ChowkBeram.Common.Data;
using ChowkBeram.Template.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ChowkBeram.Template.Persistence;

internal static class DependencyInjection
{
    internal static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("DefaultConnection")))
            throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection.");

        services.AddChowkBeramPostgres<ServiceDbContext>(configuration);
        services.AddHealthChecks().AddCheck<DatabaseCheck>("postgres", tags: ["ready"],
            timeout: TimeSpan.FromSeconds(4));
    }
}

internal sealed class DatabaseCheck(ServiceDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database unavailable.");
    }
}
