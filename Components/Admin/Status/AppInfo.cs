using System.Reflection;
using System.Runtime.InteropServices;

namespace dpOnDotnet.Components.Admin.Status;

public static class AppInfo
{
    public static string Version =>
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";

    public static string Runtime => RuntimeInformation.FrameworkDescription;
}
