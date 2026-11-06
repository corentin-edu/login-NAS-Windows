using NasConnector.Core.Models;

namespace NasConnector.Core.Services;

/// <summary>
/// Service d'interrogation de l'espace volumique d'un lecteur monté via l'API Win32 GetDiskFreeSpaceEx.
/// L'information est strictement indicative et n'est jamais présentée comme un quota garanti.
/// </summary>
public interface IDriveCapacityService
{
    /// <summary>
    /// Récupère la capacité volumique du système de fichiers pour un lecteur donné.
    /// </summary>
    DriveCapacityInfo GetCapacityInfo(string driveLetter);
}

