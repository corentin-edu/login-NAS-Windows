using NasConnector.Core.Models;

namespace NasConnector.Core.Utilities;

public sealed record DisconnectTarget(string DriveLetter, string ExpectedUnc, string ShareName);

public sealed record SkippedDrive(string DriveLetter, string Reason);

public sealed class DisconnectPlan
{
    public List<DisconnectTarget> ToDisconnect { get; } = new();
    public List<SkippedDrive> Skipped { get; } = new();
}

/// <summary>
/// Décide quelles lettres peuvent être démontées sans toucher un autre partage ou un disque local.
/// </summary>
public static class ShareConnectionGuard
{
    public static string BuildUncPath(string? serverAddress, string? shareName)
    {
        string server = ServerAddressValidator.Normalize(serverAddress);
        string share = (shareName ?? string.Empty).Trim().Trim('\\', '/');
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(share))
        {
            return string.Empty;
        }

        return AppendFolder($@"\\{server}\{share}", folderPath: null);
    }

    /// <summary>
    /// Chemin réellement monté. Windows accepte le partage entier, ou un dossier de ce partage, comme lecteur.
    /// </summary>
    public static string BuildUncPath(string? serverAddress, ShareMapping share)
    {
        string root = BuildUncPath(serverAddress, share.ShareName);
        if (!string.Equals(share.MountMode, "Folder", StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }

        return AppendFolder(root, share.FolderPath);
    }

    private static string AppendFolder(string root, string? folderPath)
    {
        if (root.Length == 0 || string.IsNullOrWhiteSpace(folderPath))
        {
            return root;
        }

        var parts = folderPath.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(part => part == "." || part == ".."))
        {
            return root;
        }

        return root + @"\" + string.Join(@"\", parts);
    }

    public static string NormalizeUnc(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return path.Trim().TrimEnd('\\');
    }

    public static bool IsExactShareMatch(string? actualRemote, string? expectedUnc)
    {
        string actual = NormalizeUnc(actualRemote);
        string expected = NormalizeUnc(expectedUnc);
        return actual.Length > 0
            && expected.Length > 0
            && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    public static bool RemoteBelongsToServer(string? remoteName, string? serverAddress)
    {
        string remote = NormalizeUnc(remoteName);
        string server = ServerAddressValidator.Normalize(serverAddress);
        if (remote.Length == 0 || server.Length == 0)
        {
            return false;
        }

        string serverRoot = @"\\" + server;
        if (string.Equals(remote, serverRoot, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return remote.StartsWith(serverRoot + @"\", StringComparison.OrdinalIgnoreCase);
    }

    public static DisconnectPlan Plan(
        NasProfile profile,
        IReadOnlyDictionary<string, string>? effectiveDriveLetters,
        Func<string, string?> resolveRemote,
        Func<string, bool> isLocalDrive)
    {
        var plan = new DisconnectPlan();
        var effective = effectiveDriveLetters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new Dictionary<string, List<(string ShareName, string ExpectedUnc)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var share in profile.Shares)
        {
            if (string.IsNullOrWhiteSpace(share.ShareName))
            {
                continue;
            }

            string expectedUnc = BuildUncPath(profile.ServerAddress, share);
            if (string.IsNullOrEmpty(expectedUnc))
            {
                continue;
            }

            // Si la session a enregistre une lettre effective, on l'utilise seule.
            // La lettre preferee ne sert de repli que si aucune lettre de session n'est connue.
            var letters = new List<string>();
            if (effective.TryGetValue(share.ShareName, out var sessionLetter))
            {
                letters.Add(DriveLetterHelper.NormalizeDriveLetter(sessionLetter));
            }
            else
            {
                letters.Add(DriveLetterHelper.NormalizeDriveLetter(share.PreferredDriveLetter));
            }

            foreach (string letter in letters.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                if (!candidates.TryGetValue(letter, out var options))
                {
                    options = new List<(string, string)>();
                    candidates[letter] = options;
                }

                if (options.All(o => !string.Equals(o.ExpectedUnc, expectedUnc, StringComparison.OrdinalIgnoreCase)))
                {
                    options.Add((share.ShareName, expectedUnc));
                }
            }
        }

        foreach (var (letter, options) in candidates)
        {
            if (isLocalDrive(letter))
            {
                plan.Skipped.Add(new SkippedDrive(letter, "Disque local laissé intact."));
                continue;
            }

            string? remote = resolveRemote(letter);
            if (string.IsNullOrWhiteSpace(remote))
            {
                continue;
            }

            var match = options.FirstOrDefault(o => IsExactShareMatch(remote, o.ExpectedUnc));
            if (!string.IsNullOrEmpty(match.ExpectedUnc))
            {
                plan.ToDisconnect.Add(new DisconnectTarget(letter, match.ExpectedUnc, match.ShareName));
                continue;
            }

            string expected = string.Join(", ", options.Select(o => o.ExpectedUnc));
            plan.Skipped.Add(new SkippedDrive(
                letter,
                $"Pointe vers {remote.Trim()}, qui ne correspond pas à {expected}."));
        }

        return plan;
    }
}
