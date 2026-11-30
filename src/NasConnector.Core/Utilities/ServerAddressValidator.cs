using System.Net;
using System.Text.RegularExpressions;

namespace NasConnector.Core.Utilities;

/// <summary>
/// Validation et nettoyage d'adresses réseau (IP, nom d'hôte FQDN ou NetBIOS).
/// </summary>
public static class ServerAddressValidator
{
    private static readonly Regex HostnameRegex = new(
        @"^([a-zA-Z0-9]([a-zA-Z0-9\-]{0,61}[a-zA-Z0-9])?\.)*[a-zA-Z0-9]([a-zA-Z0-9\-]{0,61}[a-zA-Z0-9])?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Supprime les antislashs initiaux et finaux accidentels (ex: "\\192.168.1.10\" -> "192.168.1.10").
    /// </summary>
    public static string Normalize(string? server)
    {
        if (string.IsNullOrWhiteSpace(server)) return string.Empty;
        var s = server.Trim();
        s = s.TrimStart('\\', '/');
        s = s.TrimEnd('\\', '/');
        return s.Trim();
    }

    /// <summary>
    /// Valide si l'adresse est une IPv4/IPv6 valide ou un nom d'hôte réseau admissible.
    /// </summary>
    public static bool IsValid(string? server)
    {
        var cleaned = Normalize(server);
        if (string.IsNullOrWhiteSpace(cleaned)) return false;

        // 1. Test IPv4 ou IPv6
        if (IPAddress.TryParse(cleaned, out _))
        {
            return true;
        }

        // 2. Test nom NetBIOS ou FQDN
        if (cleaned.Length <= 255 && HostnameRegex.IsMatch(cleaned))
        {
            return true;
        }

        return false;
    }
}

