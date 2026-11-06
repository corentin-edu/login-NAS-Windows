using NasConnector.Core.Models;

namespace NasConnector.Core.Services;

/// <summary>
/// Service de diagnostic réseau non destructif.
/// </summary>
public interface INetworkDiagnosticService
{
    /// <summary>
    /// Exécute une série de tests réseau non destructifs vers le serveur spécifié.
    /// </summary>
    Task<DiagnosticReport> RunDiagnosticAsync(
        string serverAddress, 
        int timeoutMs = 1500, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Teste rapidement la joignabilité TCP du port SMB 445 en respectant un délai d'attente strict.
    /// </summary>
    Task<bool> TestSmbPortAsync(string serverAddress, int timeoutMs = 1500, CancellationToken cancellationToken = default);
}

