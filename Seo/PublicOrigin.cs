namespace dpOnDotnet.Seo;

public sealed record PublicOrigin(string Value)
{
    public const string DefaultValue = "http://localhost:8080";

    public string Value { get; } = Normalize(Value);

    public string Absolute(string path)
    {
        if (!path.StartsWith('/'))
        {
            throw new ArgumentException("Path must start with '/'.", nameof(path));
        }

        return Value + path;
    }

    private static string Normalize(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !IsPlainHttpOrigin(uri))
        {
            throw new ArgumentException("PublicOrigin must be an absolute http or https origin without user info, path, query or fragment.", nameof(value));
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }

    private static bool IsPlainHttpOrigin(Uri uri) =>
        uri.Scheme is "http" or "https"
        && uri.Host.Length > 0
        && uri.UserInfo.Length == 0
        && uri.AbsolutePath == "/"
        && uri.Query.Length == 0
        && uri.Fragment.Length == 0;
}
