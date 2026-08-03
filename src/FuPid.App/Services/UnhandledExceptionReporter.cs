using FuPid.App.Localization;
using Microsoft.UI.Xaml;

namespace FuPid.App.Services;

public static class UnhandledExceptionReporter
{
    private static int _isReporting;

    public static void Register(Application app)
    {
        app.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        FileLogger.LogException("UnhandledException", e.Exception);
        e.Handled = true;
        TryShowDialog(e.Exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        FileLogger.LogException("UnobservedTaskException", e.Exception);
        TryShowDialog(e.Exception);
    }

    private static void TryShowDialog(Exception exception)
    {
        if (Interlocked.Exchange(ref _isReporting, 1) == 1)
            return;

        try
        {
            var dispatcher = App.MainWindow?.DispatcherQueue;
            if (dispatcher is null)
            {
                Interlocked.Exchange(ref _isReporting, 0);
                return;
            }

            dispatcher.TryEnqueue(async () =>
            {
                try
                {
                    var localizer = App.GetService<ILocalizer>();
                    var dialogService = App.GetService<IDialogService>();
                    await dialogService.ShowExceptionAsync(
                        localizer["Dialog.UnexpectedError"],
                        exception.ToString(),
                        localizer["Common.Copy"],
                        localizer["Dialog.Close"]);
                }
                catch (Exception ex)
                {
                    FileLogger.LogException("Exception dialog failed", ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _isReporting, 0);
                }
            });
        }
        catch (Exception ex)
        {
            FileLogger.LogException("Exception reporter failed", ex);
            Interlocked.Exchange(ref _isReporting, 0);
        }
    }
}
