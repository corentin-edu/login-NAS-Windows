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
                return "0.1";
            }

            int plus = info.IndexOf('+');
            return plus >= 0 ? info[..plus] : info;
        }
    }

    // Vrai tant que le projet n'a pas atteint sa version officielle 1.0.
    public static bool IsBeta => true;

    public static string DisplayWithBetaTag => IsBeta ? $"{Display} BETA" : Display;
}
