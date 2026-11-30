using System.Text.Json;

namespace ClaimsModule.Application.Audit;

/// <summary>Serialises audit OldValue and NewValue (JSON columns, spec 9.8) with one set of options.</summary>
internal static class AuditJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
}
