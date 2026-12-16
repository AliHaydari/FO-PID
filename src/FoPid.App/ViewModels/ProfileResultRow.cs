using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

public enum PortHealth { ReportOnly, Passed, Failed, Unknown }

public sealed class ProfileResultRow
{
    private static readonly Converters.VerdictToGlyphConverter GlyphConverter = new();
    private readonly ILocalizer _loc;
    private readonly PortVerdict _actual;
    private readonly PortExpectation _expectation;
    private readonly bool _wrongProcess;
    private readonly (int Pid, DateTime? Started)[] _owners;

    public ProfileResultRow(ProfilePort target, PortDiagnosis? diagnosis, ILocalizer loc)
    {
        _loc = loc;
        _actual = diagnosis?.Verdict ?? PortVerdict.Indeterminate;
        _expectation = target.Expectation;
        Port = target.Port;
        Protocol = target.Protocol;
        Label = target.ToString();
        ServiceName = target.ServiceName;
        ExpectedProcess = _expectation == PortExpectation.Listening ? target.ExpectedProcess?.Trim() ?? "" : "";
        var owners = diagnosis is null ? [] : ProcessLabel.GetOwners(diagnosis);
        Owner = ProcessLabel.FormatOwners(owners);
        _owners = owners.Select(o => (o.Pid, o.Started)).ToArray();
        Health = Evaluate(target, diagnosis);
        if (diagnosis is null || Health != PortHealth.Passed || ExpectedProcess.Length == 0)
            return;

        // A shared port passes if any listener matches. Missing evidence cannot prove a mismatch.
        var unknown = owners.Length == 0 || (_actual == PortVerdict.OccupiedByHttpSys
            ? diagnosis.HttpSysRegistrations.Any(r => r.ProcessId <= 0)
            : diagnosis.SocketOwners.Any(s => s.ProcessId <= 0 && IsListener(s, target)));
        foreach (var owner in owners)
        {
            var match = owner.Label?.Matches(ExpectedProcess);
            if (match == true)
                return;
            unknown |= match is null;
        }
        _wrongProcess = !unknown;
        Health = unknown ? PortHealth.Unknown : PortHealth.Failed;
    }

    public int Port { get; }
    public PortProtocol Protocol { get; }
    public string Label { get; }
    public string ServiceName { get; }
    public string ExpectedProcess { get; }
    public string ExpectedText => ExpectedProcess.Length == 0 ? _loc[$"Health.{_expectation}"]
        : $"{_loc["Health.Listening"]} · {ExpectedProcess}";
    public string Verdict => _loc[$"Verdict.{_actual}.Short"];
    public string Glyph => (string)GlyphConverter.Convert(_actual, typeof(string), null!, string.Empty);
    public string Owner { get; }
    public PortHealth Health { get; }
    public string HealthText => _wrongProcess ? _loc["Health.WrongProcess"] : _loc[$"Health.{Health}"];
    public bool Passed => Health == PortHealth.Passed;
    public bool Failed => Health == PortHealth.Failed;
    public bool Unknown => Health == PortHealth.Unknown;
    public bool ReportOnly => Health == PortHealth.ReportOnly;
    public string ServiceLabel => string.IsNullOrEmpty(ServiceName) ? Label : $"{ServiceName} · {Label}";
    public string WatchResult => ReportOnly ? Verdict : HealthText;
    public bool SameState(ProfileResultRow other) =>
        Port == other.Port && Protocol == other.Protocol && _actual == other._actual &&
        Health == other.Health && _wrongProcess == other._wrongProcess && ProcessLabel.SameOwners(_owners, other._owners);

    public string AccessibleName => $"{ServiceName} {Label} · {ExpectedText} · {Verdict} · {HealthText} {Owner}".Trim();

    public override string ToString() => $"{Label} · {Verdict} {Owner}".TrimEnd();

    private static bool IsListener(SocketOwner socket, ProfilePort target) =>
        socket.LocalPort == target.Port && socket.Protocol == target.Protocol &&
        PortDiagnosticEngine.IsListener(socket, target.Protocol);

    private static PortHealth Evaluate(ProfilePort target, PortDiagnosis? diagnosis)
    {
        if (target.Expectation == PortExpectation.ReportOnly)
            return PortHealth.ReportOnly;
        if (diagnosis is null || diagnosis.Verdict == PortVerdict.Indeterminate)
            return PortHealth.Unknown;
        if (target.Expectation == PortExpectation.Free)
            return diagnosis.Verdict == PortVerdict.Free ? PortHealth.Passed : PortHealth.Failed;

        // A failed bind alone (10048) cannot establish that a server is listening.
        if (diagnosis.SocketOwners.Any(s => IsListener(s, target)))
            return PortHealth.Passed;

        return diagnosis.Verdict is PortVerdict.OccupiedByProcess or PortVerdict.OccupiedByHttpSys
            ? PortHealth.Unknown : PortHealth.Failed;
    }
}
