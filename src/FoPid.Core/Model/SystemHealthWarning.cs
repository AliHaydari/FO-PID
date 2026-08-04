namespace FoPid.Core.Model;

public sealed record SystemHealthWarning(
    string Id, string TitleKey, string DetailKey,
    string? DetailArgument, RemediationOption? Fix);
