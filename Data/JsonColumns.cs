using System.Text.Json;
using System.Text.Json.Serialization;

namespace dpOnDotnet.Data;

public static class JsonColumns
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static string? SerializeNullable<T>(T? value) where T : class =>
        value is null ? null : Serialize(value);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new InvalidDataException($"Stored JSON for {typeof(T).Name} is null.");

    public static T? DeserializeNullable<T>(string? json) where T : class =>
        json is null ? null : Deserialize<T>(json);
}
