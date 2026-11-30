using System.IO;
using NasConnector.Core.Models;

namespace NasConnector.App.Services;

public static class ShortcutStore
{
    public static string DesktopPath => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static IReadOnlyList<ManagedShortcut> CreateDefaults(Guid profileId)
    {
        return
        [
            new ManagedShortcut { Name = "Connecter NAS", Action = "connect", ProfileId = profileId },
            new ManagedShortcut { Name = "Déconnecter NAS", Action = "disconnect", ProfileId = profileId },
            new ManagedShortcut { Name = "Dossier NAS", Action = "folder", ProfileId = profileId }
        ];
    }

    public static void Write(ManagedShortcut shortcut)
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            throw new InvalidOperationException("L'emplacement de NAS Connector est introuvable.");
        }

        string action = shortcut.Action is "disconnect" or "folder" or "connect" ? shortcut.Action : "connect";
        string path = LinkPath(shortcut);
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null)
        {
            throw new InvalidOperationException("Windows n'a pas fourni le composant de raccourci.");
        }

        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = exe;
        link.Arguments = $"--profile {shortcut.ProfileId:D} --action {action}";
        link.WorkingDirectory = Path.GetDirectoryName(exe);
        link.Description = "NAS Connector";
        link.Save();
    }

    public static void DeleteLink(ManagedShortcut shortcut)
    {
        string path = LinkPath(shortcut);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public static string LinkPath(ManagedShortcut shortcut)
    {
        string safe = string.Join("_", shortcut.Name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (safe.Length == 0)
        {
            safe = "NAS Connector";
        }

        return Path.Combine(DesktopPath, safe + ".lnk");
    }
}
