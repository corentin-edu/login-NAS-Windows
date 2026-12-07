using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;
using NasConnector.Infrastructure.Win32;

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
                _logger?.Warning($"MAJ : reponse GitHub invalide, code {(int)response.StatusCode}");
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
            string? msiSha256 = TryReadAssetDigest(body, "NASConnector-Setup.msi", out string foundDigest) ? foundDigest : null;
            _logger?.Info($"MAJ : version locale {local}, version distante {remote}, plus recente = {newer}");
            return new UpdateCheckResult
            {
                ContactedServer = true,
                UpdateAvailable = newer,
                RemoteVersion = remote.ToString(),
                MsiDownloadUrl = newer ? msiUrl : null,
                MsiSha256 = newer ? msiSha256 : null,
                Message = newer
                    ? "Une nouvelle version est disponible."
                    : "Aucune nouvelle mise à jour disponible."
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or SocketException)
        {
            _logger?.Error("MAJ : echec reseau lors de la verification GitHub", ex);
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible d'accéder à internet."
            };
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec inattendu lors de la verification GitHub", ex);
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Impossible de vérifier la mise à jour."
            };
        }
    }

    public async Task<bool> DownloadAndLaunchMsiUpdateAsync(string downloadUrl, string? expectedSha256, CancellationToken cancellationToken = default)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"NASConnector-Update-{Guid.NewGuid():N}.msi");
        try
        {
            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector");
                using HttpResponseMessage response = await client.GetAsync(downloadUrl, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using FileStream file = File.Create(tempPath);
                await response.Content.CopyToAsync(file, cancellationToken);
            }

            if (!await VerifyDownloadedMsiAsync(tempPath, expectedSha256, cancellationToken))
            {
                DeleteQuietly(tempPath);
                return false;
            }

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                _logger?.Error("MAJ : chemin de l'executable introuvable, impossible de preparer le redemarrage.");
                DeleteQuietly(tempPath);
                return false;
            }

            // Un script PowerShell detache fait le travail a notre place : attendre que msiexec
            // termine REELLEMENT (pas juste le lancer), puis relancer l'application. Notre propre
            // processus demarre ce script et peut se fermer tout de suite apres : il ne pourrait
            // pas attendre msiexec lui-meme, puisque celui-ci doit remplacer nos propres fichiers
            // une fois que nous aurons quitte.
            string logPath = Path.Combine(Path.GetTempPath(), $"NASConnector-Update-{Guid.NewGuid():N}.log");
            string scriptPath = Path.Combine(Path.GetTempPath(), $"NASConnector-Update-{Guid.NewGuid():N}.ps1");
            string script =
                "Start-Process msiexec.exe -ArgumentList '/i','" + EscapeSingleQuoted(tempPath) + "','/qn','/L*V','" + EscapeSingleQuoted(logPath) + "' -Wait" + Environment.NewLine +
                "Start-Process '" + EscapeSingleQuoted(exePath) + "'";
            await File.WriteAllTextAsync(scriptPath, script, cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            _logger?.Info($"MAJ : .msi telecharge vers {tempPath}, lancement du script d'installation + redemarrage.");
            Process.Start(startInfo);
            return true;
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ : echec du telechargement ou du lancement de la mise a jour", ex);
            DeleteQuietly(tempPath);
            return false;
        }
    }

    /// <summary>
    /// Verifie l'integrite du .msi deja telecharge : d'abord son empreinte SHA-256 (fournie par
    /// l'API GitHub Releases), puis sa signature Authenticode si le fichier en porte une. Un
    /// .msi non signe est accepte (ce projet n'est pas encore signe), mais une empreinte
    /// incorrecte ou une signature invalide bloquent toujours l'installation.
    /// </summary>
    private async Task<bool> VerifyDownloadedMsiAsync(string filePath, string? expectedSha256, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(expectedSha256))
        {
            string actualSha256;
            await using (FileStream stream = File.OpenRead(filePath))
            {
                byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
                actualSha256 = Convert.ToHexString(hash).ToLowerInvariant();
            }

            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                _logger?.Error($"MAJ : empreinte SHA-256 du .msi telecharge invalide (attendue {expectedSha256}, obtenue {actualSha256}). Installation refusee.");
                return false;
            }

            _logger?.Info("MAJ : empreinte SHA-256 du .msi verifiee avec succes.");
        }
        else
        {
            _logger?.Warning("MAJ : aucune empreinte SHA-256 fournie par GitHub pour ce .msi, verification d'integrite ignoree.");
        }

        AuthenticodeStatus signature = WinTrustNative.Verify(filePath);
        switch (signature)
        {
            case AuthenticodeStatus.Invalid:
                _logger?.Error("MAJ : signature Authenticode du .msi invalide ou alteree. Installation refusee.");
                return false;
            case AuthenticodeStatus.Valid:
                _logger?.Info("MAJ : signature Authenticode du .msi valide.");
                return true;
            default: // Unsigned : limitation connue du projet, pas une regression de cette verification.
                _logger?.Warning("MAJ : le .msi n'est pas signe (Authenticode). Seule l'empreinte SHA-256 protege cette installation.");
                return true;
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Le fichier temporaire sera nettoye plus tard par Windows ; rien de plus a faire ici.
        }
    }

    private static string EscapeSingleQuoted(string value) => value.Replace("'", "''");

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

    public static bool TryReadAssetDigest(string json, string assetName, out string sha256)
    {
        sha256 = string.Empty;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                if (!asset.TryGetProperty("name", out JsonElement nameEl) ||
                    !string.Equals(nameEl.GetString(), assetName, StringComparison.OrdinalIgnoreCase) ||
                    !asset.TryGetProperty("digest", out JsonElement digestEl))
                {
                    continue;
                }

                // Format GitHub : "sha256:<64 caracteres hexadecimaux>".
                string? digest = digestEl.GetString();
                const string prefix = "sha256:";
                if (digest == null || !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                string hex = digest[prefix.Length..];
                if (hex.Length != 64 || !hex.All(Uri.IsHexDigit))
                {
                    return false;
                }

                sha256 = hex;
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}