using System.Runtime.InteropServices;

namespace NasConnector.Infrastructure.Win32;

internal static class NetShareApi
{
    public static List<string> ListDiskShares(string server)
    {
        var names = new List<string>();
        IntPtr buffer = IntPtr.Zero;
        int resume = 0;
        int read;
        int total;
        int result = NetShareEnum(server, 1, out buffer, -1, out read, out total, ref resume);
        if (result != 0 || buffer == IntPtr.Zero)
        {
            return names;
        }

        try
        {
            int size = Marshal.SizeOf<SHARE_INFO_1>();
            for (int i = 0; i < read; i++)
            {
                var info = Marshal.PtrToStructure<SHARE_INFO_1>(buffer + (i * size));
                if (info.Type != 0 || string.IsNullOrWhiteSpace(info.NetName) || info.NetName.EndsWith('$'))
                {
                    continue;
                }

                names.Add(info.NetName);
            }
        }
        finally
        {
            NetApiBufferFree(buffer);
        }

        return names;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHARE_INFO_1
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string NetName;
        public uint Type;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Remark;
    }

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int NetShareEnum(
        string serverName,
        int level,
        out IntPtr buffer,
        int prefMaxLen,
        out int entriesRead,
        out int totalEntries,
        ref int resumeHandle);

    [DllImport("netapi32.dll")]
    private static extern int NetApiBufferFree(IntPtr buffer);
}
