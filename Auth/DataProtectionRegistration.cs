using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace dpOnDotnet.Auth;

internal static class DataProtectionRegistration
{
    public static IServiceCollection AddDarelDataProtection(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configured = configuration[AuthConstants.DataProtectionKeysPathKey];
        var relative = string.IsNullOrWhiteSpace(configured) ? AuthConstants.DataProtectionDefaultKeysPath : configured;
        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, relative));
        var protection = services.AddDataProtection()
            .SetApplicationName(AuthConstants.ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(directory));
        if (configuration["DataProtection:CertificatePath"] is { Length: > 0 } certificate)
        {
            protection.ProtectKeysWithCertificate(
                X509CertificateLoader.LoadPkcs12FromFile(certificate, configuration["DataProtection:CertificatePassword"]));
        }

        return services;
    }
}
