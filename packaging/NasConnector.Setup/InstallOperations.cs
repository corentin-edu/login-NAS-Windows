using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NasConnector.Core.Utilities;

namespace NasConnector.Setup;

internal static partial class InstallOperations
{
    public const string AppName = "NAS Connector";
    public const string Publisher = "NAS Connector Project";
    public const string AppExeName = "NASConnector.exe";
    public const string SetupExeName = "NASConnector-Setup.exe";
    public const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\NAS Connector";
    public const string AppRegistryPath = @"Software\NAS Connector";

    public static int Check()
    {
        if (!TryCompareInstalled(out int compared))
        {
            return string.IsNullOrWhiteSpace(ReadInstalledVersion()) ? 2 : 1;
        }

        if (compared < 0)
        {
            return 3;
        }

        return compared == 0 ? 0 : 4;
    }

    /// <summary>
    /// Même fichier pour l'installation, la mise à jour et la maintenance.
    /// Une version déjà présente plus ancienne déclenche la mise à jour.
    /// </summary>
    public static WizardMode DetectLaunchMode()
    {
        if (!TryCompareInstalled(out int compared))
        {
            return WizardMode.Setup;
        }

        return compared < 0 ? WizardMode.Update : WizardMode.Maintenance;
    }

    private static bool TryCompareInstalled(out int installedComparedToPackage)
    {
        installedComparedToPackage = 0;
        string? installed = ReadInstalledVersion();
        if (string.IsNullOrWhiteSpace(installed)
            || !ProductVersion.TryParse(installed, out ProductVersion current)
            || !ProductVersion.TryParse(Program.PackageVersion, out ProductVersion package))
        {
            return false;
        }

        installedComparedToPackage = current.CompareTo(package);
        return true;
    }

