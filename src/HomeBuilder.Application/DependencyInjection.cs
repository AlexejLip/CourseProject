using Microsoft.Extensions.DependencyInjection;

namespace HomeBuilder.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<PlanDocumentService>();
        services.AddTransient<LayoutGenerator>();
        return services;
    }
}
