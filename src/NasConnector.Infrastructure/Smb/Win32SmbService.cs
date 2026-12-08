using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;
using NasConnector.Infrastructure.Win32;

namespace NasConnector.Infrastructure.Smb;

public class Win32SmbService : ISmbService
{
    private readonly ILoggerService _logger;

    public Win32SmbService(ILoggerService logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<string> GetUsedDriveLetters()
    {
        var list = new List<string>();
        uint required = Kernel32Native.GetLogicalDriveStringsW(0, null);
        if (required > 0)
        {
            char[] buffer = new char[required];
            uint length = Kernel32Native.GetLogicalDriveStringsW(required, buffer);
            if (length > 0 && length < buffer.Length)
            {
                string raw = new string(buffer, 0, (int)length);
                foreach (string drive in raw.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    string letter = DriveLetterHelper.NormalizeDriveLetter(drive);
                    if (DriveLetterHelper.IsValidDriveLetter(letter))
                    {
                        list.Add(letter);
                    }
                }

                return list;
            }
        }

        foreach (var drive in DriveInfo.GetDrives())
        {
            string fallback = DriveLetterHelper.NormalizeDriveLetter(drive.Name);
            if (DriveLetterHelper.IsValidDriveLetter(fallback))
            {
                list.Add(fallback);
            }
        }

        return list;
    }

    public string? GetRemotePathForDrive(string driveLetter)
    {
        string norm = DriveLetterHelper.NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrEmpty(norm)) return null;

        char[] buffer = new char[512];
        int bufferLength = buffer.Length;

        int res = MprNative.WNetGetConnectionW(norm, buffer, ref bufferLength);
        if (res == NativeErrorCodes.NO_ERROR)
        {
            return new string(buffer).TrimEnd('\0');
        }
        return null;
    }

    public bool IsLocalDrive(string driveLetter)
    {
        string norm = DriveLetterHelper.NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrEmpty(norm)) return false;

        string root = norm.TrimEnd(':') + @":\";
        uint type = Kernel32Native.GetDriveTypeW(root);

