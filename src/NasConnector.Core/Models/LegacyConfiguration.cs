namespace NasConnector.Core.Models;

/// <summary>
/// Modélise l'ancienne configuration JSON historique (%LOCALAPPDATA%\NAS-Connecteur\config.json)
/// afin de permettre une migration non-destructive et assistée.
/// </summary>
public class LegacyConfiguration
{
    public int SchemaVersion { get; set; }
    public string ActiveProfile { get; set; } = string.Empty;
    public List<LegacyProfile> Profiles { get; set; } = new();
    public LegacySecurity? Security { get; set; }
    public string Theme { get; set; } = string.Empty;
    public string? LastUpdated { get; set; }
}

public class LegacyProfile
{
    public string Name { get; set; } = string.Empty;
    public string Server { get; set; } = string.Empty;
    public string HomeShare { get; set; } = string.Empty;
    public string HomeDrive { get; set; } = string.Empty;
    public string PublicShare { get; set; } = string.Empty;
    public string PublicDrive { get; set; } = string.Empty;
}

public class LegacySecurity
{
    public bool RequirePin { get; set; }
    public string PinHash { get; set; } = string.Empty;
    public string PinSalt { get; set; } = string.Empty;

    /// <summary>
    /// Indique si cette sécurité utilise le sel statique historique non sécurisé.
    /// </summary>
    public bool HasWeakStaticSalt => 
        string.Equals(PinSalt, "NAS-PRO-SALT-2026", StringComparison.OrdinalIgnoreCase);
}

