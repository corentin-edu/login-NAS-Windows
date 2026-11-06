using System.Diagnostics;
using Microsoft.Win32;
using NasConnector.Core.Utilities;

namespace NasConnector.Setup;

internal static partial class InstallOperations
{
    public static bool HasPayload()
    {
        using Stream? source = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.NASConnector.exe");
        return source != null;
    }

    public static long RequiredBytes()
    {
        long total = 0;
        using Stream? source = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.NASConnector.exe");
        total += source?.Length ?? (80L * 1024 * 1024);
        string? current = Environment.ProcessPath;
        total += !string.IsNullOrWhiteSpace(current) && File.Exists(current)
            ? new FileInfo(current).Length
            : 32L * 1024 * 1024;
        return total + (32L * 1024 * 1024);
    }

    public static bool TryGetFreeSpace(string? directory, out long available)
    {
        available = 0;
        try
        {
            string full = Path.GetFullPath(string.IsNullOrWhiteSpace(directory) ? DefaultDirectory() : directory);
            string? root = Path.GetPathRoot(full);
            if (string.IsNullOrWhiteSpace(root))
            {
                return false;
            }

            available = new DriveInfo(root).AvailableFreeSpace;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string DefaultDirectory() => InstallDirectory();

    public static string? InstalledVersionText() => ReadInstalledVersion();

    public static void EnsureNewerThanInstalled()
    {
        string? installed = ReadInstalledVersion();
        if (string.IsNullOrWhiteSpace(installed))
        {
            throw new InvalidOperationException("Aucune installation n'est enregistrée. Utilisez NASConnector-Setup.exe.");
        }

        if (!ProductVersion.TryParse(installed, out ProductVersion current)
            || !ProductVersion.TryParse(Program.PackageVersion, out ProductVersion package))
        {
            throw new InvalidOperationException("Le numéro de version est illisible. Aucun fichier n'a été remplacé.");
        }

        if (package.CompareTo(current) <= 0)
        {
            throw new InvalidOperationException(
                $"La version déjà installée ({current}) n'est pas plus ancienne que ce paquet ({package}). Aucun fichier n'a été remplacé.");
        }
    }

    public static void InstallTo(string directory, bool desktopShortcut, IProgress<string>? progress)
    {
        if (!EnsureAppIsClosed())
        {
            throw new InvalidOperationException("NAS Connector est encore ouvert. Fermez-le, puis recommencez.");
        }

        progress?.Report("Copie des fichiers…");
        WriteApplicationFiles(directory);
        progress?.Report("Création des raccourcis et inscription dans les applications Windows…");
        RegisterInstallation(desktopShortcut, directory);
        progress?.Report("Terminé.");
    }

    public static void RepairFiles(IProgress<string>? progress)
    {
        if (!HasPayload())
        {
            throw new InvalidOperationException(
                "Ce programme ne contient pas la copie d'origine des fichiers. " +
                "Relancez le fichier NASConnector-Setup.exe téléchargé pour les restaurer. Les profils n'ont pas été modifiés.");
        }

        InstallTo(InstallDirectory(), File.Exists(DesktopShortcutPath()), progress);
    }

    public static void UninstallConfirmed(bool deleteUserData)
    {
        if (!EnsureAppIsClosed())
        {
            throw new InvalidOperationException("NAS Connector est encore ouvert. Fermez-le, puis recommencez.");
        }

        string installDir = InstallDirectory();
        TryDelete(StartMenuShortcutPath());
        TryDelete(UninstallShortcutPath());
        TryDelete(DesktopShortcutPath());
        TryDeleteDirectory(StartMenuDirectory());

        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(AppRegistryPath, throwOnMissingSubKey: false);

        if (deleteUserData)
        {
            string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NASConnector");
            if (Directory.Exists(dataDir))
            {
                Directory.Delete(dataDir, recursive: true);
            }
        }

        if (!Directory.Exists(installDir))
        {
            return;
        }

        string? current = Environment.ProcessPath;
        if (current == null || !File.Exists(current))
        {
            return;
        }

        string temp = Path.Combine(Path.GetTempPath(), "NASConnector-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(current, temp, overwrite: true);
        Process.Start(new ProcessStartInfo(temp, "--finish-delete \"" + installDir + "\"")
        {
            UseShellExecute = true
        });
    }
}
