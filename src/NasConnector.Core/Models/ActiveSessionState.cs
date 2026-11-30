namespace NasConnector.Core.Models;

/// <summary>
/// Maintient l'état en mémoire vive d'une session de connexion active.
/// Permet de tracer les lettres effectives allouées (notamment en cas de bascule de secours).
/// </summary>
public class ActiveSessionState
{
    public Guid? ProfileId { get; set; }
    public string ProfileName { get; set; } = string.Empty;
    public string ConnectedServer { get; set; } = string.Empty;
    public string AuthenticatedUsername { get; set; } = string.Empty;
    public DateTime? ConnectedAt { get; set; }

    /// <summary>
    /// Table de correspondance : Identifiant ou nom du partage -> Lettre Windows réellement montée.
    /// Ex. : "home" -> "M:" (suite à un repli dynamique car H: était occupé par une clé USB).
    /// </summary>
    public Dictionary<string, string> EffectiveDriveLetters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Indique si la session est actuellement considérée comme active et connectée.
    /// </summary>
    public bool IsConnected => ProfileId.HasValue && EffectiveDriveLetters.Count > 0;

    /// <summary>
    /// Réinitialise l'état lors de la déconnexion.
    /// </summary>
    public void Reset()
    {
        ProfileId = null;
        ProfileName = string.Empty;
        ConnectedServer = string.Empty;
        AuthenticatedUsername = string.Empty;
        ConnectedAt = null;
        EffectiveDriveLetters.Clear();
    }
}

