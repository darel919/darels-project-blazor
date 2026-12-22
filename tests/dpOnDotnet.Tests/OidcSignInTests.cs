using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using dpOnDotnet.Auth;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class OidcSignInTests
{
    [Fact]
    public async Task LoginRoundTripAuthenticates()
    {
        await using var provider = await StubOidcProvider.StartAsync(new StubUser("user-1", ["author"]));
        await using var app = await AppHost.StartAsync(provider.Origin);
        using var client = app.Client(out _);

        var signedIn = await SignInAsync(client, app.Origin, "/protected/author");

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Equal("author", await signedIn.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AuthorOnlyPrincipalIsRefusedSuperAdminPolicy()
    {
        await using var provider = await StubOidcProvider.StartAsync(new StubUser("author-1", ["author"]));
        await using var app = await AppHost.StartAsync(provider.Origin);
        using var client = app.Client(out _);

        await SignInAsync(client, app.Origin, "/protected/author");
        var response = await client.GetAsync("/protected/superadmin", Cancellation);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/unauthorized", response.Headers.Location!.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfiguredSuperAdminIsAllowedSuperAdminPolicy()
    {
        await using var provider = await StubOidcProvider.StartAsync(new StubUser("admin-1", []));
        await using var app = await AppHost.StartAsync(provider.Origin, new Dictionary<string, string?>
        {
            ["Auth:SuperAdminSubjects:0"] = $"{provider.Origin}|admin-1",
        });
        using var client = app.Client(out _);

        var signedIn = await SignInAsync(client, app.Origin, "/protected/superadmin");

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Equal("superadmin", await signedIn.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnonymousRequestIsChallenged()
    {
        await using var app = await AppHost.StartAsync("http://127.0.0.1:9");
        using var client = app.Client(out _);

        var response = await client.GetAsync("/protected/author", Cancellation);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/auth/login", response.Headers.Location!.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LogoutEndsSession()
    {
        await using var provider = await StubOidcProvider.StartAsync(new StubUser("user-1", ["author"]));
        await using var app = await AppHost.StartAsync(provider.Origin);
        using var client = app.Client(out _);
        await SignInAsync(client, app.Origin, "/protected/author");

        var token = await app.AntiforgeryTokenAsync(client);
        var logout = await client.PostAsync("/auth/logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
        }), Cancellation);

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        var after = await client.GetAsync("/protected/author", Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.StartsWith("/auth/login", after.Headers.Location!.AbsolutePath, StringComparison.Ordinal);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string origin, string returnUrl)
    {
        var login = await client.GetAsync($"{origin}/auth/login?returnUrl={Uri.EscapeDataString(returnUrl)}", Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var callback = await client.GetAsync(login.Headers.Location!, Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var completed = await client.GetAsync(callback.Headers.Location!, Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, completed.StatusCode);
        return await client.GetAsync(completed.Headers.Location!, Cancellation);
    }

    private sealed class AppHost : IAsyncDisposable
    {
        private readonly WebApplication app;
        private readonly X509Certificate2 certificate;
        private readonly string directory;

        private AppHost(WebApplication app, X509Certificate2 certificate, string directory, string origin)
        {
            this.app = app;
            this.certificate = certificate;
            this.directory = directory;
            Origin = origin;
        }

        public string Origin { get; }

        public static async Task<AppHost> StartAsync(string authority, Dictionary<string, string?>? auth = null)
        {
            var directory = TempDirectory();
            var origin = $"https://127.0.0.1:{FreePort()}";
            var settings = new Dictionary<string, string?>
            {
                ["PublicOrigin"] = origin,
                ["DataProtection:KeysPath"] = Path.Combine(directory, "keys"),
                ["Auth:Authority"] = authority,
                ["Auth:ClientId"] = StubOidcProvider.ClientId,
                ["Auth:RequireHttpsMetadata"] = "false",
                ["Auth:AuthorRole"] = "author",
                ["Auth:SuperAdminRole"] = "superadmin",
            };
            foreach (var pair in auth ?? [])
            {
                settings[pair.Key] = pair.Value;
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = directory });
            builder.Configuration.AddInMemoryCollection(settings);
            builder.Services.AddDarelAuth(builder.Configuration, builder.Environment);
            var certificate = CreateCertificate();
            builder.WebHost.ConfigureKestrel(kestrel =>
                kestrel.Listen(IPAddress.Loopback, new Uri(origin).Port, listen => listen.UseHttps(certificate)));
            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapDarelAuth();
            app.MapGet("/protected/author", () => "author").RequireAuthorization(Policies.Author);
            app.MapGet("/protected/superadmin", () => "superadmin").RequireAuthorization(Policies.SuperAdmin);
            app.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
                Results.Json(new { token = antiforgery.GetAndStoreTokens(context).RequestToken }));
            await app.StartAsync();
            return new AppHost(app, certificate, directory, origin);
        }

        public HttpClient Client(out CookieContainer cookies)
        {
            cookies = new CookieContainer();
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CookieContainer = cookies,
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
            };
            return new HttpClient(handler) { BaseAddress = new Uri(Origin) };
        }

        public async Task<string> AntiforgeryTokenAsync(HttpClient client)
        {
            var response = await client.GetAsync("/antiforgery", Cancellation);
            var document = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            return document.GetProperty("token").GetString()!;
        }

        public async ValueTask DisposeAsync()
        {
            certificate.Dispose();
            await app.DisposeAsync();
            Directory.Delete(directory, recursive: true);
        }
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1));
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dp-oidc-app-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
