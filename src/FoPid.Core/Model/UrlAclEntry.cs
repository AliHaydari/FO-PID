namespace FoPid.Core.Model;

public sealed record UrlAclEntry(string Url, int? Port, IReadOnlyList<string> Users);
