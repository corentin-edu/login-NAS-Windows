using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Updates;

/// <summary>
/// Prépare une lecture du dernier numéro publié sur GitHub. Aucun profil ni secret n'est envoyé.
/// Le téléchargement et l'installation restent hors de cette classe.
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
            _logger?.Info($"MAJ : version locale {local}, version distante {remote}, plus recente = {newer}");
            return new UpdateCheckResult
            {
                ContactedServer = true,
                UpdateAvailable = newer,
                RemoteVersion = remote.ToString(),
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
}
