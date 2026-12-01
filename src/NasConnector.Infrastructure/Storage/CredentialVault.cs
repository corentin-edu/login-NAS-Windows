using System.Runtime.InteropServices;
using System.Security;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Win32;

namespace NasConnector.Infrastructure.Storage;

public class CredentialVault : ICredentialVault
{
    private const string TargetPrefix = "NASConnector:";
    private readonly ILoggerService? _logger;

    public CredentialVault(ILoggerService? logger = null)
    {
        _logger = logger;
    }

    public static string FormatTargetName(Guid profileId) => $"{TargetPrefix}{profileId:D}";

    public bool SaveCredential(Guid profileId, string username, SecureString password)
    {
        string targetName = FormatTargetName(profileId);
        IntPtr targetNamePtr = IntPtr.Zero;
        IntPtr usernamePtr = IntPtr.Zero;
        IntPtr passwordBstr = IntPtr.Zero;

        try
        {
            targetNamePtr = Marshal.StringToHGlobalUni(targetName);
            usernamePtr = Marshal.StringToHGlobalUni(username);
            passwordBstr = Marshal.SecureStringToBSTR(password);

            int lengthInBytes = password.Length * 2;

            var cred = new Advapi32Native.CREDENTIAL
            {
                Type = Advapi32Native.CRED_TYPE_GENERIC,
                TargetName = targetNamePtr,
                UserName = usernamePtr,
                CredentialBlob = passwordBstr,
                CredentialBlobSize = lengthInBytes,
                Persist = Advapi32Native.CRED_PERSIST_LOCAL_MACHINE,
                AttributeCount = 0,
                Attributes = IntPtr.Zero,
                Comment = IntPtr.Zero,
                TargetAlias = IntPtr.Zero
            };

            bool ok = Advapi32Native.CredWrite(ref cred, 0);
            if (ok)
            {
                _logger?.Info("Identifiants enregistres dans le Gestionnaire d'identifiants Windows.");
            }
            else
            {
                _logger?.Warning($"Echec CredWrite (code Win32 {Marshal.GetLastWin32Error()}).");
            }

            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("Exception lors de l'enregistrement des identifiants.", ex);
            return false;
        }
        finally
        {
            if (targetNamePtr != IntPtr.Zero) Marshal.FreeHGlobal(targetNamePtr);
            if (usernamePtr != IntPtr.Zero) Marshal.FreeHGlobal(usernamePtr);
            if (passwordBstr != IntPtr.Zero) Marshal.ZeroFreeBSTR(passwordBstr);
        }
    }

    public bool TryGetCredential(Guid profileId, out string username, out SecureString? password)
    {
        username = string.Empty;
        password = null;

        string targetName = FormatTargetName(profileId);
        if (!Advapi32Native.CredRead(targetName, Advapi32Native.CRED_TYPE_GENERIC, 0, out IntPtr credPtr))
        {
            _logger?.Info("Aucun identifiant enregistre pour ce profil (CredRead negatif).");
            return false;
        }

        try
        {
            var cred = Marshal.PtrToStructure<Advapi32Native.CREDENTIAL>(credPtr);
            if (cred.UserName != IntPtr.Zero)
            {
                username = Marshal.PtrToStringUni(cred.UserName) ?? string.Empty;
            }

            if (cred.CredentialBlob != IntPtr.Zero && cred.CredentialBlobSize > 0)
            {
                int charCount = cred.CredentialBlobSize / 2;
                password = new SecureString();
                for (int i = 0; i < charCount; i++)
                {
                    char c = (char)Marshal.ReadInt16(cred.CredentialBlob, i * 2);
                    password.AppendChar(c);
                }
                password.MakeReadOnly();
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger?.Error("Exception lors de la lecture des identifiants.", ex);
            return false;
        }
        finally
        {
            Advapi32Native.CredFree(credPtr);
        }
    }

    public bool DeleteCredential(Guid profileId)
    {
        string targetName = FormatTargetName(profileId);
        bool ok = Advapi32Native.CredDelete(targetName, Advapi32Native.CRED_TYPE_GENERIC, 0);
        if (!ok)
        {
            _logger?.Warning($"Echec CredDelete (code Win32 {Marshal.GetLastWin32Error()}).");
        }

        return ok;
    }
}

