using System.Net.Http;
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
    public async Task<UpdateCheckResult> CheckAsync(string? repository, string currentVersion, CancellationToken cancellationToken = default)
    {
        if (!TrySplitRepository(repository, out string owner, out string repo))
        {
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "Aucun dépôt GitHub n'est indiqué. Aucune donnée n'a été envoyée. Quand un dépôt public sera choisi, ce bouton pourra comparer les numéros de version, sans télécharger l'installateur."
            };
        }

        if (!ProductVersion.TryParse(currentVersion, out ProductVersion local))
        {
            return new UpdateCheckResult
            {
                ContactedServer = false,
                Message = "La version locale est illisible. Aucune requête n'a été envoyée."
            };
        }

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector");
            string address = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";
            using var response = await client.GetAsync(address, cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode || !TryReadTag(body, out string tag))
            {
                return new UpdateCheckResult
                {
                    ContactedServer = true,
                    Message = "Le dépôt n'a pas fourni de version publiée. Aucun fichier n'a été téléchargé."
                };
            }

            if (!ProductVersion.TryParse(tag.Trim().TrimStart('v', 'V'), out ProductVersion remote))
            {
                return new UpdateCheckResult
                {
                    ContactedServer = true,
                    RemoteVersion = tag,
                    Message = $"Une publication « {tag} » existe, mais son numéro n'est pas comparable. Aucun fichier n'a été téléchargé."
                };
            }

            bool newer = remote.CompareTo(local) > 0;
            return new UpdateCheckResult
            {
                ContactedServer = true,
                UpdateAvailable = newer,
                RemoteVersion = remote.ToString(),
                Message = newer
                    ? $"La version {remote} est publiée. Téléchargez l'installateur vous-même et vérifiez son éditeur avant de l'ouvrir. NAS Connector ne l'installe pas automatiquement."
                    : $"La version publiée ({remote}) n'est pas plus récente que {local}. Aucun fichier n'a été téléchargé."
            };
        }
        catch (Exception)
        {
            return new UpdateCheckResult
            {
                ContactedServer = true,
                Message = "La vérification n'a pas abouti. Aucun fichier n'a été téléchargé et aucune configuration NAS n'a été envoyée."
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

        string[] parts = repository.Trim().Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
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
