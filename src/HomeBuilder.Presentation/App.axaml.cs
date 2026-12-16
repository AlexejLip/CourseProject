using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HomeBuilder.Application;
using HomeBuilder.Infrastructure;
using HomeBuilder.Presentation.Controls;
using HomeBuilder.Presentation.ViewModels;
using HomeBuilder.Presentation.Views;
using HomeBuilder.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace HomeBuilder.Presentation;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        DigitOnlyInput.Attach();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = new ServiceCollection();
            services.AddApplication().AddInfrastructure().AddRendering().AddPresentation();
            var provider = services.BuildServiceProvider();
            desktop.MainWindow = new MainWindow
            {
                DataContext = provider.GetRequiredService<MainViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
