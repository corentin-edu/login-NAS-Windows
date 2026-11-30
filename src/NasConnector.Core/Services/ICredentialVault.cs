using System.Security;

namespace NasConnector.Core.Services;

/// <summary>
/// Contrat de gestion des secrets délégué au Gestionnaire d'identifiants Windows (Windows Credential Manager).
/// </summary>
public interface ICredentialVault
{
    /// <summary>
    /// Enregistre les identifiants pour un profil donné de manière sécurisée dans l'OS.
    /// </summary>
    bool SaveCredential(Guid profileId, string username, SecureString password);

    /// <summary>
    /// Tente de lire les identifiants enregistrés pour un profil.
    /// </summary>
    bool TryGetCredential(Guid profileId, out string username, out SecureString? password);

    /// <summary>
    /// Supprime les identifiants enregistrés pour un profil.
    /// </summary>
    bool DeleteCredential(Guid profileId);
}

