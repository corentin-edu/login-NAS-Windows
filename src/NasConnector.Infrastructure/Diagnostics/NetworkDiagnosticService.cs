using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Diagnostics;

public class NetworkDiagnosticService : INetworkDiagnosticService
{
    private readonly ISmbService _smbService;

    public NetworkDiagnosticService(ISmbService smbService)
    {
        _smbService = smbService;
    }

    public async Task<bool> TestSmbPortAsync(string serverAddress, int timeoutMs = 1500, CancellationToken cancellationToken = default)
    {
        string srv = ServerAddressValidator.Normalize(serverAddress);
        if (string.IsNullOrWhiteSpace(srv)) return false;

        timeoutMs = NetworkTimeoutPolicy.Clamp(timeoutMs);

        using var client = new TcpClient();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeoutMs);

            await client.ConnectAsync(srv, 445, cts.Token);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public async Task<DiagnosticReport> RunDiagnosticAsync(
        string serverAddress, 
        int timeoutMs = 1500, 
        CancellationToken cancellationToken = default)
    {
        timeoutMs = NetworkTimeoutPolicy.Clamp(timeoutMs);

        var report = new DiagnosticReport
        {
            ExecutedAt = DateTime.Now,
            TargetServer = serverAddress
        };

        // 1. Interfaces réseau locales
        var sw = Stopwatch.StartNew();
        try
        {
            var upInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up && 
                             ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .ToList();

            if (upInterfaces.Count > 0)
            {
                var names = string.Join(", ", upInterfaces.Select(i => $"{i.Name} ({i.NetworkInterfaceType})"));
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Réseau Local",
                    Title = "Interface(s) réseau active(s)",
                    Details = names,
                    Severity = DiagnosticSeverity.Success,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
            else
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Réseau Local",
                    Title = "Aucune interface réseau active",
                    Details = "Vérifiez votre câble réseau Ethernet ou votre connexion Wi-Fi.",
                    Severity = DiagnosticSeverity.Error,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
        }
        catch (Exception ex)
        {
            report.Items.Add(new DiagnosticItem
            {
                Category = "Réseau Local",
                Title = "Impossible d'énumérer les cartes réseau",
                Details = ex.Message,
                Severity = DiagnosticSeverity.Warning,
                DurationMs = sw.ElapsedMilliseconds
            });
        }

        // 2. Résolution DNS du serveur NAS
        string srv = ServerAddressValidator.Normalize(serverAddress);
        if (!string.IsNullOrWhiteSpace(srv))
        {
            sw.Restart();
            try
            {
                if (IPAddress.TryParse(srv, out _))
                {
                    report.Items.Add(new DiagnosticItem
                    {
                        Category = "Résolution",
                        Title = $"Adresse IP directe spécifiée ({srv})",
                        Details = "Aucune résolution DNS requise.",
                        Severity = DiagnosticSeverity.Success,
                        DurationMs = sw.ElapsedMilliseconds
                    });
                }
                else
                {
                    var hostEntry = await Dns.GetHostEntryAsync(srv, cancellationToken);
                    var ips = string.Join(", ", hostEntry.AddressList.Select(ip => ip.ToString()));
                    report.Items.Add(new DiagnosticItem
                    {
                        Category = "Résolution",
                        Title = $"Nom d'hôte résolu ({srv})",
                        Details = $"Adresse(s) IP associée(s) : {ips}",
                        Severity = DiagnosticSeverity.Success,
                        DurationMs = sw.ElapsedMilliseconds
                    });
                }
            }
            catch (Exception ex)
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Résolution",
                    Title = $"Échec de résolution du nom ({srv})",
                    Details = $"Vérifiez l'orthographe du nom ou utilisez directement l'adresse IP du NAS ({ex.Message}).",
                    Severity = DiagnosticSeverity.Error,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }

            // 3. Test port SMB 445
            sw.Restart();
            bool smbOnline = await TestSmbPortAsync(srv, timeoutMs, cancellationToken);
            if (smbOnline)
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Service SMB",
                    Title = $"Serveur NAS joignable ({srv}:445)",
                    Details = $"Le port de partage de fichiers SMB est ouvert et a répondu en {sw.ElapsedMilliseconds} ms.",
                    Severity = DiagnosticSeverity.Success,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
            else
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Service SMB",
                    Title = $"Serveur NAS injoignable ({srv}:445)",
                    Details = "Le port SMB 445 ne répond pas. Le NAS est peut-être éteint, déconnecté ou bloqué par un pare-feu.",
                    Severity = DiagnosticSeverity.Error,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
        }

        // 4. Statut des lettres de lecteurs Windows
        sw.Restart();
        try
        {
            var used = _smbService.GetUsedDriveLetters();
            var detailsList = new List<string>();

            foreach (var letter in used)
            {
                if (_smbService.IsLocalDrive(letter))
                {
                    detailsList.Add($"{letter} [Disque local]");
                }
                else
                {
                    string? remote = _smbService.GetRemotePathForDrive(letter);
                    detailsList.Add($"{letter} -> {(remote ?? "Lecteur réseau inconnu")}");
                }
            }

            report.Items.Add(new DiagnosticItem
            {
                Category = "Lecteurs",
                Title = $"{used.Count} lettre(s) de lecteur actuellement occupée(s)",
                Details = string.Join(" | ", detailsList),
                Severity = DiagnosticSeverity.Info,
                DurationMs = sw.ElapsedMilliseconds
            });
        }
        catch (Exception ex)
        {
            report.Items.Add(new DiagnosticItem
            {
                Category = "Lecteurs",
                Title = "Erreur d'analyse des lecteurs",
                Details = ex.Message,
                Severity = DiagnosticSeverity.Warning,
                DurationMs = sw.ElapsedMilliseconds
            });
        }

        return report;
    }
}

