using System.ComponentModel;

namespace NasConnector.Core.Models;

/// <summary>
/// Représente un profil de configuration complet d'un serveur NAS ou partage réseau.
/// Aucun paramètre n'est codé en dur : l'utilisateur configure librement chaque propriété.
/// </summary>
public class NasProfile : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Nom convivial du profil, choisi par l'utilisateur.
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
    /// Si vrai, le mot de passe peut être conservé dans le Gestionnaire d'identifiants Windows. Il n'est jamais écrit dans le profil.
    /// </summary>
    [System.Text.Json.Serialization.JsonPropertyName("RememberCredential")]
    public bool RememberPassword { get; set; }

    /// <summary>
    /// Indique si ce profil est le profil actif sélectionné par défaut.
    /// </summary>
    public bool IsDefault { get; set; } = false;

    private bool _isPinned;

    /// <summary>
    /// Si vrai, ce profil est épinglé en haut de la liste "Mes NAS" pour un accès rapide.
    /// Notifie l'UI : sans ça, l'étoile et le badge "Épinglé" ne se mettaient à jour qu'au
    /// rechargement complet de la liste (l'objet profil n'était pas un modèle WPF).
    /// </summary>
    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (_isPinned != value)
            {
                _isPinned = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPinned)));
            }
        }
    }

    /// <summary>
    /// Liste personnalisée des partages associés à ce profil.
    /// </summary>
    public List<ShareMapping> Shares { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public string PrimaryLocation
    {
        get
        {
            ShareMapping? share = Shares.FirstOrDefault();
            if (share == null || string.IsNullOrWhiteSpace(ServerAddress))
            {
                return "Partage non indiqué";
            }

            string path = Utilities.ShareConnectionGuard.BuildUncPath(ServerAddress, share);
            return path.Length == 0 ? "Partage non indiqué" : path;
        }
    }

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
            RememberPassword = this.RememberPassword,
            IsDefault = this.IsDefault,
            IsPinned = this.IsPinned,
            AutoFallbackLetter = this.AutoFallbackLetter,
            FallbackLetterCandidates = this.FallbackLetterCandidates,
            CreatedAt = this.CreatedAt,
            LastConnectedAt = this.LastConnectedAt,
            Shares = this.Shares.Select(s => s.Clone()).ToList()
        };
        return clone;
    }
}

