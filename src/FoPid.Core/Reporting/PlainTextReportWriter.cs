using System.Text;
using FoPid.Core.Model;

namespace FoPid.Core.Reporting;

public static class PlainTextReportWriter
{
    public static string Write(PortDiagnosis diagnosis)
    {
        var sb = new StringBuilder();
        sb.AppendLine("FO-PID Port Diagnosis Report");
        sb.AppendLine(new string('=', 40));
        sb.AppendLine($"Port: {diagnosis.Port} ({diagnosis.Protocol})");
        sb.AppendLine($"Verdict: {diagnosis.Verdict}");
        sb.AppendLine($"Checked: {diagnosis.CheckedAt:O}");
        sb.AppendLine($"Duration: {diagnosis.Duration.TotalMilliseconds:F0} ms");
        sb.AppendLine($"Elevation: {(diagnosis.WasElevated ? "Administrator" : "Standard user")}");
        sb.AppendLine();

        WriteSection(sb, "Processes holding the port", diagnosis.Processes, WriteProcess);
        WriteSection(sb, "Socket bindings", diagnosis.SocketOwners, WriteSocket);
        WriteSection(sb, "Bind probe results", diagnosis.Probes, WriteProbe);
        WriteSection(sb, "Port exclusion ranges", diagnosis.MatchingExclusions, WriteExclusion);
        WriteSection(sb, "HTTP.SYS registrations", diagnosis.HttpSysRegistrations, WriteHttpSys);
        WriteSection(sb, "Owner hints", diagnosis.OwnerHints,
            (b, h) => b.AppendLine($"  {h.Kind}: {h.Name}{(string.IsNullOrEmpty(h.Detail) ? "" : $" ({h.Detail})")}"));
        if (diagnosis.Firewall is { } fw)
        {
            sb.AppendLine($"--- Firewall: {fw.Status} (profiles: {fw.ActiveProfiles}) ---");
            foreach (var rule in fw.Rules)
                sb.AppendLine($"  {(rule.Allow ? "Allow" : "Block")} {rule.Name}{(rule.ProgramPath is null ? "" : $" program={rule.ProgramPath}")}");
            sb.AppendLine();
        }
        WriteSection(sb, "URL ACLs", diagnosis.MatchingUrlAcls, WriteUrlAcl);
        WriteSection(sb, "Port proxy rules", diagnosis.MatchingPortProxies, WritePortProxy);

        if (diagnosis.IsInRegistryReservedPorts)
            sb.AppendLine("Registry reserved ports: port is listed in ReservedPorts");

        if (diagnosis.TcpDynamicRangeV4 is not null)
        {
            var range = diagnosis.TcpDynamicRangeV4;
            sb.AppendLine(
                $"TCP dynamic range (IPv4): {range.StartPort}-{range.EndPort} (default={range.IsWindowsDefault})");
        }

        if (diagnosis.IsInsideDynamicRange)
            sb.AppendLine("Port is inside the TCP dynamic port range.");

        WriteSection(sb, "Remediation options", diagnosis.Remediations, WriteRemediation);
        WriteSection(sb, "Warnings", diagnosis.Warnings, WriteWarning);
        WriteSection(sb, "Collection errors", diagnosis.CollectionErrors, (builder, error) => builder.AppendLine($"  - {error}"));

        return sb.ToString().TrimEnd();
    }

    private static void WriteSection<T>(
        StringBuilder sb,
        string title,
        IReadOnlyList<T> items,
        Action<StringBuilder, T> writeItem)
    {
        if (items.Count == 0)
            return;

        sb.AppendLine($"--- {title} ---");
        foreach (var item in items)
            writeItem(sb, item);
        sb.AppendLine();
    }

    private static void WriteProcess(StringBuilder sb, ProcessInfo proc)
    {
        sb.AppendLine(
            $"  {proc.Name} (PID {proc.ProcessId}) path={proc.ExecutablePath ?? "<unknown>"} user={proc.UserName ?? "<unknown>"}");
        if (!string.IsNullOrEmpty(proc.CommandLine))
            sb.AppendLine($"    cmd: {proc.CommandLine}");
        if (proc.Services.Count > 0)
            sb.AppendLine($"    services: {string.Join(", ", proc.Services.Select(s => s.ServiceName))}");
    }

    private static void WriteSocket(StringBuilder sb, SocketOwner socket) =>
        sb.AppendLine(
            $"  {socket.Protocol} {socket.LocalAddress}:{socket.LocalPort} -> {socket.RemoteAddress ?? "*"}:{socket.RemotePort} state={socket.State} pid={socket.ProcessId}");

    private static void WriteProbe(StringBuilder sb, BindProbeResult probe) =>
        sb.AppendLine(
            $"  {probe.Endpoint}: {(probe.Succeeded ? "Succeeded" : probe.SocketErrorName)} ({probe.NativeErrorCode})");

    private static void WriteExclusion(StringBuilder sb, ExcludedPortRange range) =>
        sb.AppendLine(
            $"  {range.Protocol} {range.StartPort}-{range.EndPort} administered={range.IsAdministered}");

    private static void WriteHttpSys(StringBuilder sb, HttpSysRegistration reg) =>
        sb.AppendLine(
            $"  PID {reg.ProcessId} ({reg.ImageName}) services=[{string.Join(", ", reg.ServiceNames)}] urls=[{string.Join(", ", reg.RegisteredUrls)}]");

    private static void WriteUrlAcl(StringBuilder sb, UrlAclEntry entry) =>
        sb.AppendLine($"  {entry.Url} users=[{string.Join(", ", entry.Users)}]");

    private static void WritePortProxy(StringBuilder sb, PortProxyEntry entry) =>
        sb.AppendLine(
            $"  {entry.Kind} listen={entry.ListenAddress}:{entry.ListenPort} connect={entry.ConnectAddress}:{entry.ConnectPort}");

    private static void WriteRemediation(StringBuilder sb, RemediationOption option) =>
        sb.AppendLine($"  [{option.Id}] {option.Argument ?? "(no target)"} risk={option.Risk}");

    private static void WriteWarning(StringBuilder sb, SystemHealthWarning warning) =>
        sb.AppendLine($"  [{warning.Id}] {warning.DetailArgument ?? warning.DetailKey}");
}
