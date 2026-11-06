using System.Collections.ObjectModel;
using System.Windows;
using Microsoft.Win32;
using NasConnector.App;
using NasConnector.App.Services;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.App.ViewModels;

public class SettingsViewModel : ViewModelBase
{
    private readonly IProfileRepository _profileRepository;
    private readonly IMigrationService _migrationService;
    private readonly ILoggerService _logger;

    private AppSettings _settings = new();
    private string _selectedTheme = "System";
    private bool _startWithWindows;
    private bool _minimizeToTrayOnClose;
    private bool _showNotifications = true;
    private bool _showDriveCapacityInfo = true;
    private int _networkTimeoutMs = 1500;
    private string _statusMessage = string.Empty;
    private string _updateRepository = string.Empty;
    private string _updateStatus = "Aucune vérification n'a été lancée.";
    private readonly IUpdateCatalog _updateCatalog;

    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value))
            {
                ThemeManager.Instance.ApplyTheme(value);
            }
        }
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set => SetProperty(ref _startWithWindows, value);
    }

    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set => SetProperty(ref _minimizeToTrayOnClose, value);
    }

    public bool ShowNotifications
    {
        get => _showNotifications;
        set => SetProperty(ref _showNotifications, value);
    }

    public bool ShowDriveCapacityInfo
    {
        get => _showDriveCapacityInfo;
        set => SetProperty(ref _showDriveCapacityInfo, value);
    }

    public int NetworkTimeoutMs
    {
        get => _networkTimeoutMs;
        set => SetProperty(ref _networkTimeoutMs, value);
    }

    public string UpdateRepository
    {
        get => _updateRepository;
        set => SetProperty(ref _updateRepository, value);
    }

    public string UpdateStatus
    {
        get => _updateStatus;
        set => SetProperty(ref _updateStatus, value);
    }

    public string CurrentVersion => AppVersionInfo.Display;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ObservableCollection<string> AvailableBackups { get; } = new();

    public AsyncRelayCommand SaveSettingsCommand { get; }
    public AsyncRelayCommand CreateBackupCommand { get; }
    public AsyncRelayCommand<string> RestoreBackupCommand { get; }
    public AsyncRelayCommand CheckMigrationCommand { get; }
    public AsyncRelayCommand CheckForUpdatesCommand { get; }

    public event Action? RequestMigrationDialog;
    public event Action? SettingsSaved;

    public SettingsViewModel(
        IProfileRepository profileRepository,
        IMigrationService migrationService,
        IUpdateCatalog updateCatalog,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _migrationService = migrationService;
        _updateCatalog = updateCatalog;
        _logger = logger;

        SaveSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync);
        RestoreBackupCommand = new AsyncRelayCommand<string>(RestoreBackupAsync);
        CheckMigrationCommand = new AsyncRelayCommand(CheckMigrationAsync);
        CheckForUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync);
    }

    public async Task InitializeAsync()
    {
        _settings = await _profileRepository.LoadSettingsAsync();

        SelectedTheme = _settings.Theme;
        StartWithWindows = _settings.StartWithWindows;
        MinimizeToTrayOnClose = _settings.MinimizeToTrayOnClose;
        ShowNotifications = _settings.ShowNotifications;
        ShowDriveCapacityInfo = _settings.ShowDriveCapacityInfo;
        NetworkTimeoutMs = _settings.NetworkTimeoutMs;
        UpdateRepository = _settings.UpdateRepository ?? string.Empty;

        RefreshBackupsList();
    }

    private void RefreshBackupsList()
    {
        AvailableBackups.Clear();
        foreach (var b in _profileRepository.GetAvailableBackups())
        {
            AvailableBackups.Add(b);
        }
    }

    private async Task SaveSettingsAsync()
    {
        _settings.Theme = SelectedTheme;
        _settings.StartWithWindows = StartWithWindows;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayOnClose;
        _settings.ShowNotifications = ShowNotifications;
        NetworkTimeoutMs = NetworkTimeoutPolicy.Clamp(NetworkTimeoutMs);
        _settings.ShowDriveCapacityInfo = ShowDriveCapacityInfo;
        _settings.NetworkTimeoutMs = NetworkTimeoutMs;
        _settings.UpdateRepository = UpdateRepository?.Trim() ?? string.Empty;

        await _profileRepository.SaveSettingsAsync(_settings);
        UpdateWindowsStartup(StartWithWindows);

        StatusMessage = "Paramètres enregistrés avec succès.";
        SettingsSaved?.Invoke();
        MessageBox.Show("Paramètres enregistrés avec succès.", "Succès", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static void UpdateWindowsStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key != null)
            {
                if (enable)
                {
                    string exePath = Environment.ProcessPath ?? string.Empty;
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        key.SetValue("NASConnector", $"\"{exePath}\" --minimized");
                    }
                }
                else
                {
                    key.DeleteValue("NASConnector", throwOnMissingValue: false);
                }
            }
        }
        catch
        {
        }
    }

    private async Task CreateBackupAsync()
    {
        try
        {
            string backupPath = await _profileRepository.CreateBackupAsync();
            RefreshBackupsList();
            if (!string.IsNullOrEmpty(backupPath))
            {
                MessageBox.Show($"Sauvegarde créée avec succès dans :\n{backupPath}", "Sauvegarde réussie", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erreur création sauvegarde : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RestoreBackupAsync(string? backupPath)
    {
        if (string.IsNullOrWhiteSpace(backupPath)) return;

        var confirm = MessageBox.Show(
            $"Voulez-vous restaurer la configuration depuis cette archive ?\n\n{backupPath}\n\nCette opération remplacera les profils actuels.",
            "Confirmer la restauration",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await _profileRepository.RestoreBackupAsync(backupPath);
            MessageBox.Show("Configuration restaurée avec succès.", "Succès", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erreur lors de la restauration : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        UpdateStatus = "Vérification…";
        UpdateCheckResult result = await _updateCatalog.CheckAsync(UpdateRepository, CurrentVersion);
        UpdateStatus = result.Message;
    }

    private async Task CheckMigrationAsync()
    {
        var inspection = await _migrationService.InspectLegacyConfigurationAsync();
        if (inspection.LegacyConfigDetected && inspection.ConvertedProfiles.Count > 0)
        {
            RequestMigrationDialog?.Invoke();
        }
        else
        {
            MessageBox.Show("Aucune ancienne configuration de la Suite NAS n'a été détectée dans %LOCALAPPDATA%\\NAS-Connecteur.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}

