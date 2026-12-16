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
    private readonly string _httpExpectation;
    private HttpHealthResult? _http;

    internal static async Task<ProfileResultRow> CheckAsync(
        ProfilePort target, PortDiagnosis diagnosis, ILocalizer loc, CancellationToken ct)
    {
        var row = new ProfileResultRow(target, diagnosis, loc);
        if (row.Passed && HttpHealthCheck.Enabled(target))
        {
            var listeners = diagnosis.SocketOwners.Where(s => IsListener(s, target));
            if (row.ExpectedProcess.Length > 0 && diagnosis.Verdict != PortVerdict.OccupiedByHttpSys)
            {
                // Different processes can own the IPv4 and IPv6 bindings on the same port.
                var matching = ProcessLabel.GetOwners(diagnosis)
                    .Where(o => o.Label?.Matches(row.ExpectedProcess) == true).Select(o => o.Pid).ToHashSet();
                listeners = listeners.Where(s => matching.Contains(s.ProcessId));
            }
            row._http = await HttpHealthCheck.CheckAsync(target, listeners, ct);
            if (!row._http.Healthy)
                row.Health = PortHealth.Failed;
        }
        return row;
    }

    public ProfileResultRow(ProfilePort target, PortDiagnosis? diagnosis, ILocalizer loc)
    {
        _loc = loc;
        _actual = diagnosis?.Verdict ?? PortVerdict.Indeterminate;
        _expectation = target.Expectation;
        Port = target.Port;
        Protocol = target.Protocol;
        Label = target.ToString();
        ServiceName = target.ServiceName;
        _httpExpectation = HttpHealthCheck.Enabled(target)
            ? $"{Environment.NewLine}{(target.HttpHealthUseHttps ? "HTTPS" : "HTTP")} {target.HttpHealthPath.Trim()}" : "";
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
    public string ExpectedText => _loc[$"Health.{_expectation}"] +
        (ExpectedProcess.Length == 0 ? "" : $" · {ExpectedProcess}") + _httpExpectation;
    public string Verdict => _loc[$"Verdict.{_actual}.Short"];
    public string Glyph => (string)GlyphConverter.Convert(_actual, typeof(string), null!, string.Empty);
    public string Owner { get; }
    public PortHealth Health { get; private set; }
    public string HealthText => _http is not null ? _loc[_http.Healthy ? "HttpHealth.Healthy" : "HttpHealth.Unhealthy"]
        : _wrongProcess ? _loc["Health.WrongProcess"] : _loc[$"Health.{Health}"];
    public string HttpText => _http switch
    {
        { ElapsedMs: { } elapsed } => _loc.Format("HttpHealth.Result", _http.ErrorKey is { } error
            ? _loc[error] : $"HTTP {_http.StatusCode}", elapsed),
        { ErrorKey: { } key } => _loc[key],
        _ => ""
    };
    public bool Passed => Health == PortHealth.Passed;
    public bool Failed => Health == PortHealth.Failed;
    public bool Unknown => Health == PortHealth.Unknown;
    public bool ReportOnly => Health == PortHealth.ReportOnly;
    public string ServiceLabel => string.IsNullOrEmpty(ServiceName) ? Label : $"{ServiceName} · {Label}";
    public string WatchResult => ReportOnly ? Verdict : _http is null ? HealthText : $"{HealthText} · {HttpText}";
    public bool SameState(ProfileResultRow other) =>
        Port == other.Port && Protocol == other.Protocol && _actual == other._actual &&
        _http?.StatusCode == other._http?.StatusCode && _http?.ErrorKey == other._http?.ErrorKey &&
        Health == other.Health && _wrongProcess == other._wrongProcess && ProcessLabel.SameOwners(_owners, other._owners);

    public string AccessibleName => $"{ServiceLabel} · {ExpectedText} · {Verdict} · {HealthText}" +
        (HttpText.Length == 0 ? "" : $" · {HttpText}") + (Owner.Length == 0 ? "" : $" {Owner}");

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
