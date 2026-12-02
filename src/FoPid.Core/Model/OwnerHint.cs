namespace FoPid.Core.Model;

public enum OwnerKind { Docker, Wsl, Iis }

public sealed record OwnerHint(OwnerKind Kind, string Name, string? Detail);
