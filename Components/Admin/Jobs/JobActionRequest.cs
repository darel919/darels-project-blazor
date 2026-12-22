namespace dpOnDotnet.Components.Admin.Jobs;

public sealed class JobActionRequest
{
    public string? Cancel { get; set; }

    public string? Retry { get; set; }
}
