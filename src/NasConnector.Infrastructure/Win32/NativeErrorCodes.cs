namespace NasConnector.Infrastructure.Win32;

/// <summary>
/// Codes d'erreurs Win32 usuels pour les opérations réseau SMB et d'authentification.
/// </summary>
public static class NativeErrorCodes
{
    public const int NO_ERROR = 0;
    public const int ERROR_ACCESS_DENIED = 5;
    public const int ERROR_BAD_NETPATH = 53;
    public const int ERROR_NETWORK_BUSY = 54;
    public const int ERROR_NETNAME_DELETED = 64;
    public const int ERROR_BAD_NET_NAME = 67;
    public const int ERROR_ALREADY_ASSIGNED = 85;
    public const int ERROR_INVALID_PASSWORD = 86;
    public const int ERROR_BUSY = 170;
    public const int ERROR_MORE_DATA = 234;
    public const int ERROR_NO_MORE_ITEMS = 259;
    public const int ERROR_SESSION_CREDENTIAL_CONFLICT = 1219; // Multiple connections by same user with different credentials
    public const int ERROR_LOGON_FAILURE = 1326;
    public const int ERROR_PASSWORD_EXPIRED = 1330;
    public const int ERROR_ACCOUNT_DISABLED = 1331;
    public const int ERROR_DEVICE_ALREADY_REMEMBERED = 1202;
    public const int ERROR_NOT_CONNECTED = 2250;
    public const int ERROR_OPEN_FILES = 2401;

    public static string GetFriendlyErrorMessage(int errorCode)
    {
        return errorCode switch
        {
            NO_ERROR => "Opération réussie.",
            ERROR_ACCESS_DENIED => "Accès refusé. Vérifiez vos autorisations sur le partage distant.",
            ERROR_BAD_NETPATH => "Le serveur ou le chemin réseau est introuvable. Vérifiez l'adresse IP et la connexion réseau.",
            ERROR_BAD_NET_NAME => "Le nom de partage distant spécifié n'existe pas sur le serveur.",
            ERROR_ALREADY_ASSIGNED => "Cette lettre de lecteur est déjà assignée sur ce poste.",
            ERROR_INVALID_PASSWORD or ERROR_LOGON_FAILURE => "Échec de connexion : nom d'utilisateur ou mot de passe incorrect.",
            ERROR_PASSWORD_EXPIRED => "Votre mot de passe sur le serveur a expiré.",
            ERROR_ACCOUNT_DISABLED => "Votre compte sur le serveur NAS est désactivé.",
            ERROR_SESSION_CREDENTIAL_CONFLICT => "Une session réseau est déjà active vers ce serveur avec un compte différent (erreur Windows 1219).",
            ERROR_DEVICE_ALREADY_REMEMBERED => "La lettre de lecteur a déjà été enregistrée dans le profil de l'utilisateur.",
            ERROR_NOT_CONNECTED => "Ce lecteur réseau n'est actuellement pas connecté.",
            ERROR_OPEN_FILES => "Des fichiers sont actuellement ouverts sur ce lecteur réseau.",
            _ => $"Erreur système Windows #{errorCode}."
        };
    }
}