    public static void Install()
    {
        string? installed = ReadInstalledVersion();
        if (ProductVersion.TryParse(installed, out ProductVersion current)
            && ProductVersion.TryParse(Program.PackageVersion, out ProductVersion package))
        {
            int compared = current.CompareTo(package);
            if (compared > 0)
            {
                MessageBox.Show(
                    $"Une version plus récente est déjà installée : {installed}.",
                    AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (compared == 0)
            {
                DialogResult again = MessageBox.Show(
                    $"NAS Connector {installed} est déjà installé.{Environment.NewLine}Réinstaller cette version ?",
                    AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                if (again != DialogResult.Yes)
                {
                    return;
                }
            }
        }

        if (!EnsureAppIsClosed())
        {
            return;
        }

        bool desktop = MessageBox.Show(
            "Créer un raccourci sur le Bureau ?",
            AppName,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        try
        {
            WriteApplicationFiles(InstallDirectory());
            RegisterInstallation(desktop, InstallDirectory());
            MessageBox.Show(
                $"NAS Connector {Program.PackageVersion} est installé.{Environment.NewLine}{InstallDirectory()}",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public static void Update()
    {
        string? installed = ReadInstalledVersion();
        if (!ProductVersion.TryParse(installed, out ProductVersion current)
            || !ProductVersion.TryParse(Program.PackageVersion, out ProductVersion package))
        {
            MessageBox.Show(
                "Aucune installation de NAS Connector n'a été détectée." + Environment.NewLine +
                "Utilisez NASConnector-Setup.exe pour la première installation.",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        int compared = current.CompareTo(package);
        if (compared == 0)
        {
            MessageBox.Show(
                $"NAS Connector {installed} est déjà installé. Aucune mise à jour n'est nécessaire.",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        if (compared > 0)
        {
            MessageBox.Show(
                $"Une version plus récente est déjà installée : {installed}." + Environment.NewLine +
                $"Cette mise à jour ({Program.PackageVersion}) ne sera pas appliquée.",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        DialogResult confirm = MessageBox.Show(
            $"Version installée : {installed}{Environment.NewLine}Nouvelle version : {Program.PackageVersion}{Environment.NewLine}{Environment.NewLine}Remplacer les fichiers de l'application ? Les profils enregistrés dans votre dossier personnel sont conservés.",
            AppName,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes || !EnsureAppIsClosed())
        {
            return;
        }

        try
        {
            WriteApplicationFiles(InstallDirectory());
            RegisterInstallation(File.Exists(DesktopShortcutPath()), InstallDirectory());
            MessageBox.Show(
                $"NAS Connector a été mis à jour vers {Program.PackageVersion}.",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public static void Uninstall()
    {
        DialogResult confirm = MessageBox.Show(
            "Désinstaller NAS Connector de ce PC ?",
            AppName,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes)
        {
            return;
        }

        if (!EnsureAppIsClosed())
        {
            return;
        }

        string installDir = InstallDirectory();
        TryDelete(StartMenuShortcutPath());
        TryDelete(UninstallShortcutPath());
        TryDelete(DesktopShortcutPath());
        TryDeleteDirectory(StartMenuDirectory());

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryPath, throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(AppRegistryPath, throwOnMissingSubKey: false);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NASConnector");
        if (Directory.Exists(dataDir))
        {
            DialogResult deleteData = MessageBox.Show(
                "Souhaitez-vous également supprimer définitivement vos profils et paramètres NAS enregistrés sur ce PC ?",
                AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (deleteData == DialogResult.Yes)
            {
                try
                {
                    Directory.Delete(dataDir, recursive: true);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        if (!Directory.Exists(installDir))
        {
            return;
        }

        string? current = Environment.ProcessPath;
        string temp = Path.Combine(Path.GetTempPath(), "NASConnector-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
        if (current != null && File.Exists(current))
        {
            File.Copy(current, temp, overwrite: true);
            Process.Start(new ProcessStartInfo(temp, "--finish-delete \"" + installDir + "\"")
            {
                UseShellExecute = true
            });
        }
    }

    public static int FinishDelete(string[] args)
    {
        string? dir = args.SkipWhile(arg => !arg.Equals("--finish-delete", StringComparison.OrdinalIgnoreCase)).Skip(1).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Thread.Sleep(800);
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // Le dossier reste en place si un fichier est encore ouvert.
            }
        }

        string? self = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(self))
        {
            MoveFileEx(self, null, 4);
        }

        return 0;
    }

    private static void WriteApplicationFiles(string dir)
    {
        Directory.CreateDirectory(dir);
        Extract("payload.NASConnector.exe", Path.Combine(dir, AppExeName));
        CopyRunningInstaller(dir);
        TryDelete(Path.Combine(dir, "NASConnector-Uninstall.exe"));
    }

    private static void CopyRunningInstaller(string dir)
    {
        string? current = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(current) || !File.Exists(current))
        {
            throw new InvalidOperationException("L'installateur en cours d'exécution est introuvable.");
        }

        string destination = Path.Combine(dir, SetupExeName);
        if (string.Equals(Path.GetFullPath(current), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        File.Copy(current, destination, overwrite: true);
    }

    private static void RegisterInstallation(bool desktopShortcutAlreadyExists, string dir)
    {
        string appExe = Path.Combine(dir, AppExeName);
        string setupExe = Path.Combine(dir, SetupExeName);
        Directory.CreateDirectory(StartMenuDirectory());
        ShortcutWriter.Create(StartMenuShortcutPath(), appExe, dir, AppName);
        ShortcutWriter.Create(UninstallShortcutPath(), setupExe, dir, "Désinstaller " + AppName, "--uninstall");
        if (desktopShortcutAlreadyExists)
        {
            ShortcutWriter.Create(DesktopShortcutPath(), appExe, dir, AppName);
        }

        using RegistryKey uninstall = Registry.CurrentUser.CreateSubKey(UninstallRegistryPath);
        uninstall.SetValue("DisplayName", AppName);
        uninstall.SetValue("DisplayVersion", Program.PackageVersion);
        uninstall.SetValue("Publisher", Publisher);
        uninstall.SetValue("InstallLocation", dir);
        uninstall.SetValue("UninstallString", "\"" + setupExe + "\" --uninstall");
        uninstall.SetValue("ModifyPath", "\"" + setupExe + "\" --maintenance");
        uninstall.SetValue("DisplayIcon", appExe);
        try { uninstall.DeleteValue("NoModify", throwOnMissingValue: false); } catch { }
        try { uninstall.DeleteValue("NoRepair", throwOnMissingValue: false); } catch { }
        long bytes = new FileInfo(appExe).Length + new FileInfo(setupExe).Length;
        uninstall.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);

        using RegistryKey app = Registry.CurrentUser.CreateSubKey(AppRegistryPath);
        app.SetValue("InstalledVersion", Program.PackageVersion);
        app.SetValue("InstallLocation", dir);
    }

    private static void Extract(string resourceName, string destination)
    {
        using Stream? source = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (source == null)
        {
            throw new InvalidOperationException("Le programme d'installation ne contient pas " + resourceName + ".");
        }

        using FileStream target = File.Create(destination);
        source.CopyTo(target);
    }

    private static bool EnsureAppIsClosed()
    {
        if (Process.GetProcessesByName("NASConnector").Length == 0)
        {
            return true;
        }

        MessageBox.Show(
            "Fermez NAS Connector, puis relancez cette opération.",
            AppName,
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
        return false;
    }

    private static string? ReadInstalledVersion()
    {
        foreach (string path in new[] { UninstallRegistryPath, AppRegistryPath })
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
            string? value = key?.GetValue("DisplayVersion") as string ?? key?.GetValue("InstalledVersion") as string;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static string InstallDirectory()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(UninstallRegistryPath);
        string? recorded = key?.GetValue("InstallLocation") as string;
        if (!string.IsNullOrWhiteSpace(recorded))
        {
            return recorded;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    }

    private static string StartMenuDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            AppName);
    }

    private static string StartMenuShortcutPath() => Path.Combine(StartMenuDirectory(), AppName + ".lnk");

    private static string UninstallShortcutPath() => Path.Combine(StartMenuDirectory(), "Désinstaller " + AppName + ".lnk");

    private static string DesktopShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), AppName + ".lnk");
    }

    private static void TryDelete(string path)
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
            // Un raccourci occupé ne bloque pas le reste de la désinstallation.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
            {
                Directory.Delete(path);
            }
        }
        catch
        {
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existingFileName, string? newFileName, int flags);
}
