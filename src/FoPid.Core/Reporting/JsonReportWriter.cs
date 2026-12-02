using System.Text.Json;
using System.Text.Json.Serialization;
using FoPid.Core.Model;

namespace FoPid.Core.Reporting;

public static class JsonReportWriter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Write(PortDiagnosis diagnosis) =>
        JsonSerializer.Serialize(new { schemaVersion = 1, diagnosis }, Options);
}
