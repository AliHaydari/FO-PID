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
        Func<RemediationOption, Task> executeAsync,
        bool isPrimary = false)
    {
        Option = option;
        _localizer = localizer;
        _executeAsync = executeAsync;
        IsPrimary = isPrimary;
        Title = localizer[option.TitleKey];
        Description = localizer[option.DescriptionKey];
    }

    public RemediationOption Option { get; }

    public bool IsPrimary { get; }

    public bool IsNotPrimary => !IsPrimary;

    public bool IsLowRisk => Option.Risk == RemediationRisk.Low;

    public bool IsMediumRisk => Option.Risk == RemediationRisk.Medium;

    public bool IsHighRisk => Option.Risk == RemediationRisk.High;

    public bool RequiresElevation => Option.RequiresElevation;

    public bool RequiresReboot => Option.RequiresReboot;

    public string RiskText => _localizer[$"PortCheck.Risk.{Option.Risk}"];

    public string RequiresAdminText => _localizer["PortCheck.Badge.RequiresAdmin"];

    public string RequiresRebootText => _localizer["PortCheck.Badge.RequiresReboot"];

    public string RecommendedText => _localizer["PortCheck.Recommended"];

    public string ApplyLabel => _localizer["PortCheck.Action.Apply"];

    public string Title { get; }

    public string Description { get; }

    [RelayCommand]
    private Task ExecuteAsync() => _executeAsync(Option);
}
