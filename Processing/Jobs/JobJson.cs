using System.Text.Json;
using System.Text.Json.Serialization;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public static class JobJson
{
    public static readonly JsonSerializerOptions Options = Create();

    public static string Name(JobState state) => JsonNamingPolicy.CamelCase.ConvertName(state.ToString());

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
