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
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Réseau Local",
                    Title = "Réseau local",
                    Details = "Connexion active.",
                    Severity = DiagnosticSeverity.Success,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
            else
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Réseau Local",
                    Title = "Réseau local",
                    Details = "Aucune connexion active.",
                    Severity = DiagnosticSeverity.Error,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
        }
        catch (Exception)
        {
            report.Items.Add(new DiagnosticItem
            {
                Category = "Réseau Local",
                Title = "Réseau local",
                Details = "Lecture impossible.",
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
                        Title = "Adresse",
                        Details = srv,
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
                        Title = "Adresse",
                        Details = ips,
                        Severity = DiagnosticSeverity.Success,
                        DurationMs = sw.ElapsedMilliseconds
                    });
                }
            }
            catch (Exception)
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Résolution",
                    Title = "Adresse",
                    Details = "Nom introuvable.",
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
                    Title = "Partage de fichiers",
                    Details = "Le NAS répond.",
                    Severity = DiagnosticSeverity.Success,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
            else
            {
                report.Items.Add(new DiagnosticItem
                {
                    Category = "Service SMB",
                    Title = "Partage de fichiers",
                    Details = "Le NAS ne répond pas.",
                    Severity = DiagnosticSeverity.Error,
                    DurationMs = sw.ElapsedMilliseconds
                });
            }
        }

        // 4. Statut des lettres de lecteurs Windows
        sw.Restart();
        try
        {
            var networkDrives = new List<string>();
            foreach (var letter in _smbService.GetUsedDriveLetters())
            {
                if (_smbService.IsLocalDrive(letter))
                {
                    continue;
                }

                string? remote = _smbService.GetRemotePathForDrive(letter);
                networkDrives.Add(string.IsNullOrWhiteSpace(remote) ? letter : $"{letter} → {remote}");
            }

            report.Items.Add(new DiagnosticItem
            {
                Category = "Lecteurs",
                Title = "Lecteurs réseau",
                Details = networkDrives.Count == 0 ? "Aucun." : string.Join(", ", networkDrives),
                Severity = DiagnosticSeverity.Info,
                DurationMs = sw.ElapsedMilliseconds
            });
        }
        catch (Exception)
        {
            report.Items.Add(new DiagnosticItem
            {
                Category = "Lecteurs",
                Title = "Lecteurs réseau",
                Details = "Lecture impossible.",
                Severity = DiagnosticSeverity.Warning,
                DurationMs = sw.ElapsedMilliseconds
            });
        }

        return report;
    }
}

