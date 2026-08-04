using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

public sealed partial class RemediationOptionViewModel : ObservableObject
{
    private readonly Func<RemediationOption, Task> _executeAsync;
    private readonly ILocalizer _localizer;

    public RemediationOptionViewModel(
        RemediationOption option,
        ILocalizer localizer,
        Func<RemediationOption, Task> executeAsync)
    {
        Option = option;
        _localizer = localizer;
        _executeAsync = executeAsync;
        Title = localizer[option.TitleKey];
        Description = localizer[option.DescriptionKey];
    }

    public RemediationOption Option { get; }

    public string Title { get; }

    public string Description { get; }

    [RelayCommand]
    private Task ExecuteAsync() => _executeAsync(Option);
}
