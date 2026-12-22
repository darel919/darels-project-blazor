using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace dpOnDotnet.Tests;

internal sealed record StubUser(string Subject, string[] Roles, string Name = "Test User", string Email = "test@example.test");

internal sealed class StubOidcProvider : IAsyncDisposable
{
    public const string ClientId = "dp-oidc-test";
    private const string KeyId = "dp-test-key";

    private readonly WebApplication app;
    private readonly RSA rsa = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, (string Nonce, StubUser User)> codes = new();
    private readonly string directory;

    private StubOidcProvider(WebApplication app, string directory, StubUser user)
    {
        this.app = app;
        this.directory = directory;
        User = user;
    }

    public string Origin { get; private set; } = "";

    public StubUser User { get; }

    public static async Task<StubOidcProvider> StartAsync(StubUser user)
    {
        var directory = TempDirectory("dp-oidc-provider");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = directory });
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
        var provider = new StubOidcProvider(builder.Build(), directory, user);
        provider.Map();
        await provider.app.StartAsync();
        provider.Origin = provider.app.Urls.Single();
        return provider;
    }

    private void Map()
    {
        app.MapGet("/.well-known/openid-configuration", () => Results.Json(new Dictionary<string, object>
        {
            ["issuer"] = Origin,
            ["authorization_endpoint"] = $"{Origin}/authorize",
            ["token_endpoint"] = $"{Origin}/token",
            ["userinfo_endpoint"] = $"{Origin}/userinfo",
            ["jwks_uri"] = $"{Origin}/jwks",
            ["response_types_supported"] = new[] { "code" },
            ["subject_types_supported"] = new[] { "public" },
            ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
            ["scopes_supported"] = new[] { "openid", "profile", "email" },
        }));

        app.MapGet("/jwks", () =>
        {
            var parameters = rsa.ExportParameters(false);
            return Results.Json(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA",
                        use = "sig",
                        kid = KeyId,
                        alg = "RS256",
                        n = Base64Url(parameters.Modulus!),
                        e = Base64Url(parameters.Exponent!),
                    },
                },
            });
        });

        app.MapGet("/authorize", (HttpRequest request) =>
        {
            var code = Guid.NewGuid().ToString("N");
            codes[code] = (request.Query["nonce"].ToString(), User);
            var redirect = QueryHelpers.AddQueryString(request.Query["redirect_uri"].ToString(), new Dictionary<string, string?>
            {
                ["code"] = code,
                ["state"] = request.Query["state"].ToString(),
            });
            return Results.Redirect(redirect);
        });

        app.MapGet("/userinfo", () => Results.Json(new Dictionary<string, object>
        {
            ["sub"] = User.Subject,
            ["name"] = User.Name,
            ["email"] = User.Email,
            ["roles"] = User.Roles,
        }));

        app.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            if (!codes.TryRemove(form["code"].ToString(), out var pending))
            {
                return Results.BadRequest(new { error = "invalid_grant" });
            }

            var audience = form["client_id"].ToString();
            return Results.Json(new
            {
                access_token = Guid.NewGuid().ToString("N"),
                token_type = "Bearer",
                expires_in = 3600,
                id_token = IdToken(pending.Nonce, pending.User, audience.Length > 0 ? audience : ClientId),
            });
        });
    }

    private string IdToken(string nonce, StubUser user, string audience)
    {
        var now = DateTimeOffset.UtcNow;
        var header = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["alg"] = "RS256",
            ["kid"] = KeyId,
            ["typ"] = "JWT",
        });
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = Origin,
            ["sub"] = user.Subject,
            ["aud"] = audience,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(5).ToUnixTimeSeconds(),
            ["nonce"] = nonce,
            ["name"] = user.Name,
            ["email"] = user.Email,
            ["roles"] = user.Roles,
        });
        var signingInput = $"{Base64Url(header)}.{Base64Url(payload)}";
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Base64Url(signature)}";
    }

    public async ValueTask DisposeAsync()
    {
        rsa.Dispose();
        await app.DisposeAsync();
        Directory.Delete(directory, recursive: true);
    }

    private static string TempDirectory(string prefix)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
