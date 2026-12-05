using System.Reflection;
using System.Text;
using System.Text.Json;
using FoPid.Core;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Reporting;
using FoPid.Core.Versioning;
using Microsoft.Extensions.DependencyInjection;

const int Ok = 0, Blocked = 1, Usage = 2, Error = 3;

Console.OutputEncoding = new UTF8Encoding(false);

const string Help = """
    fopid-cli - Windows port diagnostics

    Usage:
      fopid-cli check <port> [--udp] [--json|--md]
      fopid-cli free [<near-port>] [--count N] [--udp] [--allow-dynamic] [--json]
      fopid-cli scan <from>-<to> [--udp] [--all] [--json]
      fopid-cli --help | --version

    Exit codes: 0 success/free, 1 port blocked/occupied, 2 usage error, 3 unexpected error.
    Some details (owning process, services, http.sys, firewall) need an elevated prompt.
    """;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help") { Console.WriteLine(Help); return Ok; }
if (args[0] is "--version") { Console.WriteLine(AppVersionFormatter.FromAssembly(Assembly.GetExecutingAssembly())); return Ok; }

try
{
    var rest = args[1..];
    var flags = rest.Where(a => a.StartsWith("--")).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var pos = new List<string>();
    int? count = null;
    for (var i = 0; i < rest.Length; i++)
    {
        if (rest[i].Equals("--count", StringComparison.OrdinalIgnoreCase))
        {
            if (i + 1 >= rest.Length || !int.TryParse(rest[++i], out var n) || n < 1) return Fail("--count needs a positive number");
            count = n;
        }
        else if (!rest[i].StartsWith("--")) pos.Add(rest[i]);
    }
    var proto = flags.Contains("--udp") ? PortProtocol.Udp : PortProtocol.Tcp;

    var known = new HashSet<string> { "--udp", "--json", "--md", "--count", "--allow-dynamic", "--all" };
    var unknown = flags.FirstOrDefault(f => !known.Contains(f));
    if (unknown is not null) return Fail($"unknown option {unknown}");

    using var sp = new ServiceCollection().AddFoPidCore().BuildServiceProvider();

    switch (args[0].ToLowerInvariant())
    {
        case "check":
        {
            if (pos.Count != 1 || !TryPort(pos[0], out var port)) return Fail("check needs a port (1-65535)");
            var d = await sp.GetRequiredService<IPortDiagnosticEngine>().DiagnoseAsync(port, proto, CancellationToken.None);
            Console.WriteLine(flags.Contains("--json") ? JsonReportWriter.Write(d)
                : flags.Contains("--md") ? MarkdownReportWriter.Write(d)
                : PlainTextReportWriter.Write(d));
            return d.Verdict == PortVerdict.Free ? Ok : Blocked;
        }
        case "free":
        {
            var near = 8080;
            if (pos.Count > 1 || (pos.Count == 1 && !TryPort(pos[0], out near))) return Fail("free takes one optional port (1-65535)");
            var ports = await sp.GetRequiredService<IFreePortFinder>()
                .FindNearestAsync(near, proto, count ?? 5, !flags.Contains("--allow-dynamic"));
            if (flags.Contains("--json")) Console.WriteLine(JsonSerializer.Serialize(ports));
            else foreach (var p in ports) Console.WriteLine(p);
            return ports.Count > 0 ? Ok : Blocked;
        }
        case "scan":
        {
            var m = pos.Count == 1 ? System.Text.RegularExpressions.Regex.Match(pos[0], @"^(\d+)-(\d+)$") : null;
            if (m is not { Success: true } || !TryPort(m.Groups[1].Value, out var from) || !TryPort(m.Groups[2].Value, out var to) || from > to)
                return Fail("scan needs a range like 8000-8100");
            var sockets = sp.GetRequiredService<ISocketTableProvider>().GetAll()
                .Where(s => s.Protocol == proto && s.LocalPort >= from && s.LocalPort <= to)
                .GroupBy(s => s.LocalPort).ToDictionary(g => g.Key, g => g.OrderBy(s => s.State == TcpConnState.Listen ? 0 : 1).First());
            var exclusions = (await sp.GetRequiredService<IExcludedPortRangeProvider>().GetAllAsync(CancellationToken.None))
                .Where(e => e.Protocol == proto).ToList();
            var procs = sp.GetRequiredService<IProcessInspector>();
            var rows = new List<(int Port, string Status, string? Process, int? Pid)>();
            for (var p = from; p <= to; p++)
            {
                if (sockets.TryGetValue(p, out var s)) rows.Add((p, "occupied", procs.Get(s.ProcessId).Name, s.ProcessId));
                else if (exclusions.Any(e => e.Contains(p))) rows.Add((p, "excluded", null, null));
                else if (flags.Contains("--all")) rows.Add((p, "unlisted", null, null));
            }
            if (flags.Contains("--json"))
                Console.WriteLine(JsonSerializer.Serialize(rows.Select(r => new { port = r.Port, status = r.Status, process = r.Process, pid = r.Pid }), new JsonSerializerOptions { WriteIndented = true }));
            else foreach (var r in rows)
                Console.WriteLine(r.Pid is null ? $"{r.Port} {r.Status}" : $"{r.Port} {r.Status} {r.Process}/{r.Pid}");
            return rows.Any(r => r.Status is "occupied" or "excluded") ? Blocked : Ok;
        }
        default:
            return Fail($"unknown command '{args[0]}'");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return Error;
}

static bool TryPort(string s, out int port) => int.TryParse(s, out port) && port is >= 1 and <= 65535;

static int Fail(string message)
{
    Console.Error.WriteLine($"error: {message}\nRun 'fopid-cli --help' for usage.");
    return Usage;
}
