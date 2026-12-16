using System.Runtime.InteropServices;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

internal sealed record ProcessLabel(string Host, string? Target, string? Verb)
{
    public string Name => Target is not null ? $"{Path.GetFileName(Target)} · {Host}" :
        Verb is null ? Host : $"{Host} {Verb}";
    public string Heading(int pid) => $"{Name} (PID {pid})";

    public static (int Pid, DateTime? Started, ProcessLabel? Label)[] GetOwners(PortDiagnosis diagnosis)
    {
        return PortDiagnosticEngine.GetOwnerPids(diagnosis).Select(pid =>
        {
            var process = diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid);
            var name = process?.Name;
            if (!Known(name))
                name = Path.GetFileName(process?.ExecutablePath);
            if (!Known(name) && diagnosis.Verdict == PortVerdict.OccupiedByHttpSys)
                name = diagnosis.HttpSysRegistrations.Where(r => r.ProcessId == pid)
                    .Select(r => Path.GetFileName(r.ImageName)).FirstOrDefault(Known);

            var label = Known(name) ? From(name!, process?.CommandLine) : null;
            return (pid, process?.StartTime, label);
        }).ToArray();

        static bool Known(string? value) => !string.IsNullOrWhiteSpace(value) && !value.StartsWith('<');
    }

    public static string FormatOwners(IEnumerable<(int Pid, DateTime? Started, ProcessLabel? Label)> owners) =>
        string.Join(" · ", owners.Select(o => o.Label?.Heading(o.Pid) ?? $"PID {o.Pid}"));

    public static bool SameOwners((int Pid, DateTime? Started)[] first, (int Pid, DateTime? Started)[] second)
    {
        if (first.Length != second.Length)
            return false;

        // A process may exit between the socket snapshot and the process query.
        foreach (var (a, b) in first.Zip(second))
            if (a.Pid != b.Pid || (a.Started.HasValue && b.Started.HasValue && a.Started != b.Started))
                return false;

        return true;
    }

    private static string WithoutExe(string value) =>
        value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;

    public bool? Matches(string expected)
    {
        var host = WithoutExe(Host);
        if (host.Equals(WithoutExe(expected), StringComparison.OrdinalIgnoreCase))
            return true;
        if (Target is not null)
            return Path.GetFileName(Target).Equals(expected, StringComparison.OrdinalIgnoreCase);

        // A host alone cannot identify its entry point when the command line is unavailable.
        return host.ToLowerInvariant() is "dotnet" or "node" ? null : false;
    }

    public static ProcessLabel From(ProcessInfo process) => From(process.Name, process.CommandLine);

    private static ProcessLabel From(string host, string? commandLine)
    {
        var name = WithoutExe(host).ToLowerInvariant();
        if (name is not ("dotnet" or "node") || string.IsNullOrWhiteSpace(commandLine))
            return new(host, null, null);

        var args = Arguments(commandLine.TrimStart());
        string? target = null;
        string? verb = null;
        if (args.Length != 0)
        {
            if (name == "node")
                target = FileArg(args[0], ".js", ".cjs", ".mjs", ".ts");
            else if (args[0] == "dnx")
            {
                verb = "dnx";
                var package = args.Skip(1).SkipWhile(a => a is "--yes" or "-y").FirstOrDefault();
                if (package is { Length: > 0 } && char.IsAsciiLetterOrDigit(package[0])
                    && package.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '@'))
                    target = package;
            }
            else if (args[0] is "run" or "watch" or "build" or "test" or "publish" or "restore" or "msbuild")
            {
                verb = args[0];
                for (int i = 1; i < args.Length && args[i] != "--"; i++)
                {
                    if (args[i] is "--project" or "-p")
                    {
                        target = args.ElementAtOrDefault(i + 1);
                        break;
                    }
                    if (args[i].StartsWith("--project=", StringComparison.Ordinal))
                    {
                        target = args[i][10..];
                        break;
                    }
                    if (i == 1 && verb is not ("run" or "watch"))
                        target = FileArg(args[i], ".csproj", ".fsproj", ".vbproj", ".sln", ".slnx");
                }
            }
            else
            {
                // Only the entry point counts. Subsequent DLLs may be arguments to the app.
                int i = args[0] == "exec" ? 1 : 0;
                while (i < args.Length && args[i] is "--depsfile" or "--runtimeconfig" or "--additionalprobingpath"
                    or "--additional-deps" or "--fx-version" or "--roll-forward" or "--roll-forward-on-no-candidate-fx")
                    i += 2;
                if (i < args.Length)
                    target = FileArg(args[i], ".dll", ".exe");
            }
        }

        target = target?.TrimEnd('\\', '/');
        if (string.IsNullOrWhiteSpace(target) || target.StartsWith('-') || target.Contains('=')
            || target.Contains("://") || target.Contains('*') || Path.GetFileName(target) is "." or ".." or "")
            target = null;
        return new(host, target, verb);
    }

    private static string? FileArg(string arg, params string[] extensions) =>
        extensions.Contains(Path.GetExtension(arg), StringComparer.OrdinalIgnoreCase) ? arg : null;

    public static string? PythonScript(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return null;

        // Only skip flags without values. In particular, -c and -m do not launch a script path.
        var script = Arguments(commandLine.TrimStart())
            .SkipWhile(a => a is "-u" or "-O" or "-OO" or "-B" or "-E" or "-I" or "-s" or "-S" or "-q" or "-v" or "-3")
            .FirstOrDefault();
        return script is not null && !script.StartsWith('-') && !script.Contains('=') && !script.Contains("://")
            ? FileArg(script, ".py", ".pyw", ".pyz", ".pyc") : null;
    }

    // Use Windows quoting rules, including quoted paths and --project="a b".
    private static string[] Arguments(string commandLine)
    {
        var argv = CommandLineToArgvW(commandLine, out var count);
        if (argv == IntPtr.Zero)
            return [];
        try
        {
            var args = new string[count - 1];
            for (int i = 1; i < count; i++)
                args[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size))!;
            return args;
        }
        finally
        {
            Marshal.FreeHGlobal(argv);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CommandLineToArgvW(string commandLine, out int count);
}
