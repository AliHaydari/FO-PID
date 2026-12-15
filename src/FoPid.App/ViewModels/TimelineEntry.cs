using FoPid.App.Localization;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

// Retain only the display fields and process identities, never a full diagnosis or command line.
public sealed class TimelineEntry
{
    private readonly ILocalizer _loc;
    private readonly (int Pid, DateTime? Started)[] _owners;

    public TimelineEntry(PortDiagnosis diagnosis, ILocalizer loc, bool initial)
    {
        _loc = loc;
        CheckedAt = diagnosis.CheckedAt.ToLocalTime();
        Target = new RecentCheck(diagnosis.Port, diagnosis.Protocol);
        Verdict = diagnosis.Verdict;
        IsInitial = initial;

        var owners = OwnerIds(diagnosis).Where(pid => pid > 0).Distinct().Order().Select(pid =>
        {
            var process = diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid);
            var name = process is null
                ? Path.GetFileName(diagnosis.HttpSysRegistrations.FirstOrDefault(r => r.ProcessId == pid)?.ImageName)
                : ProcessLabel.From(process).Name;
            return (Pid: pid, Started: process?.StartTime, Name: name);
        }).ToArray();

        _owners = owners.Select(o => (o.Pid, o.Started)).ToArray();
        Owner = string.Join(" · ", owners.Select(o => string.IsNullOrWhiteSpace(o.Name)
            ? $"PID {o.Pid}" : $"{o.Name} (PID {o.Pid})"));
    }

    public DateTimeOffset CheckedAt { get; }
    public string Time => CheckedAt.ToString("HH:mm:ss");
    public string Timestamp => CheckedAt.ToString("G");
    public RecentCheck Target { get; }
    public PortVerdict Verdict { get; }
    public bool IsInitial { get; }
    public string Owner { get; }
    public string Status => _loc[$"Verdict.{Verdict}.Short"];
    public string InitialLabel => _loc["Timeline.Initial"];

    public bool SameState(TimelineEntry other)
    {
        if (Target != other.Target || Verdict != other.Verdict || _owners.Length != other._owners.Length)
            return false;

        // A process may exit between the socket snapshot and the process query.
        foreach (var (a, b) in _owners.Zip(other._owners))
            if (a.Pid != b.Pid || (a.Started.HasValue && b.Started.HasValue && a.Started != b.Started))
                return false;

        return true;
    }

    private static IEnumerable<int> OwnerIds(PortDiagnosis diagnosis)
    {
        if (diagnosis.Verdict == PortVerdict.OccupiedByHttpSys)
            return diagnosis.HttpSysRegistrations.Select(r => r.ProcessId);
        if (diagnosis.Verdict != PortVerdict.OccupiedByProcess)
            return [];
        if (diagnosis.SocketOwners.Count == 0)
            return diagnosis.Processes.Select(p => p.ProcessId);

        return diagnosis.SocketOwners.Where(s => s.LocalPort == diagnosis.Port && s.Protocol == diagnosis.Protocol
            && PortDiagnosticEngine.IsListener(s, diagnosis.Protocol)).Select(s => s.ProcessId);
    }
}
