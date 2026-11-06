using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;
using NasConnector.Infrastructure.Win32;

namespace NasConnector.Infrastructure.Diagnostics;

public class DriveCapacityService : IDriveCapacityService
{
    private readonly ISmbService _smbService;

    public DriveCapacityService(ISmbService smbService)
    {
        _smbService = smbService;
    }

    public DriveCapacityInfo GetCapacityInfo(string driveLetter)
    {
        string norm = DriveLetterHelper.NormalizeDriveLetter(driveLetter);
        var info = new DriveCapacityInfo
        {
            DriveLetter = norm,
            SharePath = _smbService.GetRemotePathForDrive(norm) ?? string.Empty
        };

        if (string.IsNullOrEmpty(norm)) return info;

        string directoryPath = norm.TrimEnd(':') + @":\";

        bool success = Kernel32Native.GetDiskFreeSpaceExW(
            directoryPath,
            out ulong freeBytesAvailable,
            out ulong totalNumberOfBytes,
            out ulong totalNumberOfFreeBytes);

        if (success && totalNumberOfBytes > 0)
        {
            info.IsAvailable = true;
            info.FreeBytesAvailable = freeBytesAvailable;
            info.TotalNumberOfBytes = totalNumberOfBytes;
            info.TotalNumberOfFreeBytes = totalNumberOfFreeBytes;
        }

        return info;
    }
}

