using System.Text.Json.Serialization;

namespace FoPid.App.Services;

[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(List<FavoritePort>))]
[JsonSerializable(typeof(List<ProjectProfile>))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal partial class FoPidJsonContext : JsonSerializerContext;
