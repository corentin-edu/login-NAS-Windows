using System.Runtime.InteropServices;

namespace NasConnector.Infrastructure.Win32;

public enum AuthenticodeStatus
{
    /// <summary>Le fichier ne porte aucune signature numerique.</summary>
    Unsigned,

    /// <summary>Le fichier est signe et la signature (chaine de confiance comprise) est valide.</summary>
    Valid,

    /// <summary>Le fichier est signe mais la signature est invalide, revoquee ou alteree.</summary>
    Invalid
}

/// <summary>
/// Declarations P/Invoke pour wintrust.dll : verifie la signature Authenticode d'un fichier
/// deja telecharge sur le disque, avant toute execution silencieuse.
/// </summary>
public static class WinTrustNative
{
    private const int WTD_UI_NONE = 2;
    private const int WTD_REVOKE_NONE = 0;
    private const int WTD_CHOICE_FILE = 1;
    private const int WTD_STATEACTION_VERIFY = 1;
    private const int WTD_STATEACTION_CLOSE = 2;
    private const int WTD_SAFER_FLAG = 0x100;
    private const uint TRUST_E_NOSIGNATURE = 0x800B0100;
    private const uint TRUST_E_SUBJECT_FORM_UNKNOWN = 0x800B0003;
    private const uint TRUST_E_PROVIDER_UNKNOWN = 0x800B0001;

    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public int cbStruct;
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public int cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public int dwUIChoice;
        public int fdwRevocationChecks;
        public int dwUnionChoice;
        public IntPtr pFile;
        public int dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public int dwProvFlags;
        public int dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, IntPtr pWVTData);

    /// <summary>
    /// Verifie la signature Authenticode du fichier donne. N'indique jamais une erreur par
    /// exception : un fichier non signe renvoie <see cref="AuthenticodeStatus.Unsigned"/>.
    /// </summary>
    public static AuthenticodeStatus Verify(string filePath)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = filePath,
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero
        };

        IntPtr fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var trustData = new WINTRUST_DATA
            {
                cbStruct = Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = fileInfoPtr,
                dwStateAction = WTD_STATEACTION_VERIFY,
                dwProvFlags = WTD_SAFER_FLAG
            };

            IntPtr trustDataPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_DATA>());
            try
            {
                Marshal.StructureToPtr(trustData, trustDataPtr, false);
                uint result;
                try
                {
                    result = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, trustDataPtr);
                }
                finally
                {
                    // L'etat verifie doit toujours etre ferme pour liberer les ressources internes de
                    // WinTrust, meme si WinVerifyTrust a leve une exception plus haut.
                    var closeData = Marshal.PtrToStructure<WINTRUST_DATA>(trustDataPtr);
                    closeData.dwStateAction = WTD_STATEACTION_CLOSE;
                    Marshal.StructureToPtr(closeData, trustDataPtr, false);
                    WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, trustDataPtr);
                }

                return result switch
                {
                    0 => AuthenticodeStatus.Valid,
                    TRUST_E_NOSIGNATURE or TRUST_E_SUBJECT_FORM_UNKNOWN or TRUST_E_PROVIDER_UNKNOWN => AuthenticodeStatus.Unsigned,
                    _ => AuthenticodeStatus.Invalid
                };
            }
            finally
            {
                Marshal.FreeHGlobal(trustDataPtr);
            }
        }
        finally
        {
            // DestroyStructure libere aussi le buffer natif alloue par StructureToPtr pour
            // pcwszFilePath (une chaine marshalee) ; FreeHGlobal seul laissait fuir ce buffer.
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(fileInfoPtr);
            Marshal.FreeHGlobal(fileInfoPtr);
        }
    }
}
