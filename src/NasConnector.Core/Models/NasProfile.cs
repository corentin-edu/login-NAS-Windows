namespace NasConnector.Core.Models;

/// <summary>
/// Représente un profil de configuration complet d'un serveur NAS ou partage réseau.
/// Aucun paramètre n'est codé en dur : l'utilisateur configure librement chaque propriété.
/// </summary>
public class NasProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Nom convivial du profil (ex. "NAS École", "Serveur Stage", "NAS Domicile").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Adresse IP ou nom d'hôte FQDN/NetBIOS du serveur (sans préfixe \\).
    /// </summary>
    public string ServerAddress { get; set; } = string.Empty;

    /// <summary>
    /// Nom d'utilisateur mémorisé (facultatif).
    /// </summary>
    public string RememberedUsername { get; set; } = string.Empty;

    /// <summary>
    /// Indique si ce profil est le profil actif sélectionné par défaut.
    /// </summary>
    public bool IsDefault { get; set; } = false;

    /// <summary>
    /// Liste personnalisée des partages associés à ce profil.
    /// </summary>
    public List<ShareMapping> Shares { get; set; } = new();

    /// <summary>
    /// Si vrai, alloue automatiquement une lettre libre si la lettre préférée est occupée par un disque local.
    /// </summary>
    public bool AutoFallbackLetter { get; set; } = false;

    /// <summary>
    /// Lettres essayées uniquement si la lettre préférée est déjà prise. Vide tant que l'utilisateur n'en saisit pas.
    /// </summary>
    public string FallbackLetterCandidates { get; set; } = string.Empty;

    /// <summary>
    /// Date de création du profil.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Date de la dernière connexion réussie avec ce profil.
    /// </summary>
    public DateTime? LastConnectedAt { get; set; }

    /// <summary>
    /// Clone complet du profil pour manipulation isolée dans l'interface utilisateur.
    /// </summary>
    public NasProfile Clone()
    {
        var clone = new NasProfile
        {
            Id = this.Id,
            Name = this.Name,
            ServerAddress = this.ServerAddress,
            RememberedUsername = this.RememberedUsername,
            IsDefault = this.IsDefault,
            AutoFallbackLetter = this.AutoFallbackLetter,
            FallbackLetterCandidates = this.FallbackLetterCandidates,
            CreatedAt = this.CreatedAt,
            LastConnectedAt = this.LastConnectedAt,
            Shares = this.Shares.Select(s => s.Clone()).ToList()
        };
        return clone;
    }
}

