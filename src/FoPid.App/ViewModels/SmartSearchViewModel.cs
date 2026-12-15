using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Services;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

public sealed partial class SmartSearchViewModel(
    ShellViewModel shell, PortCheckViewModel check, AllPortsViewModel all, RangeScanViewModel range) : ObservableObject
{
    [ObservableProperty]
    public partial string Query { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial ProfileResultRow[] Results { get; set; } = [];

    public bool HasResults => Results.Length > 0;

    partial void OnQueryChanged(string value)
    {
        SearchCommand.Cancel();
        Error = null;
        Results = [];
    }

    [RelayCommand]
    private async Task SearchAsync(CancellationToken ct)
    {
        Error = null;
        Results = [];
        try
        {
            switch (SmartSearchQuery.Parse(Query))
            {
                case SmartSearchQuery.Pid pid:
                    if (!shell.OpenPidLookupCommand.CanExecute(pid.Id))
                        Error = shell.Loc["SmartSearch.Busy"];
                    else
                        await shell.OpenPidLookupCommand.ExecuteAsync(pid.Id);
                    break;
                case SmartSearchQuery.Process process:
                    all.SearchText = process.Name;
                    all.ProtocolFilterIndex = 0;
                    all.ListeningOnly = false;
                    all.ShowChanges = false;
                    shell.SelectPage("AllPorts");
                    await all.LoadSocketsAsync();
                    break;
                case SmartSearchQuery.Range scan:
                    if (range.IsScanning)
                    {
                        Error = shell.Loc["SmartSearch.Busy"];
                        break;
                    }
                    range.FromPort = scan.From;
                    range.ToPort = scan.To;
                    range.ProtocolIndex = scan.Protocol == PortProtocol.Udp ? 1 : 0;
                    range.DeepProbe = false;
                    shell.SelectPage("RangeScan");
                    await range.ScanCommand.ExecuteAsync(null);
                    break;
                case SmartSearchQuery.Ports { Items: [var single] }:
                    if (check.IsChecking)
                    {
                        Error = shell.Loc["SmartSearch.Busy"];
                        break;
                    }
                    shell.SelectPage("PortCheck");
                    await check.CheckRecentCommand.ExecuteAsync(new RecentCheck(single.Port, single.Protocol));
                    // Discard the pasted URL or message without overwriting a new query.
                    if (!ct.IsCancellationRequested)
                        Query = single.Protocol == PortProtocol.Udp ? $"{single.Port}/udp" : single.Port.ToString();
                    break;
                case SmartSearchQuery.Ports batch:
                    var rows = await check.DiagnosePortsAsync(batch.Items, ct);
                    if (!ct.IsCancellationRequested)
                        Results = rows;
                    break;
                default:
                    Error = shell.Loc["SmartSearch.Invalid"];
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // The input changed or the user cancelled the range scan.
        }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested)
                Error = shell.Loc["SmartSearch.Failed"];
        }
    }

    [RelayCommand]
    private Task OpenResultAsync(ProfileResultRow row)
    {
        Query = row.Label;
        return SearchCommand.ExecuteAsync(null);
    }
}
