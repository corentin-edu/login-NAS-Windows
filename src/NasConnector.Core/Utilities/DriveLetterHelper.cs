namespace NasConnector.Core.Utilities;

/// <summary>
/// Utilitaires de manipulation et de résolution des conflits de lettres de lecteurs.
/// </summary>
public static class DriveLetterHelper
{
    /// <summary>
    /// Normalise une lettre de lecteur sous la forme standard majuscule avec deux-points (ex: "Z:").
    /// </summary>
    public static string NormalizeDriveLetter(string? drive)
    {
        if (string.IsNullOrWhiteSpace(drive)) return string.Empty;
        var trimmed = drive.Trim().TrimEnd('\\', '/').TrimEnd(':').ToUpperInvariant();
        if (trimmed.Length == 1 && trimmed[0] >= 'A' && trimmed[0] <= 'Z')
        {
            return trimmed + ":";
        }
        return drive.Trim();
    }

    /// <summary>
    /// Vérifie si une chaîne représente une lettre de lecteur valide (de C: à Z:).
    /// </summary>
    public static bool IsValidDriveLetter(string? drive)
    {
        if (string.IsNullOrWhiteSpace(drive)) return false;
        var normalized = NormalizeDriveLetter(drive);
        return normalized.Length == 2 
            && normalized[0] >= 'A' && normalized[0] <= 'Z' 
            && normalized[1] == ':';
    }

    /// <summary>
    /// Sélectionne la première lettre disponible dans une liste de candidates,
    /// en excluant celles déjà occupées sur le poste de travail.
    /// </summary>
    public static string? FindAvailableFallback(
        string candidateLetters, 
        IEnumerable<string> currentlyUsedLetters)
    {
        if (string.IsNullOrWhiteSpace(candidateLetters))
        {
            return null;
        }

        var usedSet = new HashSet<string>(
            currentlyUsedLetters.Select(NormalizeDriveLetter), 
            StringComparer.OrdinalIgnoreCase);

        foreach (char ch in candidateLetters.ToUpperInvariant())
        {
            if (ch < 'A' || ch > 'Z') continue;
            string letterWithColon = $"{ch}:";
            if (!usedSet.Contains(letterWithColon))
            {
                return letterWithColon;
            }
        }

        return null;
    }
}