        // Disque fixe, clé USB/amovible ou lecteur CD
        return type is Kernel32Native.DRIVE_FIXED or Kernel32Native.DRIVE_REMOVABLE or Kernel32Native.DRIVE_CDROM;
    }

    public async Task<ConnectionResult> ConnectProfileAsync(
        NasProfile profile, 
        string username, 
        SecureString password, 
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var result = new ConnectionResult();
            string srv = ServerAddressValidator.Normalize(profile.ServerAddress);

            _logger.Info($"Démarrage de la connexion pour le profil '{profile.Name}' vers \\\\{srv}");

            if (profile.Shares.Count == 0 || profile.Shares.All(s => string.IsNullOrWhiteSpace(s.ShareName)))
            {
                result.Success = false;
                result.Message = "Ce profil ne contient aucun partage. Ajoutez au moins un partage avant de vous connecter.";
                return result;
            }

            var usedLetters = GetUsedDriveLetters();
            var plannedDrives = new Dictionary<ShareMapping, string>();

            // 1. Planification et résolution des conflits de lettres
            foreach (var share in profile.Shares)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    result.Success = false;
                    result.Message = "Opération de connexion annulée.";
                    return result;
                }

                string pref = DriveLetterHelper.NormalizeDriveLetter(share.PreferredDriveLetter);
                if (!DriveLetterHelper.IsValidDriveLetter(pref))
                {
                    result.Success = false;
                    result.Message = $"Le partage « {share.ShareName} » n'a pas de lettre de lecteur valide.";
                    return result;
                }

                string targetUnc = ShareConnectionGuard.BuildUncPath(srv, share);

                // La lettre est-elle déjà prise ?
                if (usedLetters.Contains(pref, StringComparer.OrdinalIgnoreCase))
                {
                    // Vérifier si elle pointe déjà vers notre partage exact
                    string? existingRemote = GetRemotePathForDrive(pref);
                    if (string.Equals(existingRemote, targetUnc, StringComparison.OrdinalIgnoreCase))
                    {
                        // Déjà connecté vers ce partage exact
                        plannedDrives[share] = pref;
                        continue;
                    }

                    // Conflit détecté
                    if (profile.AutoFallbackLetter)
                    {
                        var allOccupied = usedLetters.Concat(plannedDrives.Values);
                        string? fallback = DriveLetterHelper.FindAvailableFallback(profile.FallbackLetterCandidates, allOccupied);
                        if (fallback != null)
                        {
                            _logger.Info($"Conflit sur {pref} : bascule automatique vers la lettre de secours {fallback}");
                            plannedDrives[share] = fallback;
                        }
                        else
                        {
                            result.Success = false;
                            result.Message = $"La lettre {pref} est occupée et aucune lettre de secours n'est disponible.";
                            return result;
                        }
                    }
                    else
                    {
                        result.Success = false;
                        result.Message = $"La lettre préférée {pref} est déjà occupée par un autre volume sur ce poste.";
                        return result;
                    }
                }
                else
                {
                    plannedDrives[share] = pref;
                }
            }

            // 2. Exécution du montage Win32
            IntPtr passwordPtr = IntPtr.Zero;
            try
            {
                if (password != null && password.Length > 0)
                {
                    passwordPtr = Marshal.SecureStringToGlobalAllocUnicode(password);
                }

                var newlyMounted = new List<string>();

                foreach (var (share, driveLetter) in plannedDrives)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        result.Success = false;
                        result.Message = "Connexion interrompue.";
                        return result;
                    }

                    string remoteUnc = ShareConnectionGuard.BuildUncPath(srv, share);

                    // Deja pret (meme lettre, meme chemin) : on evite seulement de re-demander
                    // Windows si le partage repond reellement. Sans ce controle, une lettre
                    // restee mappee vers une session morte (NAS redemarre, deconnexion sale)
                    // etait consideree "prete" sans jamais verifier le mot de passe tape.
                    string? currentRemote = GetRemotePathForDrive(driveLetter);
                    if (string.Equals(currentRemote, remoteUnc, StringComparison.OrdinalIgnoreCase) &&
                        Directory.Exists(remoteUnc))
                    {
                        result.ConnectedDrives[share.ShareName] = driveLetter;
                        continue;
                    }

                    if (currentRemote != null)
                    {
                        // Mappage existant mais mort : on le libere avant de reconnecter pour de
                        // vrai, sinon WNetAddConnection2W echoue avec ERROR_ALREADY_ASSIGNED (85)
                        // sans jamais verifier les identifiants.
                        MprNative.WNetCancelConnection2W(driveLetter, 0, fForce: true);
                    }

                    var nr = new MprNative.NETRESOURCE
                    {
                        dwType = MprNative.RESOURCETYPE_DISK,
                        lpLocalName = driveLetter,
                        lpRemoteName = remoteUnc,
                        lpProvider = null
                    };

                    int code = MprNative.WNetAddConnection2W_Secure(
                        ref nr, 
                        passwordPtr, 
                        string.IsNullOrWhiteSpace(username) ? null : username, 
                        0); // Pas de flag persistant automatique sans accord

                    if (code == NativeErrorCodes.NO_ERROR)
                    {
                        _logger.Info($"Lecteur monté avec succès : {driveLetter} -> {remoteUnc}");
                        newlyMounted.Add(driveLetter);
                        result.ConnectedDrives[share.ShareName] = driveLetter;
                    }
                    else
                    {
                        _logger.Warning($"Échec montage {driveLetter} -> {remoteUnc} (Code Win32: {code})");
                        result.Win32ErrorCode = code;
                        result.Success = false;

                        if (code == NativeErrorCodes.ERROR_SESSION_CREDENTIAL_CONFLICT)
                        {
                            result.IsCredentialConflict1219 = true;
                            result.Message = "Une session SMB est déjà ouverte vers ce serveur avec un autre compte (erreur Windows 1219). Aucune session n'a été fermée.";
                        }
                        else
                        {
                            result.Message = NativeErrorCodes.GetFriendlyErrorMessage(code);
                        }

                        RollbackMountedDrives(newlyMounted);
                        foreach (string rolledBack in newlyMounted)
                        {
                            var mountedShare = result.ConnectedDrives.FirstOrDefault(pair =>
                                string.Equals(pair.Value, rolledBack, StringComparison.OrdinalIgnoreCase)).Key;
                            if (!string.IsNullOrEmpty(mountedShare))
                            {
                                result.ConnectedDrives.Remove(mountedShare);
                            }
                        }
                        return result;
                    }
                }

                result.Success = true;
                result.Message = $"{result.ConnectedDrives.Count} lecteur(s) connecté(s) avec succès.";
                return result;
            }
            finally
            {
                if (passwordPtr != IntPtr.Zero)
                {
                    Marshal.ZeroFreeGlobalAllocUnicode(passwordPtr);
                }
            }
        }, cancellationToken);
    }

    public async Task<DisconnectionResult> DisconnectProfileAsync(
        NasProfile profile, 
        ActiveSessionState sessionState,
        bool forceIfFilesOpen = false,
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var result = new DisconnectionResult();

            _logger.Info($"Démarrage de la déconnexion pour le profil '{profile.Name}'");

            var plan = ShareConnectionGuard.Plan(
                profile,
                sessionState.EffectiveDriveLetters,
                GetRemotePathForDrive,
                IsLocalDrive);

            foreach (var skipped in plan.Skipped)
            {
                _logger.Info($"Lecteur {skipped.DriveLetter} ignoré : {skipped.Reason}");
                result.SkippedDrives.Add(skipped.DriveLetter);
            }

            foreach (var target in plan.ToDisconnect)
            {
                string drive = target.DriveLetter;

                if (IsLocalDrive(drive))
                {
                    _logger.Warning($"Le lecteur {drive} est un disque local. Opération refusée.");
                    result.SkippedDrives.Add(drive);
                    continue;
                }

                string? remote = GetRemotePathForDrive(drive);
                if (!ShareConnectionGuard.IsExactShareMatch(remote, target.ExpectedUnc))
                {
                    _logger.Info($"Le lecteur {drive} ne correspond plus à {target.ExpectedUnc}. Déconnexion annulée.");
                    result.SkippedDrives.Add(drive);
                    continue;
                }

                int res = MprNative.WNetCancelConnection2W(drive, 0, forceIfFilesOpen);
                if (res == NativeErrorCodes.NO_ERROR)
                {
                    _logger.Info($"Lecteur déconnecté avec succès : {drive}");
                    result.DisconnectedDrives.Add(drive);
                }
                else if (res == NativeErrorCodes.ERROR_OPEN_FILES && !forceIfFilesOpen)
                {
                    _logger.Warning($"Fichiers ouverts sur {drive}. Démontage bloqué.");
                    result.FailedDrives.Add(drive);
                    result.Message = "Des fichiers sont actuellement ouverts sur les lecteurs. Fermez-les ou forcez la déconnexion.";
                }
                else
                {
                    _logger.Warning($"Échec déconnexion {drive} (Code: {res})");
                    result.FailedDrives.Add(drive);
                }
            }

            result.Success = result.FailedDrives.Count == 0;
            if (string.IsNullOrEmpty(result.Message))
            {
                if (!result.Success)
                {
                    result.Message = "Certains lecteurs du profil n'ont pas pu être déconnectés.";
                }
                else if (result.DisconnectedDrives.Count > 0)
                {
                    result.Message = $"{result.DisconnectedDrives.Count} lecteur(s) déconnecté(s).";
                }
                else
                {
                    result.Message = "Aucun lecteur du profil n'était connecté.";
                }
            }

            if (result.SkippedDrives.Count > 0)
            {
                result.Message += " Les lecteurs qui ne correspondent pas exactement au profil ont été laissés intacts.";
            }

            return result;
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<SmbConnectionInfo>> ListServerConnectionsAsync(
        string serverAddress,
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var found = new List<SmbConnectionInfo>();
            string server = ServerAddressValidator.Normalize(serverAddress);
            if (string.IsNullOrEmpty(server))
            {
                return (IReadOnlyList<SmbConnectionInfo>)found;
            }

            foreach (var (localName, remoteName) in EnumerateConnectedResources())
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (!ShareConnectionGuard.RemoteBelongsToServer(remoteName, server))
                {
                    continue;
                }

                found.Add(new SmbConnectionInfo
                {
                    LocalName = localName,
                    RemoteName = remoteName
                });
            }

            return (IReadOnlyList<SmbConnectionInfo>)found;
        }, cancellationToken);
    }

    public async Task<NamedConnectionCloseResult> CloseNamedConnectionAsync(
        string connectionName,
        bool force,
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(connectionName))
            {
                return new NamedConnectionCloseResult
                {
                    Success = false,
                    Message = "Aucune connexion à fermer n'a été indiquée."
                };
            }

            string target = connectionName.Trim();
            if (DriveLetterHelper.IsValidDriveLetter(target) && IsLocalDrive(target))
            {
                _logger.Warning($"Refus de fermer {target} : il s'agit d'un disque local.");
                return new NamedConnectionCloseResult
                {
                    Success = false,
                    Message = "Un disque local ne peut pas être fermé par NAS Connector."
                };
            }

            _logger.Info($"Fermeture explicite demandée pour {target} (force={force}). Aucun identifiant n'est supprimé.");
            int code = MprNative.WNetCancelConnection2W(target, 0, force);
            bool success = code is NativeErrorCodes.NO_ERROR or NativeErrorCodes.ERROR_NOT_CONNECTED;
            return new NamedConnectionCloseResult
            {
                Success = success,
                Win32ErrorCode = code,
                Message = success
                    ? $"Connexion {target} fermée."
                    : NativeErrorCodes.GetFriendlyErrorMessage(code)
            };
        }, cancellationToken);
    }

    private static List<(string LocalName, string RemoteName)> EnumerateConnectedResources()
    {
        var list = new List<(string, string)>();
        int open = MprNative.WNetOpenEnumW(
            MprNative.RESOURCE_CONNECTED,
            MprNative.RESOURCETYPE_ANY,
            0,
            IntPtr.Zero,
            out IntPtr handle);

        if (open != NativeErrorCodes.NO_ERROR)
        {
            return list;
        }

        try
        {
            int bufferSize = 16384;
            IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                while (true)
                {
                    int count = -1;
                    int size = bufferSize;
                    int result = MprNative.WNetEnumResourceW(handle, ref count, buffer, ref size);
                    if (result == NativeErrorCodes.ERROR_NO_MORE_ITEMS)
                    {
                        break;
                    }

                    if (result != NativeErrorCodes.NO_ERROR || count <= 0)
                    {
                        break;
                    }

                    int structSize = Marshal.SizeOf<MprNative.NETRESOURCE_ENUM>();
                    for (int i = 0; i < count; i++)
                    {
                        var item = Marshal.PtrToStructure<MprNative.NETRESOURCE_ENUM>(IntPtr.Add(buffer, i * structSize));
                        string local = item.lpLocalName == IntPtr.Zero
                            ? string.Empty
                            : Marshal.PtrToStringUni(item.lpLocalName) ?? string.Empty;
                        string remote = item.lpRemoteName == IntPtr.Zero
                            ? string.Empty
                            : Marshal.PtrToStringUni(item.lpRemoteName) ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(remote))
                        {
                            list.Add((local, remote));
                        }
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            MprNative.WNetCloseEnum(handle);
        }

        return list;
    }

    public Task<ShareBrowseResult> BrowseSharesAsync(string serverAddress, string username, SecureString password, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            string server = ServerAddressValidator.Normalize(serverAddress);
            if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(username) || password.Length == 0)
            {
                return new ShareBrowseResult { Message = "Indiquez le serveur, le nom d'utilisateur et le mot de passe avant de lister les partages." };
            }

            string ipc = $@"\\{server}\IPC$";
            IntPtr passwordPtr = IntPtr.Zero;
            bool connected = false;
            try
            {
                passwordPtr = Marshal.SecureStringToGlobalAllocUnicode(password);
                var resource = new MprNative.NETRESOURCE
                {
                    dwType = MprNative.RESOURCETYPE_ANY,
                    lpRemoteName = ipc
                };
                int added = MprNative.WNetAddConnection2W_Secure(ref resource, passwordPtr, username, 0);
                if (added != NativeErrorCodes.NO_ERROR && added != 1219)
                {
                    return new ShareBrowseResult { Message = "La session temporaire n'a pas pu être ouverte. Aucun lecteur n'a été ajouté à ce PC." };
                }

                connected = added == NativeErrorCodes.NO_ERROR;
                List<string> names = NetShareApi.ListDiskShares(server);
                return new ShareBrowseResult
                {
                    Success = true,
                    ShareNames = names,
                    Message = names.Count == 0
                        ? "Aucun partage disque visible avec ces identifiants."
                        : "Partages visibles : " + string.Join(", ", names) + ". Choisissez-en un dans le profil. La session temporaire a été refermée."
                };
            }
            finally
            {
                if (connected)
                {
                    MprNative.WNetCancelConnection2W(ipc, 0, fForce: false);
                }

                if (passwordPtr != IntPtr.Zero)
                {
                    Marshal.ZeroFreeGlobalAllocUnicode(passwordPtr);
                }
            }
        }, cancellationToken);
    }

    private void RollbackMountedDrives(IEnumerable<string> drives)
    {
        foreach (var drive in drives)
        {
            try
            {
                MprNative.WNetCancelConnection2W(drive, 0, fForce: true);
            }
            catch
            {
            }
        }
    }
}

