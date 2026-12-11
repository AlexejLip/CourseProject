using HomeBuilder.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace HomeBuilder.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        services.AddSingleton<MainViewModel>();
        return services;
    }
}
