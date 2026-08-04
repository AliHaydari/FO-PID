using FoPid.App.Services;
using FoPid.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace FoPid.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();

        AppDataPaths.EnsureRootDirectory();
        UnhandledExceptionReporter.Register(this);

        var services = new ServiceCollection();
        services.AddFoPidCore();
        services.AddFoPidApp();
        Services = services.BuildServiceProvider();

        var settings = GetService<ISettingsStore>().Load();
        GetService<IThemeService>().Apply(settings.Theme);
    }

    public static T GetService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow(GetService<ViewModels.ShellViewModel>());
        MainWindow.Activate();
        GetService<IThemeService>().Apply(GetService<ISettingsStore>().Load().Theme);
    }
}
