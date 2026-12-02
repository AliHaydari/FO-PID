using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace FoPid.App.Services;

public interface IToastService
{
    void Show(string title, string body);
}

public sealed class ToastService : IToastService
{
    public void Show(string title, string body)
    {
        try
        {
            AppNotificationManager.Default.Show(
                new AppNotificationBuilder().AddText(title).AddText(body).BuildNotification());
        }
        catch
        {
            // Notifications are best-effort.
        }
    }
}
