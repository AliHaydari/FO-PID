using System.Text;
using FoPid.Core.Model;

namespace FoPid.Core.Reporting;

public static class MarkdownReportWriter
{
    public static string Write(PortDiagnosis diagnosis)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# FO-PID Port Diagnosis Report");
        sb.AppendLine();
        sb.AppendLine($"## Verdict: {diagnosis.Verdict}");
        sb.AppendLine();
        sb.AppendLine($"- **Port:** {diagnosis.Port} ({diagnosis.Protocol})");
        sb.AppendLine($"- **Checked:** {diagnosis.CheckedAt:O}");
        sb.AppendLine($"- **Duration:** {diagnosis.Duration.TotalMilliseconds:F0} ms");
        sb.AppendLine($"- **Elevation:** {(diagnosis.WasElevated ? "Administrator" : "Standard user")}");
        if (diagnosis.IsInRegistryReservedPorts)
            sb.AppendLine("- **Registry reserved ports:** port is listed in ReservedPorts");
        if (diagnosis.IsInsideDynamicRange)
            sb.AppendLine("- **Dynamic range:** port is inside the TCP dynamic port range");
        sb.AppendLine();

        WriteTable(sb, "Processes", ["PID", "Name", "Path", "User"], diagnosis.Processes,
            p => [p.ProcessId.ToString(), p.Name, p.ExecutablePath ?? "", p.UserName ?? ""]);
        WriteTable(sb, "Sockets", ["Protocol", "Local", "Remote", "State", "PID"], diagnosis.SocketOwners,
            s => [s.Protocol.ToString(), $"{s.LocalAddress}:{s.LocalPort}", $"{s.RemoteAddress ?? "*"}:{s.RemotePort}", s.State.ToString(), s.ProcessId.ToString()]);
        WriteTable(sb, "Bind probes", ["Endpoint", "Result", "Code"], diagnosis.Probes,
            p => [p.Endpoint, p.Succeeded ? "Succeeded" : p.SocketErrorName, p.NativeErrorCode.ToString()]);
        WriteTable(sb, "Port exclusion ranges", ["Protocol", "Start", "End", "Administered"], diagnosis.MatchingExclusions,
            r => [r.Protocol.ToString(), r.StartPort.ToString(), r.EndPort.ToString(), r.IsAdministered.ToString()]);
        WriteTable(sb, "Owner hints", ["Kind", "Name", "Detail"], diagnosis.OwnerHints,
            h => [h.Kind.ToString(), h.Name, h.Detail ?? ""]);
        WriteTable(sb, "HTTP.SYS registrations", ["PID", "Image", "Request queue", "URLs"], diagnosis.HttpSysRegistrations,
            r => [r.ProcessId.ToString(), r.ImageName, r.RequestQueueName ?? "", string.Join(", ", r.RegisteredUrls)]);
        if (diagnosis.Firewall is { } fw)
        {
            sb.AppendLine($"**Firewall:** {fw.Status} (profiles: {fw.ActiveProfiles})");
            sb.AppendLine();
            WriteTable(sb, "Firewall rules", ["Action", "Name", "Program"], fw.Rules,
                r => [r.Allow ? "Allow" : "Block", r.Name, r.ProgramPath ?? ""]);
        }
        WriteTable(sb, "Port proxy rules", ["Kind", "Listen", "Connect"], diagnosis.MatchingPortProxies,
            e => [e.Kind, $"{e.ListenAddress}:{e.ListenPort}", $"{e.ConnectAddress}:{e.ConnectPort}"]);

        if (diagnosis.Remediations.Count > 0)
        {
            sb.AppendLine("## Remediation");
            sb.AppendLine();
            foreach (var option in diagnosis.Remediations)
            {
                sb.AppendLine($"- **{option.Id}** {option.Argument ?? "(no target)"} (risk: {option.Risk})");
                if (option.EquivalentCommands.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("  ```");
                    foreach (var command in option.EquivalentCommands)
                        sb.AppendLine($"  {command}");
                    sb.AppendLine("  ```");
                    sb.AppendLine();
                }
            }
        }

        if (diagnosis.CollectionErrors.Count > 0)
        {
            sb.AppendLine("## Collection errors");
            sb.AppendLine();
            foreach (var error in diagnosis.CollectionErrors)
                sb.AppendLine($"- {error}");
        }

        return sb.ToString().TrimEnd();
    }

    private static void WriteTable<T>(
        StringBuilder sb, string title, string[] headers, IReadOnlyList<T> items, Func<T, string[]> row)
    {
        if (items.Count == 0)
            return;

        sb.AppendLine($"## {title}");
        sb.AppendLine();
        sb.AppendLine($"| {string.Join(" | ", headers)} |");
        sb.AppendLine($"|{string.Join("|", headers.Select(_ => "---"))}|");
        foreach (var item in items)
            sb.AppendLine($"| {string.Join(" | ", row(item).Select(c => c.Replace("|", "\\|")))} |");
        sb.AppendLine();
    }
}
