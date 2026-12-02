namespace FoPid.Core.Model;

public sealed record HttpSysRegistration(
    int ProcessId,
    string ImageName,             // "<?>" when http.sys does not resolve it
    IReadOnlyList<string> ServiceNames,
    IReadOnlyList<string> RegisteredUrls,
    string? RequestQueueName = null);   // IIS: the App Pool name; null when unnamed
