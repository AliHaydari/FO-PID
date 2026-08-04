using FoPid.Core.Model;

namespace FoPid.App.Services;

public sealed record RemediationDialogRequest(
    RemediationOption Option,
    string Title,
    string Body,
    string ConfirmLabel,
    string CloseLabel,
    bool ShowProtectedWarning,
    string? ProtectedWarningText,
    string CommandsHeader,
    string CopyLabel,
    string? HighRiskText);
