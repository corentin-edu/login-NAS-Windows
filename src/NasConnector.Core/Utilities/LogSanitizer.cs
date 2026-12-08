using System.Text.RegularExpressions;

namespace NasConnector.Core.Utilities;

/// <summary>
/// Masquage strict des données sensibles (mots de passe, tokens, clés secrètes) avant journalisation.
/// </summary>
public static class LogSanitizer
{
    private static readonly Regex SensitivePatterns = new(
        @"(?i)(password|mot\s*de\s*passe|motdepasse|pass|pwd|secret|token|credential)\s*[:=]\s*[^\s,;]+",
        RegexOptions.Compiled);

    private static readonly Regex DeleteTargets = new(
        @"(?i)(/delete:[^\s]+)",
        RegexOptions.Compiled);

    /// <summary>
    /// Remplace tout secret par la mention [MASQUÉ].
    /// </summary>
    public static string Sanitize(string? message)
    {
        if (string.IsNullOrEmpty(message)) return string.Empty;

        var clean = SensitivePatterns.Replace(message, "$1: [MASQUÉ]");
        clean = DeleteTargets.Replace(clean, "/delete:[CIBLE_MASQUÉE]");
        return clean;
    }
}

