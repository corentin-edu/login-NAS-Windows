using System.Diagnostics;
using System.Windows;
using NasConnector.Core.Models;
using NasConnector.Core.Services;

namespace NasConnector.App.ViewModels;

public enum NavigationSection
{
    Dashboard,
    Profiles,
    Diagnostics,
    Shortcuts,
    Settings,
    Help,
    About
}

public class MainViewModel : ViewModelBase
{
    private readonly IProfileRepository _profileRepository;
    private readonly ISmbService _smbService;
    private readonly ICredentialVault _credentialVault;
    private readonly IMigrationService _migrationService;
    private readonly ILoggerService _logger;
    private readonly IUpdateInstaller _updateInstaller;

    private NavigationSection _currentSection = NavigationSection.Dashboard;
    private object? _currentView;
    private readonly ActiveSessionState _sessionState = new();
    private string _windowTitle = $"NAS Gestionnaire v{AppVersionInfo.DisplayWithBetaTag}";
    private bool _openExplorerAfterConnect;

    public DashboardViewModel DashboardVM { get; }
    public ProfilesViewModel ProfilesVM { get; }
    public DiagnosticsViewModel DiagnosticsVM { get; }
    public ShortcutsViewModel ShortcutsVM { get; }
    public SettingsViewModel SettingsVM { get; }
    public HelpViewModel HelpVM { get; }
    public AboutViewModel AboutVM { get; }

    public NavigationSection CurrentSection
    {
        get => _currentSection;
        set
        {
            if (SetProperty(ref _currentSection, value))
            {
                UpdateCurrentView();
            }
        }
    }

    public object? CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public string WindowTitle
    {
        get => _windowTitle;
        set => SetProperty(ref _windowTitle, value);
    }

    public ActiveSessionState SessionState => _sessionState;

    public RelayCommand<NavigationSection> NavigateCommand { get; }
    public RelayCommand RequestConnectCommand { get; }
    public AsyncRelayCommand RequestDisconnectCommand { get; }
    public RelayCommand OpenFoldersCommand { get; }
    public RelayCommand OpenActiveCommand { get; }
    public RelayCommand<NasProfile> OpenProfileCommand { get; }
    public RelayCommand AddNasCommand { get; }

    public bool IsDarkMode
    {
        get => string.Equals(SettingsVM.SelectedTheme, "Dark", StringComparison.OrdinalIgnoreCase)
            || (string.Equals(SettingsVM.SelectedTheme, "System", StringComparison.OrdinalIgnoreCase) && Services.ThemeManager.IsSystemInDarkMode());
        set
        {
            SettingsVM.SelectedTheme = value ? "Dark" : "Light";
            OnPropertyChanged();
            _ = SettingsVM.SaveQuietlyAsync();
        }
    }

    public event Action<ConnectDialogViewModel>? ShowConnectDialogRequested;
    public event Action<MigrationViewModel>? ShowMigrationDialogRequested;
    public event Action? TrayMenuUpdateRequested;
    public event Action<string, string>? UserNotificationRequested;
    public event Action? RestartForUpdateRequested;

