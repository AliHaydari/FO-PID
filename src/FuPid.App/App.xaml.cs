using FuPid.App.Services;
using FuPid.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace FuPid.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();

        AppDataPaths.EnsureRootDirectory();

        var services = new ServiceCollection();
        services.AddFuPidCore();
        services.AddFuPidApp();
        Services = services.BuildServiceProvider();

        var settings = GetService<ISettingsStore>().Load();
        GetService<IThemeService>().Apply(settings.Theme);
    }

    public static T GetService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var window = new MainWindow(GetService<ViewModels.ShellViewModel>());
        window.Activate();
        GetService<IThemeService>().Apply(GetService<ISettingsStore>().Load().Theme);
    }
}
