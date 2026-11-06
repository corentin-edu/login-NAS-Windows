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
            PreferredDriveLetter = this.PreferredDriveLetter,
            Description = this.Description,
            OpenInExplorerOnConnect = this.OpenInExplorerOnConnect
        };
    }
}

