namespace NasConnector.Core.Models;

/// <summary>
/// Informations de capacité volumique renvoyées par le système de fichiers pour un lecteur monté.
/// Strictement libellé et documenté comme indicatif, et jamais comme un quota utilisateur garanti.
/// </summary>
public class DriveCapacityInfo
{
    public string DriveLetter { get; set; } = string.Empty;
    public string SharePath { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = false;
    public ulong FreeBytesAvailable { get; set; }
    public ulong TotalNumberOfBytes { get; set; }
    public ulong TotalNumberOfFreeBytes { get; set; }

    /// <summary>
    /// Pourcentage d'espace libre calculé (0 à 100).
    /// </summary>
    public double FreePercentage => TotalNumberOfBytes > 0 
        ? Math.Round((double)FreeBytesAvailable / TotalNumberOfBytes * 100.0, 1) 
        : 0;

    /// <summary>
    /// Libellé officiel normalisé de l'information.
    /// </summary>
    public string DisplayTitle => "Capacité du volume partagé (indicatif)";

    public string FormattedFreeSpace => FormatBytes(FreeBytesAvailable);
    public string FormattedTotalSpace => FormatBytes(TotalNumberOfBytes);

    public string SummaryText => IsAvailable
        ? $"{FormattedFreeSpace} libres sur {FormattedTotalSpace} ({FreePercentage}% libre)"
        : "Information de capacité non communiquée par le serveur";

    private static string FormatBytes(ulong bytes)
    {
        string[] suffixes = { "o", "Ko", "Mo", "Go", "To", "Po" };
        int counter = 0;
        decimal number = bytes;
        while (Math.Round(number / 1024m) >= 1m && counter < suffixes.Length - 1)
        {
            number /= 1024m;
            counter++;
        }
        return $"{number:n1} {suffixes[counter]}";
    }
}

