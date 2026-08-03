namespace FuPid.App.Services;

public interface IDialogService
{
    Task<bool> ShowConfirmationAsync(string title, string body);
}
