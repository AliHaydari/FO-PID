namespace FuPid.Core.Model;

public enum RemediationRisk { Low, Medium, High }

public sealed record RemediationOption(
    string Id,                    // stable id from the §9 catalogue
    string TitleKey,              // localization key
    string DescriptionKey,
    string? Argument,             // human-readable target, e.g. "PID 12345 (dotnet)"
    bool RequiresElevation,
    bool RequiresReboot,
    RemediationRisk Risk,
    string ConfirmationKey,
    IReadOnlyList<string> EquivalentCommands);   // shown + copyable for manual execution
