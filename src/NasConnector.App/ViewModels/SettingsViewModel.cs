using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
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
    private string? _currentThemeApplied;
    private bool _startWithWindows;
    private bool _minimizeToTrayOnClose;
    private bool _showNotifications = true;
    private bool _showDriveCapacityInfo = true;
    private bool _autoInstallUpdates;
    private int _networkTimeoutMs = 1500;
    private string _statusMessage = string.Empty;
    private string _updateStatus = "Aucune vérification n'a été lancée.";
    private bool _isDownloadingUpdate;
    private int _downloadProgressPercent;
    private readonly IUpdateCatalog _updateCatalog;
    private readonly IUpdateInstaller _updateInstaller;
    private bool _isLoadingSettings;

    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value) || !string.Equals(_currentThemeApplied, value, StringComparison.OrdinalIgnoreCase))
            {
                _currentThemeApplied = value;
                ThemeManager.Instance.ApplyTheme(value);
            }
        }
    }

    // Ces cases a cocher s'enregistrent toute seules des qu'on les change, comme le
    // bouton clair/sombre le fait deja ailleurs : sans ca, cocher une case sans cliquer
    // ensuite sur le bouton Enregistrer ne faisait jamais rien (bug deja rencontre avec
    // l'option Rester pres de l'horloge).
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (SetProperty(ref _startWithWindows, value) && !_isLoadingSettings)
            {
                _ = SaveQuietlyAsync();
            }
        }
    }

    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set
        {
            if (SetProperty(ref _minimizeToTrayOnClose, value) && !_isLoadingSettings)
            {
                _ = SaveQuietlyAsync();
            }
        }
    }

    public bool ShowNotifications
    {
        get => _showNotifications;
        set
        {
            if (SetProperty(ref _showNotifications, value) && !_isLoadingSettings)
            {
                _ = SaveQuietlyAsync();
            }
        }
    }

    public bool ShowDriveCapacityInfo
    {
        get => _showDriveCapacityInfo;
        set
        {
            if (SetProperty(ref _showDriveCapacityInfo, value) && !_isLoadingSettings)
            {
                _ = SaveQuietlyAsync();
            }
        }
    }

    /// <summary>
    /// Si vrai, le .msi deja telecharge en arriere-plan s'installe tout seul, sans
    /// confirmation, au prochain demarrage ou a la fermeture de l'application.
    /// </summary>
    public bool AutoInstallUpdates
    {
        get => _autoInstallUpdates;
        set
        {
            if (SetProperty(ref _autoInstallUpdates, value) && !_isLoadingSettings)
            {
                _ = SaveQuietlyAsync();
            }
        }
    }

    public int NetworkTimeoutMs
    {
        get => _networkTimeoutMs;
        set => SetProperty(ref _networkTimeoutMs, value);
    }

    public string UpdateStatus
    {
        get => _updateStatus;
        set => SetProperty(ref _updateStatus, value);
    }

    /// <summary>Vrai pendant le téléchargement d'un .msi de mise à jour, pour afficher la jauge.</summary>
    public bool IsDownloadingUpdate
    {
        get => _isDownloadingUpdate;
        set => SetProperty(ref _isDownloadingUpdate, value);
    }

    /// <summary>Avancement (0-100) du téléchargement en cours du .msi de mise à jour.</summary>
    public int DownloadProgressPercent
    {
        get => _downloadProgressPercent;
        set => SetProperty(ref _downloadProgressPercent, value);
    }

    public string CurrentVersion => AppVersionInfo.Display;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ObservableCollection<BackupFile> AvailableBackups { get; } = new();
    public event Action? ProfilesRestored;

    private bool _isUpdateHistoryVisible;
    public bool IsUpdateHistoryVisible
    {
        get => _isUpdateHistoryVisible;
        set => SetProperty(ref _isUpdateHistoryVisible, value);
    }

    public ObservableCollection<ReleaseHistoryEntry> UpdateHistory { get; } = new();

    public AsyncRelayCommand SaveSettingsCommand { get; }
    public AsyncRelayCommand CreateBackupCommand { get; }
    public AsyncRelayCommand<string> RestoreBackupCommand { get; }
    public AsyncRelayCommand CheckMigrationCommand { get; }
    public AsyncRelayCommand CheckForUpdatesCommand { get; }
    public AsyncRelayCommand ExportSettingsCommand { get; }
    public AsyncRelayCommand ImportSettingsCommand { get; }
    public AsyncRelayCommand ShowUpdateHistoryCommand { get; }

    public event Action? RequestMigrationDialog;
    public event Action? SettingsSaved;

    public SettingsViewModel(
        IProfileRepository profileRepository,
        IMigrationService migrationService,
        IUpdateCatalog updateCatalog,
        IUpdateInstaller updateInstaller,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _migrationService = migrationService;
        _updateCatalog = updateCatalog;
        _updateInstaller = updateInstaller;
        _logger = logger;

        SaveSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync);
        RestoreBackupCommand = new AsyncRelayCommand<string>(RestoreBackupAsync);
        CheckMigrationCommand = new AsyncRelayCommand(CheckMigrationAsync);
        CheckForUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync);
        ExportSettingsCommand = new AsyncRelayCommand(ExportSettingsAsync);
        ImportSettingsCommand = new AsyncRelayCommand(ImportSettingsAsync);
        ShowUpdateHistoryCommand = new AsyncRelayCommand(ShowUpdateHistoryAsync);
    }

    /// <summary>
    /// Affiche (ou masque, en bascule) l'historique des mises a jour publiees. Interroge le
    /// catalogue a chaque ouverture : la liste n'est jamais mise en cache sur le disque.
    /// </summary>
    private async Task ShowUpdateHistoryAsync()
    {
        if (IsUpdateHistoryVisible)
        {
            IsUpdateHistoryVisible = false;
            return;
        }

        List<ReleaseHistoryEntry> releases = await _updateCatalog.ListRecentReleasesAsync(UpdateSource.Repository);
        UpdateHistory.Clear();
        foreach (ReleaseHistoryEntry release in releases)
        {
            UpdateHistory.Add(release);
        }

        IsUpdateHistoryVisible = true;
    }

    private static readonly JsonSerializerOptions SettingsJsonOptions = new() { WriteIndented = true };

    /// <summary>
    /// Exporte les preferences (theme, reseau, options d'affichage...) dans un fichier JSON,
    /// pour les transferer sur un autre PC. N'exporte jamais les chemins locaux lies a une
    /// mise a jour en cache : ils n'ont aucun sens sur une autre machine.
    /// </summary>
    private async Task ExportSettingsAsync()
    {
        var sfd = new SaveFileDialog
        {
            Filter = "Paramètres NAS Connector (*.nasconnectorsettings)|*.nasconnectorsettings|Fichier JSON (*.json)|*.json",
            FileName = "NASConnector-Parametres.nasconnectorsettings"
        };

        if (sfd.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var exported = new AppSettings
            {
                Theme = SelectedTheme,
                StartWithWindows = StartWithWindows,
                MinimizeToTrayOnClose = MinimizeToTrayOnClose,
                ShowNotifications = ShowNotifications,
                ShowDriveCapacityInfo = ShowDriveCapacityInfo,
                AutoInstallUpdates = AutoInstallUpdates,
                NetworkTimeoutMs = NetworkTimeoutMs
            };

            string json = JsonSerializer.Serialize(exported, SettingsJsonOptions);
            await File.WriteAllTextAsync(sfd.FileName, json);
            AppDialog.Show("Paramètres exportés avec succès.", "Export réussi", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Erreur lors de l'export : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ImportSettingsAsync()
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Paramètres NAS Connector (*.nasconnectorsettings;*.json)|*.nasconnectorsettings;*.json|Tous les fichiers (*.*)|*.*"
        };

        if (ofd.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string json = await File.ReadAllTextAsync(ofd.FileName);
            var imported = JsonSerializer.Deserialize<AppSettings>(json, SettingsJsonOptions);
            if (imported == null)
            {
                throw new InvalidDataException("Fichier de paramètres invalide.");
            }

            var confirm = AppDialog.Show(
                "Remplacer vos paramètres actuels par ceux de ce fichier ?",
                "Confirmer l'import",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            SelectedTheme = imported.Theme;
            StartWithWindows = imported.StartWithWindows;
            MinimizeToTrayOnClose = imported.MinimizeToTrayOnClose;
            ShowNotifications = imported.ShowNotifications;
            ShowDriveCapacityInfo = imported.ShowDriveCapacityInfo;
            AutoInstallUpdates = imported.AutoInstallUpdates;
            NetworkTimeoutMs = imported.NetworkTimeoutMs;
            await PersistAsync(announce: false);

            AppDialog.Show("Paramètres importés avec succès.", "Import réussi", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Impossible d'importer les paramètres : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public async Task InitializeAsync()
    {
        _settings = await _profileRepository.LoadSettingsAsync();

        // _isLoadingSettings empeche les setters ci-dessous de declencher une sauvegarde
        // prematuree : sans ca, le premier setter dont la valeur chargee differe du defaut
        // du champ ViewModel lancait un SaveQuietlyAsync() avant que les reglages suivants
        // de cette liste soient assignes, et ecrasait definitivement leurs valeurs
        // enregistrees par les defauts encore en place a cet instant.
        _isLoadingSettings = true;
        SelectedTheme = _settings.Theme;
        StartWithWindows = _settings.StartWithWindows;
        MinimizeToTrayOnClose = _settings.MinimizeToTrayOnClose;
        ShowNotifications = _settings.ShowNotifications;
        ShowDriveCapacityInfo = _settings.ShowDriveCapacityInfo;
        AutoInstallUpdates = _settings.AutoInstallUpdates;
        NetworkTimeoutMs = _settings.NetworkTimeoutMs;
        _isLoadingSettings = false;
        UpdateStatus = string.IsNullOrWhiteSpace(UpdateSource.Repository)
            ? "L'adresse de mise à jour sera intégrée plus tard. Aucune demande n'est envoyée."
            : string.Empty;

        RefreshBackupsList();
        await ShowPostUpdateNoticeIfAnyAsync();

        if (_profileRepository.SettingsLoadFailed)
        {
            StatusMessage = "Paramètres locaux illisibles. Aucune modification n'a été enregistrée.";
            AppDialog.Show(
                "Les paramètres locaux n'ont pas pu être lus. Vos fichiers n'ont pas été modifiés. Restaurez une sauvegarde ou contactez le support avant d'enregistrer.",
                "Paramètres illisibles",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void RefreshBackupsList()
    {
        AvailableBackups.Clear();
        foreach (var b in _profileRepository.GetAvailableBackups())
        {
            AvailableBackups.Add(new BackupFile(b));
        }
    }

    public Task SaveQuietlyAsync() => PersistAsync(announce: false);

    private Task SaveSettingsAsync() => PersistAsync(announce: true);

    private async Task PersistAsync(bool announce)
    {
        _settings.Theme = SelectedTheme;
        _settings.StartWithWindows = StartWithWindows;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayOnClose;
        _settings.ShowNotifications = ShowNotifications;
        NetworkTimeoutMs = NetworkTimeoutPolicy.Clamp(NetworkTimeoutMs);
        _settings.ShowDriveCapacityInfo = ShowDriveCapacityInfo;
        _settings.AutoInstallUpdates = AutoInstallUpdates;
        _settings.NetworkTimeoutMs = NetworkTimeoutMs;
        _settings.UpdateRepository = string.Empty;

        try
        {
            await _profileRepository.SaveSettingsAsync(_settings);
        }
        catch (LocalStoreWriteBlockedException ex)
        {
            StatusMessage = ex.Message;
            if (announce)
            {
                AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return;
        }

        UpdateWindowsStartup(StartWithWindows);
        SettingsSaved?.Invoke();
        if (announce)
        {
            StatusMessage = "Paramètres enregistrés avec succès.";
            ToastService.Instance.Show("Paramètres enregistrés avec succès.");
        }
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
                AppDialog.Show($"Sauvegarde créée avec succès dans :\n{backupPath}", "Sauvegarde réussie", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Erreur création sauvegarde : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RestoreBackupAsync(string? backupPath)
    {
        if (string.IsNullOrWhiteSpace(backupPath)) return;

        var confirm = AppDialog.Show(
            $"Voulez-vous restaurer la configuration depuis cette archive ?\n\n{backupPath}\n\nCette opération remplacera les profils actuels.",
            "Confirmer la restauration",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await _profileRepository.RestoreBackupAsync(backupPath);
            ProfilesRestored?.Invoke();
            AppDialog.Show("Configuration restaurée avec succès.", "Succès", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Erreur lors de la restauration : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Verifie en arriere-plan, appelee au demarrage et a chaque fermeture de l'application
    /// (reduction dans la zone de notification). Si une MAJ deja en cache est prete et que
    /// l'installation automatique est autorisee, elle s'installe immediatement (l'appelant
    /// est alors ferme puis relance via RestartForUpdateRequested). Sinon, une nouvelle MAJ
    /// detectee est simplement telechargee et mise en cache pour la prochaine occasion.
    /// </summary>
    public async Task CheckForUpdatesQuietlyAsync()
    {
        if (await TryLaunchPendingUpdateAsync())
        {
            return;
        }

        if (_updateInstaller.IsSupported)
        {
            var update = await _updateInstaller.CheckAsync();
            if (update != null)
            {
                await _updateInstaller.DownloadAsync();
                UpdateStatus = $"Mise à jour {update.RemoteVersion} prête — sera appliquée au prochain démarrage.";
                return;
            }
        }

        // Velopack ne gere pas les installations MSI (ou n'a rien trouve) : on retombe sur
        // la verification texte via l'API de mise a jour, seule a fonctionner dans ce cas,
        // pour au moins signaler qu'une mise a jour existe au lieu de ne jamais rien dire.
        UpdateCheckResult textResult = await _updateCatalog.CheckAsync(UpdateSource.Repository, CurrentVersion);
        _logger.Info($"MAJ silencieuse : textResult contacte={textResult.ContactedServer} disponible={textResult.UpdateAvailable} distante={textResult.RemoteVersion}");
        if (textResult.UpdateAvailable && textResult.RemoteVersion != null && textResult.MsiDownloadUrl != null)
        {
            await StageUpdateIfNeededAsync(textResult.RemoteVersion, textResult.MsiDownloadUrl, textResult.ReleaseNotes, textResult.MsiSha256);
            UpdateStatus = AutoInstallUpdates
                ? $"Mise à jour {textResult.RemoteVersion} téléchargée — elle s'installera automatiquement à la fermeture ou au prochain démarrage."
                : $"Mise à jour {textResult.RemoteVersion} téléchargée — ouvrez « À propos » pour l'installer, ou activez l'installation automatique dans Paramètres.";
        }
    }

    /// <summary>
    /// Variante appelee juste avant une fermeture definitive de l'application (pas une simple
    /// reduction dans la zone de notification) : si une MAJ est prete et autorisee, elle
    /// s'installe silencieusement sans redemander la fermeture de la fenetre, puisque
    /// l'appelant est deja en train de fermer.
    /// </summary>
    public async Task InstallPendingUpdateOnExitAsync()
    {
        if (AutoInstallUpdates &&
            !string.IsNullOrWhiteSpace(_settings.PendingUpdateMsiPath) &&
            File.Exists(_settings.PendingUpdateMsiPath))
        {
            _logger.Info($"MAJ : installation automatique de {_settings.PendingUpdateVersion} a la fermeture de l'application.");
            string? version = _settings.PendingUpdateVersion;
            string? notes = _settings.PendingUpdateNotes;
            bool launched = await _updateCatalog.LaunchMsiInstallerAsync(_settings.PendingUpdateMsiPath);
            if (launched && version != null)
            {
                await MarkUpdateAsAppliedAsync(version, notes);
            }
            return;
        }

        UpdateCheckResult textResult = await _updateCatalog.CheckAsync(UpdateSource.Repository, CurrentVersion);
        if (textResult.UpdateAvailable && textResult.RemoteVersion != null && textResult.MsiDownloadUrl != null)
        {
            await StageUpdateIfNeededAsync(textResult.RemoteVersion, textResult.MsiDownloadUrl, textResult.ReleaseNotes, textResult.MsiSha256);
        }
    }

    private async Task<bool> TryLaunchPendingUpdateAsync()
    {
        if (!AutoInstallUpdates ||
            string.IsNullOrWhiteSpace(_settings.PendingUpdateMsiPath) ||
            !File.Exists(_settings.PendingUpdateMsiPath))
        {
            return false;
        }

        _logger.Info($"MAJ : installation automatique de {_settings.PendingUpdateVersion} en attente, au demarrage.");
        UpdateStatus = $"Installation de la mise à jour {_settings.PendingUpdateVersion} en cours, l'application va se fermer...";
        string? version = _settings.PendingUpdateVersion;
        string? notes = _settings.PendingUpdateNotes;
        bool launched = await _updateCatalog.LaunchMsiInstallerAsync(_settings.PendingUpdateMsiPath);
        if (!launched)
        {
            return false;
        }

        if (version != null)
        {
            await MarkUpdateAsAppliedAsync(version, notes);
        }

        RestartForUpdateRequested?.Invoke();
        return true;
    }

    private async Task StageUpdateIfNeededAsync(string remoteVersion, string msiDownloadUrl, string? releaseNotes = null, string? expectedSha256 = null)
    {
        if (string.Equals(_settings.PendingUpdateVersion, remoteVersion, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(_settings.PendingUpdateMsiPath) &&
            File.Exists(_settings.PendingUpdateMsiPath))
        {
            return;
        }

        string? localPath = await DownloadWithProgressAsync(msiDownloadUrl, expectedSha256);
        if (localPath == null)
        {
            return;
        }

        _settings.PendingUpdateVersion = remoteVersion;
        _settings.PendingUpdateMsiPath = localPath;
        _settings.PendingUpdateNotes = releaseNotes;
        await _profileRepository.SaveSettingsAsync(_settings);
        _logger.Info($"MAJ : .msi {remoteVersion} mis en cache localement, pret a etre installe.");
    }

    /// <summary>
    /// Telecharge le .msi en pilotant IsDownloadingUpdate / DownloadProgressPercent et
    /// UpdateStatus, pour que l'utilisateur voie un pourcentage au lieu d'un simple
    /// "Téléchargement" fige qui ne dit pas si ça avance.
    /// </summary>
    private async Task<string?> DownloadWithProgressAsync(string msiDownloadUrl, string? expectedSha256 = null)
    {
        IsDownloadingUpdate = true;
        DownloadProgressPercent = 0;
        try
        {
            var progress = new Progress<int>(p =>
            {
                DownloadProgressPercent = p;
                UpdateStatus = $"Téléchargement de la mise à jour… {p}%";
            });
            return await _updateCatalog.DownloadMsiUpdateAsync(msiDownloadUrl, progress, expectedSha256);
        }
        finally
        {
            IsDownloadingUpdate = false;
        }
    }

    /// <summary>
    /// Juste apres le demarrage : si la version actuelle correspond a une mise a jour dont
    /// l'installation venait d'etre lancee avant un redemarrage, affiche une fois le message
    /// de confirmation avec les nouveautes, puis oublie cette information.
    /// </summary>
    private async Task ShowPostUpdateNoticeIfAnyAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.AppliedUpdateVersion))
        {
            return;
        }

        string appliedVersion = _settings.AppliedUpdateVersion;
        string? notes = _settings.AppliedUpdateNotes;
        _settings.AppliedUpdateVersion = null;
        _settings.AppliedUpdateNotes = null;
        await _profileRepository.SaveSettingsAsync(_settings);

        bool matchesCurrentVersion =
            string.Equals(appliedVersion.TrimStart('v', 'V'), CurrentVersion.TrimStart('v', 'V'), StringComparison.OrdinalIgnoreCase);
        if (!matchesCurrentVersion)
        {
            // La mise a jour n'a probablement pas pu s'installer (ex: .msi corrompu) : on ne
            // ment pas a l'utilisateur en disant qu'elle a reussi, et on le dit explicitement
            // si le script d'installation a laisse un code d'erreur.
            string flagPath = Path.Combine(Path.GetTempPath(), "NASConnector-Update-failed.flag");
            if (File.Exists(flagPath))
            {
                string exitCode = (await File.ReadAllTextAsync(flagPath)).Trim();
                File.Delete(flagPath);
                _logger.Error($"MAJ : l'installation silencieuse de {appliedVersion} a echoue (code {exitCode}).");
                AppDialog.Show(
                    $"La mise à jour {appliedVersion} a échoué (code {exitCode}). Vous utilisez toujours la version actuelle ({CurrentVersion}). Réessayez plus tard, ou téléchargez-la depuis la page des téléchargements.",
                    "Mise à jour échouée",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            return;
        }

        string message = $"NAS Gestionnaire a été mis à jour vers la version {appliedVersion}.";
        if (!string.IsNullOrWhiteSpace(notes))
        {
            message += $"\n\nNouveautés :\n{notes}";
        }

        AppDialog.Show(message, "Mise à jour effectuée", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>
    /// Transfere la mise a jour en cache vers "appliquee", pour que ShowPostUpdateNoticeIfAnyAsync
    /// puisse confirmer le succes au prochain demarrage, juste avant de lancer l'installation
    /// qui va fermer puis relancer l'application.
    /// </summary>
    private async Task MarkUpdateAsAppliedAsync(string version, string? notes)
    {
        _settings.AppliedUpdateVersion = version;
        _settings.AppliedUpdateNotes = notes;
        _settings.PendingUpdateVersion = null;
        _settings.PendingUpdateMsiPath = null;
        _settings.PendingUpdateNotes = null;
        await _profileRepository.SaveSettingsAsync(_settings);
    }

    private async Task CheckForUpdatesAsync()
    {
        UpdateStatus = "Vérification…";

        UpdateCheckResult textResult = await _updateCatalog.CheckAsync(UpdateSource.Repository, CurrentVersion);

        if (textResult.ContactedServer && !textResult.UpdateAvailable && textResult.RemoteVersion != null)
        {
            if (Version.TryParse(CurrentVersion.TrimStart('v', 'V'), out var local) &&
                Version.TryParse(textResult.RemoteVersion.TrimStart('v', 'V'), out var remote) &&
                local > remote)
            {
                UpdateStatus = $"Vous êtes à jour (version {CurrentVersion}, en avance sur la version publiée {textResult.RemoteVersion}).";
                return;
            }
        }

        if (!_updateInstaller.IsSupported)
        {
            UpdateStatus = textResult.Message;
            return;
        }

        var update = await _updateInstaller.CheckAsync();
        if (update == null)
        {
            if (textResult.UpdateAvailable && textResult.RemoteVersion != null && textResult.MsiDownloadUrl != null)
            {
                await OfferMsiSelfUpdateAsync(textResult.RemoteVersion, textResult.MsiDownloadUrl, textResult.ReleaseNotes, textResult.MsiSha256);
                return;
            }

            UpdateStatus = textResult.UpdateAvailable && textResult.RemoteVersion != null
                ? $"Mise à jour {textResult.RemoteVersion} disponible, mais l'installation automatique n'est pas possible pour cette installation. Téléchargez-la depuis la page des téléchargements."
                : "Vous êtes à jour.";
            return;
        }

        var confirm = AppDialog.Show(
            $"Mise à jour {update.RemoteVersion} disponible. Installer maintenant ?\n\nL'application se relancera automatiquement.",
            "Mise à jour disponible",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (confirm != MessageBoxResult.Yes)
        {
            UpdateStatus = $"Mise à jour {update.RemoteVersion} disponible — installation reportée.";
            return;
        }

        UpdateStatus = "Téléchargement…";
        await _updateInstaller.DownloadAsync(new Progress<int>(p => UpdateStatus = $"Téléchargement… {p}%"));
        _updateInstaller.ApplyAndRestart();
    }

    public event Action? RestartForUpdateRequested;

    private async Task OfferMsiSelfUpdateAsync(string remoteVersion, string msiDownloadUrl, string? releaseNotes = null, string? expectedSha256 = null)
    {
        _logger.Info($"MAJ : proposition d'auto-installation pour la version {remoteVersion}.");
        var confirm = AppDialog.Show(
            $"Mise à jour {remoteVersion} disponible. La telecharger et l'installer maintenant ?\n\nL'application va se fermer puis se relancer automatiquement.",
            "Mise à jour disponible",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (confirm != MessageBoxResult.Yes)
        {
            _logger.Info("MAJ : installation automatique reportee par l'utilisateur.");
            UpdateStatus = $"Mise à jour {remoteVersion} disponible — installation reportée.";
            return;
        }

        _logger.Info("MAJ : telechargement (ou reutilisation du cache) du .msi accepte par l'utilisateur, demarrage.");

        // Reutilise le .msi deja mis en cache par la verification en arriere-plan s'il
        // correspond a la meme version, pour eviter un second telechargement inutile.
        string? msiPath = string.Equals(_settings.PendingUpdateVersion, remoteVersion, StringComparison.OrdinalIgnoreCase) &&
                           !string.IsNullOrWhiteSpace(_settings.PendingUpdateMsiPath) &&
                           File.Exists(_settings.PendingUpdateMsiPath)
            ? _settings.PendingUpdateMsiPath
            : await DownloadWithProgressAsync(msiDownloadUrl, expectedSha256);

        if (msiPath == null)
        {
            _logger.Error("MAJ : echec du telechargement du .msi.");
            UpdateStatus = "Le telechargement de la mise a jour a echoue. Reessayez plus tard ou telechargez-la depuis la page des telechargements.";
            return;
        }

        _settings.PendingUpdateVersion = remoteVersion;
        _settings.PendingUpdateMsiPath = msiPath;
        _settings.PendingUpdateNotes = releaseNotes;
        await _profileRepository.SaveSettingsAsync(_settings);

        bool ok = await _updateCatalog.LaunchMsiInstallerAsync(msiPath);
        if (!ok)
        {
            _logger.Error("MAJ : echec du lancement du script d'auto-installation.");
            UpdateStatus = "Le lancement de la mise a jour a echoue. Reessayez plus tard ou telechargez-la depuis la page des telechargements.";
            return;
        }

        await MarkUpdateAsAppliedAsync(remoteVersion, releaseNotes);
        _logger.Info("MAJ : script d'auto-installation lance avec succes, fermeture de l'application en cours.");
        UpdateStatus = "Installation en cours, l'application va se fermer...";
        RestartForUpdateRequested?.Invoke();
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
            AppDialog.Show("Aucune ancienne configuration de la Suite NAS n'a été détectée dans %LOCALAPPDATA%\\NAS-Connecteur.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}

public sealed class BackupFile
{
    public BackupFile(string fullPath)
    {
        FullPath = fullPath;
        Name = System.IO.Path.GetFileName(fullPath);
    }

    public string FullPath { get; }
    public string Name { get; }
}

