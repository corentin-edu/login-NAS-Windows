namespace NasConnector.Core.Models;

/// <summary>
/// Représente l'association entre un nom de partage réseau distant et une lettre de lecteur Windows.
/// </summary>
public class ShareMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Nom ou sous-chemin du partage sur le serveur (ex. "home", "Public", "Documents").
    /// </summary>
    public string ShareName { get; set; } = string.Empty;

    /// <summary>
    /// Share : le partage entier devient le lecteur. Folder : un dossier de ce partage devient le lecteur.
    /// </summary>
    public string MountMode { get; set; } = "Share";

    /// <summary>
    /// Dossier relatif au partage, utilisé seulement lorsque <see cref="MountMode"/> vaut Folder.
    /// </summary>
    public string FolderPath { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool MountsWholeShare
    {
        get => !string.Equals(MountMode, "Folder", StringComparison.OrdinalIgnoreCase);
        set
        {
            if (value)
            {
                MountMode = "Share";
            }
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool MountsFolder
    {
        get => string.Equals(MountMode, "Folder", StringComparison.OrdinalIgnoreCase);
        set
        {
            if (value)
            {
                MountMode = "Folder";
            }
        }
    }

    /// <summary>
    /// Lettre de lecteur préférée avec deux-points (ex. "Z:"). Vide tant que l'utilisateur ne la choisit pas.
    /// </summary>
    public string PreferredDriveLetter { get; set; } = string.Empty;

    /// <summary>
    /// Description conviviale (ex. "Espace Personnel", "Partage Commun").
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Indique si ce lecteur doit être ouvert automatiquement dans l'Explorateur Windows lors de la connexion.
    /// </summary>
    public bool OpenInExplorerOnConnect { get; set; } = false;

    /// <summary>
    /// Clone l'objet pour permettre l'édition sans altérer l'original prématurément.
    /// </summary>
    public ShareMapping Clone()
    {
        return new ShareMapping
        {
            Id = this.Id,
            ShareName = this.ShareName,
            MountMode = this.MountMode,
            FolderPath = this.FolderPath,
            PreferredDriveLetter = this.PreferredDriveLetter,
            Description = this.Description,
            OpenInExplorerOnConnect = this.OpenInExplorerOnConnect
        };
    }
}

