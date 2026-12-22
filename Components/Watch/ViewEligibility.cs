namespace dpOnDotnet.Components.Watch;

public static class ViewEligibility
{
    public static bool CountsAsView(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) && !IsPrefetch(request);

    private static bool IsPrefetch(HttpRequest request) =>
        request.Headers["Sec-Purpose"].ToString().Contains("prefetch", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.Headers["Purpose"].ToString(), "prefetch", StringComparison.OrdinalIgnoreCase);
}
