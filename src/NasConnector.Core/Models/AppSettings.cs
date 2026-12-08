namespace NasConnector.Core.Models;

/// <summary>
/// Préférences et réglages globaux de l'application NAS Connector.
/// </summary>
public class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>
    /// Thème visuel de l'interface : "System", "Light", "Dark".
    /// </summary>
    public string Theme { get; set; } = "Light";

    /// <summary>
    /// Si vrai, l'application se lance automatiquement au démarrage de la session Windows.
    /// </summary>
    public bool StartWithWindows { get; set; } = false;

    /// <summary>
    /// Si vrai, le bouton [✕] de fermeture minimise dans la zone de notification au lieu de quitter.
    /// </summary>
    /// <summary>
    /// Vrai par défaut : une application qui gere des lecteurs reseau doit rester active
    /// en arriere-plan. L'utilisateur peut la quitter depuis le menu de la zone de notification.
    /// </summary>
    public bool MinimizeToTrayOnClose { get; set; } = true;

    /// <summary>
    /// Affiche une info-bulle près de l'horloge lors des montages et démontages.
    /// </summary>
    public bool ShowNotifications { get; set; } = true;

    /// <summary>
    /// Délai d'attente réseau maximal en millisecondes pour les pré-tests TCP (par défaut 1500 ms).
    /// </summary>
    public int NetworkTimeoutMs { get; set; } = 1500;

    /// <summary>
    /// Affiche ou masque la jauge indicative de capacité volumique dans le tableau de bord.
    /// </summary>
    public bool ShowDriveCapacityInfo { get; set; } = true;

    /// <summary>
    /// Date de la dernière modification des paramètres.
    /// </summary>
    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Ancien champ saisi à la main. L'adresse est désormais fixe dans l'application et ce champ n'est plus utilisé.
    /// </summary>
    public string UpdateRepository { get; set; } = string.Empty;

    public bool DefaultShortcutsCreated { get; set; }

    public List<ManagedShortcut> Shortcuts { get; set; } = new();

    /// <summary>
    /// Si vrai, le .msi de mise à jour déjà téléchargé en arrière-plan s'installe tout seul
    /// (sans confirmation) au prochain démarrage ou à la fermeture de l'application.
    /// </summary>
    public bool AutoInstallUpdates { get; set; } = false;

    /// <summary>
    /// Version du .msi actuellement mis en cache localement, prêt à être installé.
    /// </summary>
    public string? PendingUpdateVersion { get; set; }

    /// <summary>
    /// Chemin local du .msi déjà téléchargé pour PendingUpdateVersion.
    /// </summary>
    public string? PendingUpdateMsiPath { get; set; }

    /// <summary>
    /// Notes de version (changelog) de la mise à jour actuellement en cache (PendingUpdateVersion).
    /// </summary>
    public string? PendingUpdateNotes { get; set; }

    /// <summary>
    /// Version dont l'installation vient d'être lancée juste avant un redémarrage de
    /// l'application. Si elle correspond à la version actuellement lancée au prochain
    /// démarrage, un message "mise à jour effectuée" s'affiche une seule fois.
    /// </summary>
    public string? AppliedUpdateVersion { get; set; }

    /// <summary>
    /// Notes de version affichées par ce message, copiées depuis PendingUpdateNotes au
    /// moment de lancer l'installation.
    /// </summary>
    public string? AppliedUpdateNotes { get; set; }
}

