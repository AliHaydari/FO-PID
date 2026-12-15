using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

public enum PortHealth { ReportOnly, Passed, Failed, Unknown }

public sealed class ProfileResultRow(ProfilePort target, PortDiagnosis? diagnosis, ILocalizer loc)
{
    private static readonly Converters.VerdictToGlyphConverter GlyphConverter = new();
    private readonly PortVerdict _actual = diagnosis?.Verdict ?? PortVerdict.Indeterminate;

    public int Port => target.Port;
    public PortProtocol Protocol => target.Protocol;
    public string Label => target.ToString();
    public string ServiceName => target.ServiceName;
    public string ExpectedText => loc[$"Health.{target.Expectation}"];
    public string Verdict => loc[$"Verdict.{_actual}.Short"];
    public string Glyph => (string)GlyphConverter.Convert(_actual, typeof(string), null!, string.Empty);
    public string Owner { get; } = OwnerText(diagnosis);
    public PortHealth Health { get; } = Evaluate(target, diagnosis);
    public string HealthText => loc[$"Health.{Health}"];
    public bool Passed => Health == PortHealth.Passed;
    public bool Failed => Health == PortHealth.Failed;
    public bool Unknown => Health == PortHealth.Unknown;
    public bool ReportOnly => Health == PortHealth.ReportOnly;
    public string AccessibleName => $"{ServiceName} {Label} · {ExpectedText} · {Verdict} · {HealthText} {Owner}".Trim();

    public override string ToString() => $"{Label} · {Verdict} {Owner}".TrimEnd();

    private static PortHealth Evaluate(ProfilePort target, PortDiagnosis? diagnosis)
    {
        if (target.Expectation == PortExpectation.ReportOnly)
            return PortHealth.ReportOnly;
        if (diagnosis is null || diagnosis.Verdict == PortVerdict.Indeterminate)
            return PortHealth.Unknown;
        if (target.Expectation == PortExpectation.Free)
            return diagnosis.Verdict == PortVerdict.Free ? PortHealth.Passed : PortHealth.Failed;

        // A failed bind alone (10048) cannot establish that a server is listening.
        if (diagnosis.SocketOwners.Any(s => s.LocalPort == target.Port && s.Protocol == target.Protocol
            && PortDiagnosticEngine.IsListener(s, target.Protocol)))
            return PortHealth.Passed;

        return diagnosis.Verdict is PortVerdict.OccupiedByProcess or PortVerdict.OccupiedByHttpSys
            ? PortHealth.Unknown : PortHealth.Failed;
    }

    private static string OwnerText(PortDiagnosis? diagnosis)
    {
        if (diagnosis is null)
            return string.Empty;
        var listener = diagnosis.SocketOwners.FirstOrDefault(s => PortDiagnosticEngine.IsListener(s, diagnosis.Protocol));
        var proc = listener is null ? diagnosis.Processes.FirstOrDefault()
            : diagnosis.Processes.FirstOrDefault(p => p.ProcessId == listener.ProcessId);
        return proc is null ? string.Empty : ProcessLabel.From(proc).Heading(proc.ProcessId);
    }
}
