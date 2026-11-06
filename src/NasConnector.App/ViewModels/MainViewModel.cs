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

    private NavigationSection _currentSection = NavigationSection.Dashboard;
    private object? _currentView;
    private readonly ActiveSessionState _sessionState = new();
    private string _windowTitle = "NAS Connector";

    public DashboardViewModel DashboardVM { get; }
    public ProfilesViewModel ProfilesVM { get; }
    public DiagnosticsViewModel DiagnosticsVM { get; }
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

    public event Action<ConnectDialogViewModel>? ShowConnectDialogRequested;
    public event Action<MigrationViewModel>? ShowMigrationDialogRequested;
    public event Action? TrayMenuUpdateRequested;
    public event Action<string, string>? UserNotificationRequested;

    public MainViewModel(
        IProfileRepository profileRepository,
        ISmbService smbService,
        ICredentialVault credentialVault,
        IDriveCapacityService capacityService,
        INetworkDiagnosticService diagnosticService,
        IMigrationService migrationService,
        IUpdateCatalog updateCatalog,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _smbService = smbService;
        _credentialVault = credentialVault;
        _migrationService = migrationService;
        _logger = logger;

        DashboardVM = new DashboardViewModel(profileRepository, smbService, capacityService, diagnosticService, logger);
        DashboardVM.BindSession(_sessionState);
        ProfilesVM = new ProfilesViewModel(profileRepository, diagnosticService, smbService, logger);
        DiagnosticsVM = new DiagnosticsViewModel(diagnosticService, profileRepository, logger);
        SettingsVM = new SettingsViewModel(profileRepository, migrationService, updateCatalog, logger);
        HelpVM = new HelpViewModel();
        AboutVM = new AboutViewModel(logger);

        NavigateCommand = new RelayCommand<NavigationSection>(sec => CurrentSection = sec);
        RequestConnectCommand = new RelayCommand(OpenConnectDialog);
        RequestDisconnectCommand = new AsyncRelayCommand(ExecuteDisconnectAsync);

        DashboardVM.DriveStateChanged += () => TrayMenuUpdateRequested?.Invoke();
        ProfilesVM.ProfileSaved += OnProfileSaved;
        SettingsVM.RequestMigrationDialog += OpenMigrationDialog;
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
                MessageBox.Show(
                    "Le raccourci désigne un profil qui n'existe plus. Le profil actif n'a pas été modifié.",
                    "Profil introuvable",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        await DashboardVM.InitializeAsync(launched ?? ProfilesVM.SelectedProfile);
        await DiagnosticsVM.InitializeAsync(DashboardVM.ActiveProfile?.ServerAddress);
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
            NavigationSection.Settings => SettingsVM,
            NavigationSection.Help => HelpVM,
            NavigationSection.About => AboutVM,
            _ => DashboardVM
        };
    }

    private void ApplyLaunchAction(string action, NasProfile profile)
    {
        DashboardVM.ActiveProfile = profile;
        if (string.Equals(action, "connect", StringComparison.OrdinalIgnoreCase))
        {
            OpenConnectDialog();
            return;
        }

        if (string.Equals(action, "shares", StringComparison.OrdinalIgnoreCase))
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

    public void OpenConnectDialog()
    {
        if (DashboardVM.ActiveProfile == null)
        {
            MessageBox.Show("Veuillez d'abord créer ou sélectionner un profil NAS dans la section Profils.", "Aucun profil", MessageBoxButton.OK, MessageBoxImage.Information);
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

    public async Task ExecuteDisconnectAsync()
    {
        if (DashboardVM.ActiveProfile == null) return;

        var confirm = MessageBox.Show(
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
            var confirmForce = MessageBox.Show(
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
                    MessageBox.Show("Certains lecteurs du profil n'ont pas pu être déconnectés. Les lecteurs qui ne correspondent pas au profil ont été laissés intacts.", "Déconnexion incomplète", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }

    private async Task FinishSuccessfulConnectionAsync()
    {
        await DashboardVM.UpdateDriveCardsAsync();
        OpenSharesMarkedByProfile();
        await NotifyAsync("NAS Connector", "Connexion terminée. Les lecteurs du profil sont disponibles.");
    }

    private async Task FinishDisconnectionAsync(string message)
    {
        _sessionState.Reset();
        await DashboardVM.UpdateDriveCardsAsync();
        MessageBox.Show(message, "Déconnexion", MessageBoxButton.OK, MessageBoxImage.Information);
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

