using System.Reflection;

namespace NasConnector.App;

internal static class AppVersionInfo
{
    public static string Display
    {
        get
        {
            string? info = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;

            if (string.IsNullOrWhiteSpace(info))
            {
                return "1.0.0-beta.1";
            }

            int plus = info.IndexOf('+');
            return plus >= 0 ? info[..plus] : info;
        }
    }
}
