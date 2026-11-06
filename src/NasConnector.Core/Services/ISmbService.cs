using System.Security;
using NasConnector.Core.Models;

namespace NasConnector.Core.Services;

public class ConnectionResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Win32ErrorCode { get; set; } = 0;
    public bool IsCredentialConflict1219 { get; set; } = false;
    public Dictionary<string, string> ConnectedDrives { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class DisconnectionResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<string> DisconnectedDrives { get; set; } = new();
    public List<string> FailedDrives { get; set; } = new();
    public List<string> SkippedDrives { get; set; } = new();
}

/// <summary>
/// Connexion SMB déjà ouverte, telle que Windows la présente. Aucun secret n'y figure.
/// </summary>
public sealed class SmbConnectionInfo
{
    public string LocalName { get; init; } = string.Empty;
    public string RemoteName { get; init; } = string.Empty;

    public string DisplayText =>
        string.IsNullOrWhiteSpace(LocalName) ? RemoteName : $"{LocalName} → {RemoteName}";

    /// <summary>
    /// Cible précise à passer à l'API de déconnexion : la lettre si elle existe, sinon le chemin distant.
    /// </summary>
    public string DisconnectName =>
        string.IsNullOrWhiteSpace(LocalName) ? RemoteName : LocalName;
}

public sealed class ShareBrowseResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public List<string> ShareNames { get; init; } = new();
}

public sealed class NamedConnectionCloseResult
{
    public bool Success { get; init; }
    public int Win32ErrorCode { get; init; }
    public string Message { get; init; } = string.Empty;
}

public interface ISmbService
{
    /// <summary>
    /// Récupère la liste des lettres de lecteurs actuellement occupées sur le poste de travail.
    /// </summary>
    IReadOnlyList<string> GetUsedDriveLetters();

    /// <summary>
    /// Récupère le chemin réseau distant (\\serveur\partage) associé à une lettre, ou null si inexistante.
    /// </summary>
    string? GetRemotePathForDrive(string driveLetter);

    /// <summary>
    /// Vérifie si une lettre est un volume local physique (non démontable par le logiciel réseau).
    /// </summary>
    bool IsLocalDrive(string driveLetter);

    /// <summary>
    /// Tente la connexion et le montage des partages définis dans le profil.
    /// Exécuté hors du thread d'UI.
    /// </summary>
    Task<ConnectionResult> ConnectProfileAsync(
        NasProfile profile, 
        string username, 
        SecureString password, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Déconnecte les lecteurs réseau correspondant strictement au profil actif.
    /// </summary>
    Task<DisconnectionResult> DisconnectProfileAsync(
        NasProfile profile, 
        ActiveSessionState sessionState,
        bool forceIfFilesOpen = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Liste les connexions déjà ouvertes vers un serveur, sans les modifier.
    /// </summary>
    Task<IReadOnlyList<SmbConnectionInfo>> ListServerConnectionsAsync(
        string serverAddress,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ferme une connexion déjà nommée (lettre ou chemin UNC exact) après confirmation de l'utilisateur.
    /// Ne supprime aucun identifiant enregistré.
    /// </summary>
    /// <summary>
    /// Ouvre une session temporaire vers IPC$, liste les partages disque, puis referme cette session.
    /// N'est appelée que lorsque l'utilisateur a saisi le serveur et ses identifiants, puis confirmé.
    /// </summary>
    Task<ShareBrowseResult> BrowseSharesAsync(
        string serverAddress,
        string username,
        SecureString password,
        CancellationToken cancellationToken = default);

    Task<NamedConnectionCloseResult> CloseNamedConnectionAsync(
        string connectionName,
        bool force,
        CancellationToken cancellationToken = default);
}

