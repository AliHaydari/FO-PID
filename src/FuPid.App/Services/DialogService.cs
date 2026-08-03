namespace FuPid.App.Services;

/// <summary>Stub until T11 wires ContentDialog with XamlRoot.</summary>
public sealed class DialogService : IDialogService
{
    public Task<bool> ShowConfirmationAsync(string title, string body) => Task.FromResult(false);
}
