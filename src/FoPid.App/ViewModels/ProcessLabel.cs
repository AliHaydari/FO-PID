using System.Runtime.InteropServices;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

internal sealed record ProcessLabel(string Host, string? Target, string? Verb)
{
    public string Name => Target is not null ? $"{Path.GetFileName(Target)} · {Host}" :
        Verb is null ? Host : $"{Host} {Verb}";
    public string Heading(int pid) => $"{Name} (PID {pid})";

    public static (string Text, (int Pid, DateTime? Started)[] Identities) DescribeOwners(PortDiagnosis diagnosis)
    {
        var owners = PortDiagnosticEngine.GetOwnerPids(diagnosis).Select(pid =>
        {
            var process = diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid);
            var name = process is null
                ? Path.GetFileName(diagnosis.HttpSysRegistrations.FirstOrDefault(r => r.ProcessId == pid)?.ImageName)
                : From(process).Name;
            return (Pid: pid, Started: process?.StartTime, Name: name);
        }).ToArray();

        var text = string.Join(" · ", owners.Select(o => string.IsNullOrWhiteSpace(o.Name)
            ? $"PID {o.Pid}" : $"{o.Name} (PID {o.Pid})"));
        return (text, owners.Select(o => (o.Pid, o.Started)).ToArray());
    }

    public static ProcessLabel From(ProcessInfo process)
    {
        var host = process.Name;
        var name = (host.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? host[..^4] : host).ToLowerInvariant();
        if (name is not ("dotnet" or "node") || string.IsNullOrWhiteSpace(process.CommandLine))
            return new(host, null, null);

        var args = Arguments(process.CommandLine.TrimStart());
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