    public MainViewModel(
        IProfileRepository profileRepository,
        ISmbService smbService,
        ICredentialVault credentialVault,
        IDriveCapacityService capacityService,
        INetworkDiagnosticService diagnosticService,
        IMigrationService migrationService,
        IUpdateCatalog updateCatalog,
        IUpdateInstaller updateInstaller,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _smbService = smbService;
        _credentialVault = credentialVault;
        _migrationService = migrationService;
        _logger = logger;
        _updateInstaller = updateInstaller;

        DashboardVM = new DashboardViewModel(profileRepository, smbService, capacityService, diagnosticService, logger);
        DashboardVM.BindSession(_sessionState);
        ProfilesVM = new ProfilesViewModel(profileRepository, diagnosticService, smbService, logger);
        DiagnosticsVM = new DiagnosticsViewModel(diagnosticService, profileRepository, logger);
        ShortcutsVM = new ShortcutsViewModel(profileRepository, logger);
        SettingsVM = new SettingsViewModel(profileRepository, migrationService, updateCatalog, updateInstaller, logger);
        HelpVM = new HelpViewModel();
        AboutVM = new AboutViewModel(logger);

        NavigateCommand = new RelayCommand<NavigationSection>(sec =>
        {
            if (CurrentSection == NavigationSection.Profiles && sec != NavigationSection.Profiles
                && !ProfilesVM.ConfirmDiscardChangesIfNeeded())
            {
                return;
            }

            CurrentSection = sec;
        });
        RequestConnectCommand = new RelayCommand(OpenConnectDialog, () => DashboardVM.HasProfile && !DashboardVM.IsConnected);
        RequestDisconnectCommand = new AsyncRelayCommand(ExecuteDisconnectAsync, () => DashboardVM.IsConnected);
        OpenFoldersCommand = new RelayCommand(OpenMountedFolders, () => DashboardVM.IsConnected);
        OpenActiveCommand = new RelayCommand(OpenActiveLocation);
        OpenProfileCommand = new RelayCommand<NasProfile>(profile =>
        {
            if (profile == null)
            {
                return;
            }

            DashboardVM.ActiveProfile = profile;
            ProfilesVM.SelectedProfile = profile;
            OpenActiveLocation();
        });
        AddNasCommand = new RelayCommand(() =>
        {
            CurrentSection = NavigationSection.Profiles;
            ProfilesVM.AddProfileCommand.Execute(null);
        });
        SettingsVM.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SettingsViewModel.SelectedTheme))
            {
                OnPropertyChanged(nameof(IsDarkMode));
            }
        };

        DashboardVM.DriveStateChanged += () =>
        {
            TrayMenuUpdateRequested?.Invoke();
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        };
        ProfilesVM.ProfileSaved += profile =>
        {
            OnProfileSaved(profile);
            _ = ShortcutsVM.EnsureDefaultsAsync();
        };
        SettingsVM.RequestMigrationDialog += OpenMigrationDialog;
        SettingsVM.RestartForUpdateRequested += () => RestartForUpdateRequested?.Invoke();
        SettingsVM.ProfilesRestored += () => _ = ReloadProfilesAfterRestoreAsync();
        SettingsVM.SettingsSaved += () => _ = DashboardVM.RefreshServerStatusAsync();

        UpdateCurrentView();
    }

    public async Task InitializeAsync(LaunchRequest? launch = null)
    {
        await SettingsVM.InitializeAsync();
        await ProfilesVM.LoadProfilesAsync();
        NasProfile? launched = null;
        if (launch != null)
        {
            launched = ProfilesVM.Profiles.FirstOrDefault(profile => profile.Id == launch.ProfileId);
            if (launched == null)
            {
                _logger.Warning($"Raccourci : profil {launch.ProfileId} introuvable, repli sur le profil par defaut.");
                launched = ProfilesVM.Profiles.FirstOrDefault(p => p.IsDefault) ?? ProfilesVM.Profiles.FirstOrDefault();
            }
        }

        await ShortcutsVM.LoadAsync();
        await ShortcutsVM.EnsureDefaultsAsync();
        await DashboardVM.InitializeAsync(launched ?? ProfilesVM.SelectedProfile);
        await DiagnosticsVM.InitializeAsync(DashboardVM.ActiveProfile?.ServerAddress);
        await SettingsVM.CheckForUpdatesQuietlyAsync();
        if (launched != null && launch != null)
        {
            ApplyLaunchAction(launch.Action, launched);
        }

        // Vérification de migration historique silencieuse au démarrage
        _ = CheckInitialMigrationNoticeAsync();
    }

    private void UpdateCurrentView()
    {
        CurrentView = CurrentSection switch
        {
            NavigationSection.Dashboard => DashboardVM,
            NavigationSection.Profiles => ProfilesVM,
            NavigationSection.Diagnostics => DiagnosticsVM,
            NavigationSection.Shortcuts => ShortcutsVM,
            NavigationSection.Settings => SettingsVM,
            NavigationSection.Help => HelpVM,
            NavigationSection.About => AboutVM,
            _ => DashboardVM
        };
    }

    public void HandleIpcLaunch(LaunchRequest launch)
    {
        _logger.Info($"IPC : action={launch.Action} profil={launch.ProfileId} recue d'une 2e instance, fenetre ramenee au premier plan.");
        if (System.Windows.Application.Current?.MainWindow is System.Windows.Window w)
        {
            w.Show();
            w.WindowState = System.Windows.WindowState.Normal;
            w.Activate();
        }
        NasProfile? profile = ProfilesVM.Profiles.FirstOrDefault(p => p.Id == launch.ProfileId)
            ?? ProfilesVM.Profiles.FirstOrDefault(p => p.IsDefault)
            ?? ProfilesVM.Profiles.FirstOrDefault();
        if (profile != null)
            ApplyLaunchAction(launch.Action, profile);
    }

    private void ApplyLaunchAction(string action, NasProfile profile)
    {
        DashboardVM.ActiveProfile = profile;
        if (string.Equals(action, "connect", StringComparison.OrdinalIgnoreCase))
        {
            OpenConnectDialog();
            return;
        }

        if (string.Equals(action, "disconnect", StringComparison.OrdinalIgnoreCase))
        {
            _ = ExecuteDisconnectAsync();
            return;
        }

        if (action.Equals("shares", StringComparison.OrdinalIgnoreCase) || action.Equals("folder", StringComparison.OrdinalIgnoreCase))
        {
            OpenSharesMarkedByProfile();
        }
    }

    private void OnProfileSaved(NasProfile updatedProfile)
    {
        if (updatedProfile.IsDefault || DashboardVM.ActiveProfile?.Id == updatedProfile.Id)
        {
            DashboardVM.ActiveProfile = updatedProfile;
            DiagnosticsVM.TargetServer = updatedProfile.ServerAddress;
        }
    }

    public void OpenMountedFolders()
    {
        bool anyMounted = DashboardVM.DriveCards.Any(card => card.IsMounted && !string.IsNullOrWhiteSpace(card.DriveLetter));
        if (!anyMounted)
        {
            return;
        }

        // "Ce PC" (tous les lecteurs reseau et locaux), pas un lecteur precis : on ne sait pas
        // lequel l'utilisateur veut voir, et ouvrir un lecteur au hasard etait la source du bug.
        OpenThisPc();
    }

    public void OpenActiveLocation()
    {
        if (DashboardVM.ActiveProfile == null)
        {
            CurrentSection = NavigationSection.Profiles;
            ProfilesVM.AddProfileCommand.Execute(null);
            return;
        }

        bool anyMounted = DashboardVM.DriveCards.Any(card => card.IsMounted && !string.IsNullOrWhiteSpace(card.DriveLetter));
        if (anyMounted)
        {
            OpenThisPc();
            return;
        }

        _openExplorerAfterConnect = false;
        OpenConnectDialog();
    }

    public void OpenThisPc()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:MyComputerFolder") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Warning($"Impossible d'ouvrir l'Explorateur : {ex.Message}");
        }
    }

    public void OpenConnectDialog()
    {
        if (DashboardVM.ActiveProfile == null)
        {
            _openExplorerAfterConnect = false;
            AppDialog.Show("Veuillez d'abord créer ou sélectionner un profil NAS dans la section Profils.", "Aucun profil", MessageBoxButton.OK, MessageBoxImage.Information);
            CurrentSection = NavigationSection.Profiles;
            return;
        }

        var dialogVm = new ConnectDialogViewModel(
            DashboardVM.ActiveProfile,
            _smbService,
            _credentialVault,
            _profileRepository,
            _logger);

        dialogVm.RequestClose += (success) =>
        {
            if (!success)
            {
                _openExplorerAfterConnect = false;
            }

            if (success && DashboardVM.ActiveProfile != null)
            {
                _sessionState.ProfileId = DashboardVM.ActiveProfile.Id;
                _sessionState.ProfileName = DashboardVM.ActiveProfile.Name;
                _sessionState.ConnectedServer = DashboardVM.ActiveProfile.ServerAddress;
                _sessionState.AuthenticatedUsername = dialogVm.Username;
                _sessionState.ConnectedAt = DateTime.Now;
                _sessionState.EffectiveDriveLetters.Clear();
                foreach (var pair in dialogVm.ConnectedDrives)
                {
                    _sessionState.EffectiveDriveLetters[pair.Key] = pair.Value;
                }

                _ = FinishSuccessfulConnectionAsync();
            }
        };

        ShowConnectDialogRequested?.Invoke(dialogVm);
    }

    /// <summary>
    /// Tente une reconnexion silencieuse au profil actif apres un reveil du PC (veille ou
    /// hibernation) : le partage reseau se demonte souvent pendant la veille. N'affiche jamais
    /// le dialogue de connexion et ne fait rien si aucun identifiant n'a ete sauvegarde, ou si
    /// la connexion est deja active.
    /// </summary>
    public async Task ReconnectAfterWakeAsync()
    {
        if (DashboardVM.ActiveProfile == null || DashboardVM.IsConnected)
        {
            return;
        }

        var dialogVm = new ConnectDialogViewModel(
            DashboardVM.ActiveProfile,
            _smbService,
            _credentialVault,
            _profileRepository,
            _logger);

        if (!dialogVm.HasSavedCredentials)
        {
            return;
        }

        bool success = false;
        dialogVm.RequestClose += (ok) => success = ok;

        _logger.Info("Reveil du PC detecte : tentative de reconnexion automatique au profil actif.");
        await dialogVm.TryAutoConnectAsync();

        if (success && DashboardVM.ActiveProfile != null)
        {
            _sessionState.ProfileId = DashboardVM.ActiveProfile.Id;
            _sessionState.ProfileName = DashboardVM.ActiveProfile.Name;
            _sessionState.ConnectedServer = DashboardVM.ActiveProfile.ServerAddress;
            _sessionState.AuthenticatedUsername = dialogVm.Username;
            _sessionState.ConnectedAt = DateTime.Now;
            _sessionState.EffectiveDriveLetters.Clear();
            foreach (var pair in dialogVm.ConnectedDrives)
            {
                _sessionState.EffectiveDriveLetters[pair.Key] = pair.Value;
            }

            _logger.Info("Reconnexion automatique apres reveil reussie.");
            await FinishSuccessfulConnectionAsync();
        }
    }

    public async Task ExecuteDisconnectAsync()
    {
        if (DashboardVM.ActiveProfile == null) return;

        var confirm = AppDialog.Show(
            $"Déconnecter les lecteurs qui correspondent exactement aux partages du profil « {DashboardVM.ActiveProfile.Name} » ?\n\nLes autres connexions SMB et les disques locaux restent en place. Aucun fichier du NAS n'est supprimé.",
            "Confirmer la déconnexion",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        var result = await _smbService.DisconnectProfileAsync(DashboardVM.ActiveProfile, _sessionState);

        if (result.Success)
        {
            await FinishDisconnectionAsync(result.Message);
        }
        else
        {
            var confirmForce = AppDialog.Show(
                $"{result.Message}\n\nSouhaitez-vous forcer la déconnexion des lecteurs de ce profil ? Les modifications non enregistrées pourraient être perdues. Les autres lecteurs ne sont pas concernés.",
                "Fichiers ouverts",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirmForce == MessageBoxResult.Yes)
            {
                var forceResult = await _smbService.DisconnectProfileAsync(DashboardVM.ActiveProfile, _sessionState, forceIfFilesOpen: true);
                if (forceResult.Success)
                {
                    await FinishDisconnectionAsync(forceResult.Message);
                }
                else
                {
                    await DashboardVM.UpdateDriveCardsAsync();
                    AppDialog.Show("Certains lecteurs du profil n'ont pas pu être déconnectés. Les lecteurs qui ne correspondent pas au profil ont été laissés intacts.", "Déconnexion incomplète", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }

    private async Task FinishSuccessfulConnectionAsync()
    {
        await DashboardVM.UpdateDriveCardsAsync();
        OpenSharesMarkedByProfile();
        if (_openExplorerAfterConnect)
        {
            _openExplorerAfterConnect = false;
            string? letter = _sessionState.EffectiveDriveLetters.Values.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(letter))
            {
                try
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", DriveRoot(letter)) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    _logger.Warning($"Impossible d'ouvrir l'Explorateur : {ex.Message}");
                }
            }
        }
        await NotifyAsync("NAS Connector", "Connexion terminée. Les lecteurs du profil sont disponibles.");
    }

    private async Task FinishDisconnectionAsync(string message)
    {
        _sessionState.Reset();
        await DashboardVM.UpdateDriveCardsAsync();
        AppDialog.Show(message, "Déconnexion", MessageBoxButton.OK, MessageBoxImage.Information);
        await NotifyAsync("NAS Connector", message);
    }

    private void OpenSharesMarkedByProfile()
    {
        var profile = DashboardVM.ActiveProfile;
        if (profile == null)
        {
            return;
        }

        foreach (var share in profile.Shares.Where(share => share.OpenInExplorerOnConnect))
        {
            if (!_sessionState.EffectiveDriveLetters.TryGetValue(share.ShareName, out var letter))
            {
                continue;
            }

            if (!NasConnector.Core.Utilities.DriveLetterHelper.IsValidDriveLetter(letter))
            {
                continue;
            }

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", DriveRoot(letter)) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _logger.Warning($"Impossible d'ouvrir l'Explorateur pour {letter} : {ex.Message}");
            }
        }
    }

    private static string DriveRoot(string letter)
    {
        string normalized = NasConnector.Core.Utilities.DriveLetterHelper.NormalizeDriveLetter(letter);
        return normalized.TrimEnd('\\') + @"\";
    }

    private async Task NotifyAsync(string title, string message)
    {
        var settings = await _profileRepository.LoadSettingsAsync();
        if (settings.ShowNotifications)
        {
            UserNotificationRequested?.Invoke(title, message);
        }
    }

    private async Task CheckInitialMigrationNoticeAsync()
    {
        try
        {
            var inspection = await _migrationService.InspectLegacyConfigurationAsync();
            if (inspection.LegacyConfigDetected && inspection.ConvertedProfiles.Count > 0)
            {
                var existing = await _profileRepository.LoadProfilesAsync();
                if (existing.Count == 0) // Premier lancement avec ancienne configuration présente
                {
                    OpenMigrationDialog();
                }
            }
        }
        catch { }
    }

    private async Task ReloadProfilesAfterRestoreAsync()
    {
        await ProfilesVM.LoadProfilesAsync();
        await ShortcutsVM.LoadAsync();
        await DashboardVM.InitializeAsync(ProfilesVM.SelectedProfile);
    }

    public void OpenMigrationDialog()
    {
        var migrationVm = new MigrationViewModel(_migrationService, _profileRepository, _logger);
        migrationVm.RequestClose += async (migrated) =>
        {
            if (migrated)
            {
                await ProfilesVM.LoadProfilesAsync();
                await DashboardVM.InitializeAsync(ProfilesVM.SelectedProfile);
            }
        };

        _ = migrationVm.InitializeAsync();
        ShowMigrationDialogRequested?.Invoke(migrationVm);
    }
}

