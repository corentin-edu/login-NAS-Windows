using System.Runtime.InteropServices;

namespace NasConnector.Infrastructure.Win32;

/// <summary>
/// Déclarations P/Invoke pour la bibliothèque mpr.dll (Multiple Provider Router - API de partage de fichiers Windows).
/// </summary>
public static class MprNative
{
    public const int RESOURCETYPE_DISK = 0x00000001;
    public const int RESOURCETYPE_ANY = 0x00000000;
    public const int RESOURCE_CONNECTED = 0x00000001;
    public const int CONNECT_UPDATE_PROFILE = 0x00000001;
    public const int CONNECT_INTERACTIVE = 0x00000008;
    public const int CONNECT_PROMPT = 0x00000010;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NETRESOURCE
    {
        public int dwScope;
        public int dwType;
        public int dwDisplayType;
        public int dwUsage;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpLocalName;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpRemoteName;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpComment;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpProvider;
    }

    /// <summary>
    /// Variante à pointeurs, utilisée uniquement pour lire le tampon de WNetEnumResource.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NETRESOURCE_ENUM
    {
        public int dwScope;
        public int dwType;
        public int dwDisplayType;
        public int dwUsage;
        public IntPtr lpLocalName;
        public IntPtr lpRemoteName;
        public IntPtr lpComment;
        public IntPtr lpProvider;
    }

    [DllImport("mpr.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetAddConnection2W(
        ref NETRESOURCE lpNetResource,
        [MarshalAs(UnmanagedType.LPWStr)] string? lpPassword,
        [MarshalAs(UnmanagedType.LPWStr)] string? lpUserName,
        int dwFlags);

    /// <summary>
    /// Surcharge utilisant un pointeur de mot de passe natif afin d'éviter la persistance en mémoire managée .NET.
    /// </summary>
    [DllImport("mpr.dll", EntryPoint = "WNetAddConnection2W", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetAddConnection2W_Secure(
        ref NETRESOURCE lpNetResource,
        IntPtr lpPassword,
        [MarshalAs(UnmanagedType.LPWStr)] string? lpUserName,
        int dwFlags);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetCancelConnection2W(
        [MarshalAs(UnmanagedType.LPWStr)] string lpName,
        int dwFlags,
        [MarshalAs(UnmanagedType.Bool)] bool fForce);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetGetConnectionW(
        [MarshalAs(UnmanagedType.LPWStr)] string lpLocalName,
        [Out] char[] lpRemoteName,
        ref int lpnLength);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetOpenEnumW(
        int dwScope,
        int dwType,
        int dwUsage,
        IntPtr lpNetResource,
        out IntPtr lphEnum);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int WNetEnumResourceW(
        IntPtr hEnum,
        ref int lpcCount,
        IntPtr lpBuffer,
        ref int lpBufferSize);

    [DllImport("mpr.dll", SetLastError = true)]
    public static extern int WNetCloseEnum(IntPtr hEnum);
}

