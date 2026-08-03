using System.Text.Json.Serialization;

namespace FuPid.App.Services;

[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(List<FavoritePort>))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal partial class FuPidJsonContext : JsonSerializerContext;
