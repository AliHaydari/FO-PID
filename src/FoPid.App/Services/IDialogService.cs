using Microsoft.UI.Xaml;

namespace FoPid.App.Services;

public interface IDialogService
{
    void SetXamlRoot(XamlRoot xamlRoot);

    Task<bool> ShowConfirmationAsync(string title, string body, string confirmLabel, string closeLabel);

    Task<bool> ShowRemediationAsync(RemediationDialogRequest request);

    Task<bool> ConfigureProjectHealthAsync(ProjectProfile draft);

    Task<string?> PickProjectFolderAsync();

    Task<bool> PreviewImportAsync(ProjectProfile draft, int skipped, IReadOnlySet<string> existingNames);

    Task ShowMessageAsync(string title, string body, string closeLabel);

    Task ShowExceptionAsync(string title, string message, string copyLabel, string closeLabel);

    Task<string?> PromptTextAsync(string title, string body, string defaultText, string confirmLabel, string closeLabel);
}
