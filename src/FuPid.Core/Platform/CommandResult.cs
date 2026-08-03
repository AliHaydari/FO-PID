namespace FuPid.Core.Platform;

public sealed record CommandResult(int ExitCode, string StandardOutput, string StandardError, bool TimedOut);
