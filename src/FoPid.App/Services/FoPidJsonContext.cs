using System.Text.Json.Serialization;

namespace FoPid.App.Services;

[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(List<FavoritePort>))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal partial class FoPidJsonContext : JsonSerializerContext;
