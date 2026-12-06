using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using FoPid.Core;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;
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
      fopid-cli kill <port> [--udp] [--tree] [--yes]
      fopid-cli wait <port> [--udp] [--until free|listening] [--timeout <seconds>]
      fopid-cli --help | --version

    kill ends the process holding the port (--tree: with its children); it asks per process
    unless --yes is given (required when input is redirected).
    wait polls every 500 ms (default: --until free, --timeout 60; 0 = no limit).
    Ctrl+C stops kill/wait cleanly with exit code 3.

    Exit codes: 0 success/free, 1 port blocked/occupied (wait: timed out), 2 usage error, 3 unexpected error.
    Some details (owning process, services, http.sys, firewall) need an elevated prompt.
    """;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help") { Console.WriteLine(Help); return Ok; }
if (args[0] is "--version") { Console.WriteLine(AppVersionFormatter.FromAssembly(Assembly.GetExecutingAssembly())); return Ok; }

using var cts = new CancellationTokenSource();
// Only kill and wait honor the token; the other commands keep the default Ctrl+C behavior.
if (args[0].ToLowerInvariant() is "kill" or "wait")
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

try
{
    var rest = args[1..];
    var flags = rest.Where(a => a.StartsWith("--")).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var pos = new List<string>();
    int? count = null, timeout = null;
    string? until = null;
    for (var i = 0; i < rest.Length; i++)
    {
        if (rest[i].Equals("--count", StringComparison.OrdinalIgnoreCase))
        {
            if (i + 1 >= rest.Length || !int.TryParse(rest[++i], out var n) || n < 1) return Fail("--count needs a positive number");
            count = n;
        }
        else if (rest[i].Equals("--timeout", StringComparison.OrdinalIgnoreCase))
        {
            if (i + 1 >= rest.Length || !int.TryParse(rest[++i], out var t) || t < 0) return Fail("--timeout needs a number of seconds (0 = no limit)");
            timeout = t;
        }
        else if (rest[i].Equals("--until", StringComparison.OrdinalIgnoreCase))
        {
            if (i + 1 >= rest.Length || (until = rest[++i].ToLowerInvariant()) is not ("free" or "listening")) return Fail("--until needs 'free' or 'listening'");
        }
        else if (!rest[i].StartsWith("--")) pos.Add(rest[i]);
    }
    var proto = flags.Contains("--udp") ? PortProtocol.Udp : PortProtocol.Tcp;

    var known = new HashSet<string> { "--udp", "--json", "--md", "--count", "--allow-dynamic", "--all", "--tree", "--yes", "--timeout", "--until" };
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
        case "kill":
        {
            if (pos.Count != 1 || !TryPort(pos[0], out var port)) return Fail("kill needs a port (1-65535)");
            var d = await sp.GetRequiredService<IPortDiagnosticEngine>().DiagnoseAsync(port, proto, cts.Token);
            if (d.Verdict == PortVerdict.Free) { Console.WriteLine($"Nothing holds {proto.ToString().ToUpperInvariant()} port {port}."); return Ok; }
            var id = flags.Contains("--tree") ? "KILL_PROCESS_TREE" : "KILL_PROCESS";
            var targets = d.Remediations.Where(r => r.Id == id).ToList();
            if (d.Verdict != PortVerdict.OccupiedByProcess || targets.Count == 0)
            {
                Console.WriteLine($"Port {port} is {d.Verdict}; no killable process holds it (killing cannot fix http.sys, portproxy, reservations or exclusions).");
                Console.WriteLine($"Run 'fopid-cli check {port}' for details.");
                return Blocked;
            }
            var yes = flags.Contains("--yes");
            if (!yes && Console.IsInputRedirected) return Fail("kill needs confirmation; pass --yes when input is redirected");
            int failed = 0, declined = 0;
            var killTable = sp.GetRequiredService<ISocketTableProvider>();
            var killInspector = sp.GetRequiredService<IProcessInspector>();
            foreach (var o in targets)
            {
                var pidMatch = System.Text.RegularExpressions.Regex.Match(o.Argument ?? "", @"PID\s+(\d+)");
                var pid = pidMatch.Success ? int.Parse(pidMatch.Groups[1].Value) : -1;
                var proc = d.Processes.FirstOrDefault(p => p.ProcessId == pid);
                var name = proc?.Name ?? "";
                if (cts.IsCancellationRequested) { Console.Error.WriteLine("cancelled"); return Error; }
                if (ProtectedProcesses.IsWarned(name)) Console.WriteLine($"warning: {name} is an important system or shell process; ending it may destabilize Windows.");
                if (!yes)
                {
                    Console.Write($"End {o.Argument}? [y/N] ");
                    var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
                    if (cts.IsCancellationRequested) { Console.Error.WriteLine("cancelled"); return Error; }
                    if (answer is not ("y" or "yes")) { declined++; continue; }
                }
                // Re-verify right before acting: the PID may have exited or been reused since the diagnosis.
                var stillHolds = proc is not null
                    && killTable.GetAll().Any(s => s.ProcessId == pid && s.LocalPort == port && s.Protocol == proto && PortDiagnosticEngine.IsListener(s, proto))
                    && string.Equals(killInspector.Get(pid).Name, proc.Name, StringComparison.OrdinalIgnoreCase);
                if (!stillHolds) { Console.WriteLine($"PID {pid} no longer holds port {port}; skipped."); declined++; continue; }
                if (cts.IsCancellationRequested) { Console.Error.WriteLine("cancelled"); return Error; }
                var r = await sp.GetRequiredService<IRemediationExecutor>().ExecuteAsync(o, d, cts.Token);
                Console.WriteLine(r.Message);
                if (!r.Succeeded) failed++;
            }
            return failed > 0 ? Error : declined > 0 ? Blocked : Ok;
        }
        case "wait":
        {
            if (pos.Count != 1 || !TryPort(pos[0], out var port)) return Fail("wait needs a port (1-65535)");
            var listening = until == "listening";
            var table = sp.GetRequiredService<ISocketTableProvider>();
            var probe = sp.GetRequiredService<ISocketProbe>();
            bool Met()
            {
                var socks = table.GetAll().Where(s => s.Protocol == proto && s.LocalPort == port).ToList();
                return listening ? socks.Any(s => PortDiagnosticEngine.IsListener(s, proto))
                    : socks.All(s => proto == PortProtocol.Tcp && s.State == TcpConnState.TimeWait) && probe.ProbeAll(port, proto).All(r => r.Succeeded); // TIME_WAIT rows do not hold the port (same rule as check)
            }
            var limit = timeout ?? 60;
            var sw = Stopwatch.StartNew();
            while (!Met())
            {
                if (limit > 0 && sw.Elapsed.TotalSeconds >= limit)
                {
                    Console.WriteLine($"Timed out after {limit}s: port {port} is still {(listening ? "not listening" : "in use")}.");
                    return Blocked;
                }
                try { await Task.Delay(500, cts.Token); }
                catch (OperationCanceledException) { Console.Error.WriteLine("cancelled"); return Error; }
            }
            Console.WriteLine($"Port {port} is {(listening ? "listening" : "free")}.");
            return Ok;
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
