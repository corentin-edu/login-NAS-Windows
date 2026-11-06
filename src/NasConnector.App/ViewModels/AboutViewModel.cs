using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using NasConnector.App;
using NasConnector.Core.Services;

namespace NasConnector.App.ViewModels;

public class AboutViewModel : ViewModelBase
{
    private readonly ILoggerService _logger;

    public string AppName => "NAS Connector";
    public string AppVersion => AppVersionInfo.Display;
    public string RuntimeInfo => RuntimeInformation.FrameworkDescription;
    public string OsInfo => $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})";
    public string ProcessArchitecture => RuntimeInformation.ProcessArchitecture.ToString();
    public string Copyright => "© 2026 — NAS Connector Project. Tous droits réservés.";
    public string Description => "Application de bureau Windows pour la gestion et le montage sécurisé de lecteurs réseau NAS SMB/CIFS.";
    public string AcademicNotice => "Projet conçu initialement dans un cadre académique BTS SIO / Écoles supérieures, refondu en application professionnelle C#/.NET 10 LTS native.";

    public RelayCommand OpenLogFileCommand { get; }
    public RelayCommand CopySystemInfoCommand { get; }

    public AboutViewModel(ILoggerService logger)
    {
        _logger = logger;

        OpenLogFileCommand = new RelayCommand(OpenLogFile);
        CopySystemInfoCommand = new RelayCommand(CopySystemInfo);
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
                MessageBox.Show("Le fichier journal n'a pas encore été créé sur le disque.", "Journal", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Impossible d'ouvrir le journal : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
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
            MessageBox.Show("Les informations système ont été copiées dans le presse-papiers.", "Copié", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch { }
    }
}

