using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Updates;

/// <summary>
/// Prépare une lecture du dernier numéro publié sur GitHub. Aucun profil ni secret n'est envoyé.
/// Peut aussi télécharger et lancer silencieusement le .msi de la dernière release quand une
/// mise à jour automatique via Velopack n'est pas possible (installation MSI).
/// </summary>
public sealed class GitHubReleaseCatalog : IUpdateCatalog
{
    private readonly ILoggerService? _logger;

    public GitHubReleaseCatalog(ILoggerService? logger = null)
    {
        _logger = logger;
    }

    public async Task<UpdateCheckResult> CheckAsync(string? repository, string currentVersion, CancellationToken cancellationToken = default)
    {
        if (!TrySplitRepository(repository, out string owner, out string repo))
        {
            _logger?.Warning($"MAJ : impossible d'extraire owner/repo depuis '{repository}'");
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible de vérifier la mise à jour."
            };
        }

        if (!ProductVersion.TryParse(currentVersion, out ProductVersion local))
        {
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible de vérifier la mise à jour."
            };
        }

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector");
            using var response = await client.GetAsync("https://api.github.com/repos/" + owner + "/" + repo + "/releases/latest", cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode || !TryReadTag(body, out string tag))
            {
                _logger?.Warning($"MAJ : reponse du service de mise a jour invalide, code {(int)response.StatusCode}");
                return new UpdateCheckResult
                {
                    ContactedServer = true,
                    Message = "Impossible de vérifier la mise à jour."
                };
            }

            if (!ProductVersion.TryParse(tag.Trim().TrimStart('v', 'V'), out ProductVersion remote))
            {
                return new UpdateCheckResult
                {
                    ContactedServer = true,
                    RemoteVersion = tag,
                    Message = "Impossible de vérifier la mise à jour."
                };
            }

            bool newer = remote.CompareTo(local) > 0;
            string? msiUrl = TryReadAssetUrl(body, "NASConnector-Setup.msi", out string foundUrl) ? foundUrl : null;
            string? sha256 = TryReadAssetDigest(body, "NASConnector-Setup.msi", out string foundDigest) ? foundDigest : null;
            string? notes = TryReadReleaseNotes(body, out string foundNotes) ? foundNotes : null;
            _logger?.Info($"MAJ : version locale {local}, version distante {remote}, plus recente = {newer}");
            return new UpdateCheckResult
            {
                ContactedServer = true,
                UpdateAvailable = newer,
                RemoteVersion = remote.ToString(),
                MsiDownloadUrl = newer ? msiUrl : null,
                ReleaseNotes = newer ? notes : null,
                MsiSha256 = newer ? sha256 : null,
                Message = newer
                    ? "Une nouvelle version est disponible."
                    : "Aucune nouvelle mise à jour disponible."
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or SocketException)
        {
            _logger?.Error("MAJ : echec reseau lors de la verification de mise a jour", ex);
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible d'accéder à internet."
            };
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec inattendu lors de la verification de mise a jour", ex);
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible de vérifier la mise à jour."
            };
        }
    }

    public async Task<List<ReleaseHistoryEntry>> ListRecentReleasesAsync(string? repository, int maxCount = 10, CancellationToken cancellationToken = default)
    {
        var entries = new List<ReleaseHistoryEntry>();
        if (!TrySplitRepository(repository, out string owner, out string repo))
        {
            return entries;
        }

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector");
            using var response = await client.GetAsync(
                $"https://api.github.com/repos/{owner}/{repo}/releases?per_page={maxCount}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger?.Warning($"MAJ : reponse invalide pour l'historique des mises a jour, code {(int)response.StatusCode}");
                return entries;
            }

            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            foreach (JsonElement release in document.RootElement.EnumerateArray())
            {
                string tag = release.TryGetProperty("tag_name", out JsonElement tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
                if (tag.Length == 0)
                {
                    continue;
                }

                string notes = release.TryGetProperty("body", out JsonElement bodyEl) ? (bodyEl.GetString() ?? string.Empty).Trim() : string.Empty;
                DateTimeOffset? publishedAt = release.TryGetProperty("published_at", out JsonElement dateEl) &&
                    DateTimeOffset.TryParse(dateEl.GetString(), out DateTimeOffset parsed) ? parsed : null;

                entries.Add(new ReleaseHistoryEntry { Version = tag, Notes = notes, PublishedAt = publishedAt });
            }
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec de la lecture de l'historique des mises a jour", ex);
        }

        return entries;
    }

    private static string UpdateCacheDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NASConnector", "updates");

    public async Task<string?> DownloadMsiUpdateAsync(string downloadUrl, IProgress<int>? progress = null, string? expectedSha256 = null, CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(UpdateCacheDirectory);
            // Chemin stable (pas de Guid) : reutilisable entre deux demarrages de l'app pour
            // eviter de retelecharger le meme .msi deja en cache.
            string path = Path.Combine(UpdateCacheDirectory, "NASConnector-Update.msi");
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector");
            using HttpResponseMessage response = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using FileStream file = File.Create(path);

            // Copie manuelle par tranches (au lieu de CopyToAsync) pour pouvoir calculer et
            // rapporter un pourcentage d'avancement : l'utilisateur voyait juste "Téléchargement"
            // sans savoir si ça avançait ou si ça avait trouvé quelque chose.
            var buffer = new byte[81920];
            long readTotal = 0;
            int lastReportedPercent = -1;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                readTotal += read;
                if (totalBytes is > 0)
                {
                    int percent = (int)(readTotal * 100 / totalBytes.Value);
                    if (percent != lastReportedPercent)
                    {
                        lastReportedPercent = percent;
                        progress?.Report(percent);
                    }
                }
            }

            await file.DisposeAsync();
            if (totalBytes is > 0 && readTotal != totalBytes.Value)
            {
                // Connexion coupee en cours de route (reseau domestique instable) : le fichier
                // est incomplet, l'installer echouerait silencieusement dessus plus tard. On le
                // supprime et on signale un echec tout de suite, au lieu de le mettre en cache.
                _logger?.Error($"MAJ : telechargement incomplet ({readTotal}/{totalBytes} octets), .msi supprime.");
                File.Delete(path);
                return null;
            }

            if (!string.IsNullOrWhiteSpace(expectedSha256))
            {
                using SHA256 sha256 = SHA256.Create();
                await using FileStream verifyStream = File.OpenRead(path);
                byte[] hash = await sha256.ComputeHashAsync(verifyStream, cancellationToken);
                string actual = Convert.ToHexString(hash);
                if (!string.Equals(actual, expectedSha256.Replace("-", string.Empty), StringComparison.OrdinalIgnoreCase))
                {
                    // Fichier different de celui publie par GitHub (telechargement altere, ou
                    // source compromise) : on ne l'installe surtout pas.
                    _logger?.Error("MAJ : empreinte SHA-256 du .msi telecharge invalide, fichier supprime.");
                    File.Delete(path);
                    return null;
                }
            }

            _logger?.Info($"MAJ : .msi telecharge et mis en cache vers {path}.");
            return path;
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec du telechargement du .msi", ex);
            return null;
        }
    }

    public static bool TryReadReleaseNotes(string json, out string notes)
    {
        notes = string.Empty;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("body", out JsonElement value))
            {
                return false;
            }

            notes = (value.GetString() ?? string.Empty).Trim();
            return notes.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> LaunchMsiInstallerAsync(string msiPath, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(msiPath))
            {
                _logger?.Error($"MAJ : le .msi en cache {msiPath} est introuvable, installation annulee.");
                return false;
            }

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                _logger?.Error("MAJ : chemin de l'executable introuvable, impossible de preparer le redemarrage.");
                return false;
            }

            // Un script PowerShell detache fait le travail a notre place : attendre que msiexec
            // termine REELLEMENT (pas juste le lancer), puis relancer l'application. Notre propre
            // processus demarre ce script et peut se fermer tout de suite apres : il ne pourrait
            // pas attendre msiexec lui-meme, puisque celui-ci doit remplacer nos propres fichiers
            // une fois que nous aurons quitte.
            string logPath = Path.Combine(Path.GetTempPath(), $"NASConnector-Update-{Guid.NewGuid():N}.log");
            string scriptPath = Path.Combine(Path.GetTempPath(), $"NASConnector-Update-{Guid.NewGuid():N}.ps1");
            // Capture le code de sortie de msiexec (-PassThru) : une installation silencieuse qui
            // echoue (ex: .msi verrouille par un antivirus) passait avant inaperçue, l'utilisateur
            // se retrouvait juste avec l'ancienne version relancee sans explication.
            string script =
                "$p = Start-Process msiexec.exe -ArgumentList '/i','" + EscapeSingleQuoted(msiPath) + "','/qn','/L*V','" + EscapeSingleQuoted(logPath) + "' -Wait -PassThru" + Environment.NewLine +
                "if ($p.ExitCode -ne 0) { Set-Content -Path '" + EscapeSingleQuoted(UpdateFailureFlagPath) + "' -Value $p.ExitCode }" + Environment.NewLine +
                "Start-Process '" + EscapeSingleQuoted(exePath) + "'";
            await File.WriteAllTextAsync(scriptPath, script, cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            _logger?.Info($"MAJ : lancement du script d'installation depuis {msiPath} + redemarrage.");
            Process.Start(startInfo);
            return true;
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec du lancement de l'installation du .msi", ex);
            return false;
        }
    }

    /// <summary>Chemin fixe (pas de Guid) : SettingsViewModel doit pouvoir le retrouver au demarrage suivant.</summary>
    private static string UpdateFailureFlagPath => Path.Combine(Path.GetTempPath(), "NASConnector-Update-failed.flag");

    private static string EscapeSingleQuoted(string value) => value.Replace("'", "''");

    /// <summary>
    /// Empreinte SHA-256 publiee par GitHub pour un asset (champ "digest", format "sha256:xxxx"),
    /// disponible nativement sans aucune action de build supplementaire.
    /// </summary>
    public static bool TryReadAssetDigest(string json, string assetName, out string digest)
    {
        digest = string.Empty;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out JsonElement nameEl) &&
                    string.Equals(nameEl.GetString(), assetName, StringComparison.OrdinalIgnoreCase) &&
                    asset.TryGetProperty("digest", out JsonElement digestEl))
                {
                    string? value = digestEl.GetString();
                    const string prefix = "sha256:";
                    if (string.IsNullOrWhiteSpace(value) || !value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    digest = value[prefix.Length..];
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static bool TrySplitRepository(string? repository, out string owner, out string repo)
    {
        owner = string.Empty;
        repo = string.Empty;
        if (string.IsNullOrWhiteSpace(repository))
        {
            return false;
        }

        string trimmed = repository.Trim().Trim('/');
        const string githubPrefix = "github.com/";
        int prefixIndex = trimmed.IndexOf(githubPrefix, StringComparison.OrdinalIgnoreCase);
        if (prefixIndex >= 0)
        {
            trimmed = trimmed[(prefixIndex + githubPrefix.Length)..];
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            return false;
        }

        if (parts.Any(part => part.Contains(' ') || part.Contains('\\') || part.Contains('?')))
        {
            return false;
        }

        owner = parts[0];
        repo = parts[1];
        return true;
    }

    public static bool TryReadTag(string json, out string tag)
    {
        tag = string.Empty;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("tag_name", out JsonElement value))
            {
                return false;
            }

            tag = value.GetString() ?? string.Empty;
            return tag.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryReadAssetUrl(string json, string assetName, out string url)
    {
        url = string.Empty;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out JsonElement nameEl) &&
                    string.Equals(nameEl.GetString(), assetName, StringComparison.OrdinalIgnoreCase) &&
                    asset.TryGetProperty("browser_download_url", out JsonElement urlEl))
                {
                    string? value = urlEl.GetString();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        return false;
                    }

                    url = value;
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}