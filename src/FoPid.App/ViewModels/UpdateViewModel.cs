using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Versioning;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public partial class UpdateViewModel : ObservableObject
{
    private readonly ILocalizer _loc;
    private readonly IUpdateChecker _checker;
    private readonly string _current = AppVersionFormatter.FromAssembly(typeof(App).Assembly);
    private UpdateCheckResult? _latest;

    public UpdateViewModel(ILocalizer loc, IUpdateChecker checker)
    {
        _loc = loc;
        _checker = checker;
        loc.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ILocalizer.Language))
                OnPropertyChanged(string.Empty);
        };
    }

    public HorizontalAlignment Corner => _loc.FlowDirection == FlowDirection.RightToLeft
        ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    public string Title => _loc["Update.Title"];
    public string ReviewLabel => _loc["Update.Review"];
    public string LaterLabel => _loc["Update.Later"];
    public string InstalledLabel => _loc.Format("Update.Installed", _current);
    public string AvailableLabel => _loc.Format("Update.Available", _latest?.Version ?? "");
    public bool HasUpdate => _latest?.IsNewer == true;
    public Uri? ReleaseUri => Uri.TryCreate(_latest?.Url, UriKind.Absolute, out var uri) ? uri : null;
    public bool HasRelease => ReleaseUri != null;
    public string NotesTitle => _loc.Format("Update.NotesTitle", _latest?.Version ?? "");
    public string GitHubLabel => _loc["Update.GitHub"];
    public string Notes
    {
        get
        {
            var text = ReleaseNotes.Format(_latest?.Notes, _loc.Language);
            return text.Length == 0 ? _loc["Update.NoNotes"] : text;
        }
    }

    public string Status => IsChecking ? _loc["Update.Checking"] : _latest switch
    {
        null => InstalledLabel,
        { Succeeded: false } => _loc["Update.Failed"],
        { IsNewer: true } => AvailableLabel,
        _ => _loc["Update.UpToDate"],
    };

    [ObservableProperty]
    public partial bool ShowNotice { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyCanExecuteChangedFor(nameof(CheckNowCommand))]
    public partial bool IsChecking { get; private set; }

    [RelayCommand]
    public void Dismiss() => ShowNotice = false;

    private bool CanCheck() => !IsChecking;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private Task CheckNowAsync() => CheckAsync(false);

    public async Task CheckAsync(bool notify)
    {
        if (IsChecking) return;
        IsChecking = true;
        try
        {
            _latest = await _checker.CheckAsync(_current);
            ShowNotice = notify && HasUpdate;
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            IsChecking = false;
        }
    }
}
