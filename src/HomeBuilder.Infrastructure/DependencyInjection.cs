using HomeBuilder.Application.Abstractions;
using HomeBuilder.Domain;
using HomeBuilder.Infrastructure.Catalog;
using HomeBuilder.Infrastructure.Persistence;
using HomeBuilder.Infrastructure.Recovery;
using Microsoft.Extensions.DependencyInjection;

namespace HomeBuilder.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<JsonPlanRepository>();
        services.AddSingleton<IPlanRepository>(sp => sp.GetRequiredService<JsonPlanRepository>());
        services.AddSingleton<IPlanSerializer>(sp => sp.GetRequiredService<JsonPlanRepository>());
        services.AddSingleton<IPlanExporter>(sp => sp.GetRequiredService<JsonPlanRepository>());
        services.AddSingleton<IPlanRecoveryStore, FilePlanRecoveryStore>();
        services.AddSingleton<ICatalogProvider, EmbeddedInteriorCatalog>();
        return services;
    }
}
