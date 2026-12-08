using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using NasConnector.App;
using NasConnector.Core.Services;

namespace NasConnector.App.ViewModels;

public class AboutViewModel : ViewModelBase
{
    private readonly ILoggerService _logger;

    public string AppName => "NAS Gestionnaire";
    public string AppVersion => AppVersionInfo.DisplayWithBetaTag;
    public string RuntimeInfo => RuntimeInformation.FrameworkDescription;
    public string OsInfo => DescribeWindows();
    public string ProcessArchitecture => RuntimeInformation.ProcessArchitecture == Architecture.X64
        ? "Processeur : 64 bits"
        : RuntimeInformation.ProcessArchitecture == Architecture.Arm64
            ? "Processeur : ARM 64 bits"
            : $"Processeur : {RuntimeInformation.ProcessArchitecture}";
    public string Copyright => "© 2026 — NAS Connector Project. Tous droits réservés.";
    public string Description => "Application de bureau Windows pour la gestion et le montage sécurisé de lecteurs réseau NAS SMB/CIFS.";
    public string AcademicNotice => "Projet réalisé pour un besoin pédagogique, par un étudiant.";
    public string DevelopmentNotice => "Développé avec l'aide d'une intelligence artificielle (Claude Code), à partir d'un prototype initial en script PowerShell (.ps1), repris et structuré pour devenir une véritable application Windows (WPF / .NET).";

    public RelayCommand OpenLogFileCommand { get; }
    public RelayCommand CopySystemInfoCommand { get; }

    public AboutViewModel(ILoggerService logger)
    {
        _logger = logger;

        OpenLogFileCommand = new RelayCommand(OpenLogFile);
        CopySystemInfoCommand = new RelayCommand(CopySystemInfo);
    }

    private static string DescribeWindows()
    {
        int build = 0;
        string display = string.Empty;
        string edition = string.Empty;
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key?.GetValue("CurrentBuild") is string buildText)
            {
                int.TryParse(buildText, out build);
            }

            display = key?.GetValue("DisplayVersion") as string ?? string.Empty;
            edition = key?.GetValue("EditionID") as string ?? string.Empty;
        }
        catch
        {
            return RuntimeInformation.OSDescription;
        }

        string family = build >= 22000 ? "Windows 11" : build > 0 ? "Windows 10" : "Windows";
        string editionName = edition switch
        {
            "Professional" => "Professionnel",
            "Core" => "Famille",
            "CoreSingleLanguage" => "Famille",
            "Enterprise" => "Entreprise",
            "Education" => "Éducation",
            "ProfessionalWorkstation" => "Professionnel",
            _ => string.Empty
        };
        string version = string.IsNullOrWhiteSpace(display) ? string.Empty : " " + display;
        string kind = string.IsNullOrWhiteSpace(editionName) ? string.Empty : " " + editionName;
        return build > 0 ? $"{family}{kind}{version} — build {build}" : family;
    }

    private void OpenLogFile()
    {
        try
        {
            string path = _logger.GetLogFilePath();
            if (File.Exists(path))
            {
                Process.Start("notepad.exe", $"\"{path}\"");
            }
            else
            {
                AppDialog.Show("Le fichier journal n'a pas encore été créé sur le disque.", "Journal", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Impossible d'ouvrir le journal : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CopySystemInfo()
    {
        try
        {
            var info = $"Application : {AppName} v{AppVersion}\n" +
                       $"Framework   : {RuntimeInfo}\n" +
                       $"Système OS  : {OsInfo}\n" +
                       $"Architecture: {ProcessArchitecture}\n" +
                       $"Journal     : {_logger.GetLogFilePath()}";
            Clipboard.SetText(info);
            AppDialog.Show("Les informations système ont été copiées dans le presse-papiers.", "Copié", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch { }
    }
}

