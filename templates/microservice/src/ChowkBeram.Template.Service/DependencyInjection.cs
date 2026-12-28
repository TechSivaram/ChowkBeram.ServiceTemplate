using ChowkBeram.Template.Persistence;
using ChowkBeram.Template.Service.Interfaces;
using ChowkBeram.Template.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChowkBeram.Template.Service;

public static class DependencyInjection
{
    public static IServiceCollection AddServiceLayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        return services.AddScoped<IItemService, ItemService>();
    }
}
