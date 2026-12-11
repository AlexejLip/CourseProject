using Microsoft.Extensions.DependencyInjection;

namespace HomeBuilder.Rendering;

public static class DependencyInjection
{
    public static IServiceCollection AddRendering(this IServiceCollection services)
    {
        services.AddSingleton(_ => new RenderFrameBuffer(800, 600));
        services.AddTransient<DepthRasterizer>();
        return services;
    }
}
