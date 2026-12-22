using System.Text.Json.Nodes;

namespace dpOnDotnet.Import;

public static class PocketBaseSource
{
    private const string ItemsProperty = "items";

    public static async Task<IReadOnlyList<JsonNode?>> ReadRecordsAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var root = await JsonNode.ParseAsync(stream, cancellationToken: ct);
        return root switch
        {
            JsonArray array => array.ToList(),
            JsonObject { } wrapper when wrapper[ItemsProperty] is JsonArray items => items.ToList(),
            _ => throw new InvalidDataException($"{Path.GetFileName(path)} must hold a JSON array or an object with an items array."),
        };
    }
}
