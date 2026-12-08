using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.App.ViewModels;

public class DriveCardViewModel : ViewModelBase
{
    private string _driveLetter = string.Empty;
    private string _shareName = string.Empty;
    private string _description = string.Empty;
    private string _uncPath = string.Empty;
    private DriveCapacityInfo _capacityInfo = new();
    private bool _isMounted;
    private bool _showCapacity = true;

    public string DriveLetter
    {
        get => _driveLetter;
        set => SetProperty(ref _driveLetter, value);
    }

    public string ShareName
    {
        get => _shareName;
        set => SetProperty(ref _shareName, value);
    }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public string UncPath
    {
        get => _uncPath;
        set => SetProperty(ref _uncPath, value);
    }

    public DriveCapacityInfo CapacityInfo
    {
        get => _capacityInfo;
        set => SetProperty(ref _capacityInfo, value);
    }

    public bool IsMounted
    {
        get => _isMounted;
        set => SetProperty(ref _isMounted, value);
    }

    public bool ShowCapacity
    {
        get => _showCapacity;
        set => SetProperty(ref _showCapacity, value);
    }

    public RelayCommand OpenInExplorerCommand { get; }

    public DriveCardViewModel()
    {
        OpenInExplorerCommand = new RelayCommand(OpenInExplorer, () => IsMounted);
    }

    private void OpenInExplorer()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(DriveLetter))
            {
                Process.Start("explorer.exe", DriveLetter + @"\");
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Impossible d'ouvrir l'Explorateur Windows : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public class DashboardViewModel : ViewModelBase
{
    private readonly IProfileRepository _profileRepository;
    private readonly ISmbService _smbService;
    private readonly IDriveCapacityService _capacityService;
    private readonly INetworkDiagnosticService _diagnosticService;

    private NasProfile? _activeProfile;
    private bool _isConnected;
    private bool _isServerOnline;
    private string _statusMessage = "Prêt";
    private bool _isBusy;
    private bool _showDriveCapacityInfo = true;
    private int _networkTimeoutMs = NetworkTimeoutPolicy.DefaultMs;
    private int _driveRefreshGeneration;
    private ActiveSessionState? _session;
    // Etat connu de la derniere verification, pour ne notifier que lors d'un VRAI changement
    // (pas au tout premier controle, ou l'etat precedent est inconnu). Null = inconnu.
    private bool? _lastKnownServerOnline;

    public ObservableCollection<DriveCardViewModel> DriveCards { get; } = new();

    /// <summary>Notification Windows a afficher quand le NAS passe en ligne/hors ligne (nom du profil, en ligne).</summary>
    public event Action<string, bool>? ServerOnlineStateChanged;

    public NasProfile? ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (SetProperty(ref _activeProfile, value))
            {
                // Ne pas comparer avec l'etat d'un autre NAS en changeant de profil actif.
                _lastKnownServerOnline = null;
                NotifyPresentation();
                _ = RefreshServerStatusAsync();
            }
        }
    }

    public bool HasProfile => ActiveProfile != null;
    public string ActiveProfileName => ActiveProfile?.Name ?? "Aucun NAS";
    public string ActiveServerAddress => string.IsNullOrWhiteSpace(ActiveProfile?.ServerAddress) ? "Aucune adresse" : ActiveProfile!.ServerAddress;
    public string ActiveLocation => ActiveProfile?.PrimaryLocation ?? "Partage non indiqué";
    // Trois etats : connecte / disponible-pret (pas encore connecte mais le NAS repond au ping
    // SMB) / non connecte (ni monte, ni joignable). IsServerOnline vient du ping de fond
    // (RefreshServerStatusAsync), pas seulement de la presence d'une lettre de lecteur.
    public string StatusHeadline => IsConnected
        ? (IsServerOnline ? "NAS connecté" : "NAS déconnecté (réseau perdu)")
        : HasProfile
            ? (IsServerOnline ? "NAS disponible, prêt à être connecté" : "NAS non connecté")
            : "Aucun NAS";
    public string StatusDetail => IsConnected
        ? (IsServerOnline ? "Le dossier est prêt." : "Le NAS ne répond plus. Déconnectez pour éviter les blocages.")
        : HasProfile
            ? (IsServerOnline ? "Le NAS répond, appuyez sur Connecter." : "Appuyez sur Connecter.")
            : "Ajoutez l'adresse et le partage.";
    public string QuickSectionHint => HasProfile
        ? "Votre NAS"
        : "Il n'y a pas encore de NAS.";
    public string QuickAction => IsConnected
        ? (IsServerOnline ? "Ouvrir" : "Déconnecter")
        : HasProfile ? "Connecter" : "Configurer";
    public string OpenFoldersLabel => DriveCards.Count(card => card.IsMounted) > 1 ? "Ouvrir les dossiers" : "Ouvrir le dossier";
    public string StateLabel => IsConnected
        ? (IsServerOnline ? "Connecté" : "Déconnecté (réseau perdu)")
        : HasProfile
            ? (IsServerOnline ? "Disponible" : "Non connecté")
            : "Non configuré";
    public bool ShowConnectedFor => IsConnected && _session?.ConnectedAt != null;
    public string ConnectedForText
    {
        get
        {
            if (_session?.ConnectedAt is not DateTime started)
            {
                return string.Empty;
            }

            int minutes = Math.Max(0, (int)(DateTime.Now - started).TotalMinutes);
            return minutes < 1 ? "Connecté à l'instant" : $"Connecté depuis {minutes} min";
        }
    }
    public string MeasuredCapacity => DriveCards.FirstOrDefault(card => card.IsMounted && card.ShowCapacity && card.CapacityInfo.IsAvailable)?.CapacityInfo.SummaryText ?? string.Empty;
    public bool HasMeasuredCapacity => MeasuredCapacity.Length > 0;

    public string LastConnectedText
    {
        get
        {
            DateTime? last = ActiveProfile?.LastConnectedAt;
            if (last == null)
            {
                return "Jamais connecté.";
            }

            TimeSpan elapsed = DateTime.UtcNow - last.Value;
            if (elapsed < TimeSpan.FromMinutes(1))
            {
                return "Dernière connexion à l'instant.";
            }
            if (elapsed < TimeSpan.FromHours(1))
            {
                return $"Dernière connexion il y a {(int)elapsed.TotalMinutes} min.";
            }
            if (elapsed < TimeSpan.FromDays(1))
            {
                return $"Dernière connexion il y a {(int)elapsed.TotalHours} h.";
            }

            return $"Dernière connexion le {last.Value.ToLocalTime():dd/MM/yyyy à HH:mm}.";
        }
    }
    public bool HasLastConnected => ActiveProfile?.LastConnectedAt != null;

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (SetProperty(ref _isConnected, value))
            {
                NotifyPresentation();
            }
        }
    }

    public bool IsServerOnline
    {
        get => _isServerOnline;
        set
        {
            if (SetProperty(ref _isServerOnline, value))
            {
                NotifyPresentation();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public AsyncRelayCommand RefreshStatusCommand { get; }
    public RelayCommand OpenThisPcCommand { get; }

    public event Action? DriveStateChanged;

    private void NotifyPresentation()
    {
        OnPropertyChanged(nameof(HasProfile));
        OnPropertyChanged(nameof(ActiveProfileName));
        OnPropertyChanged(nameof(ActiveServerAddress));
        OnPropertyChanged(nameof(ActiveLocation));
        OnPropertyChanged(nameof(StatusHeadline));
        OnPropertyChanged(nameof(StatusDetail));
        OnPropertyChanged(nameof(QuickSectionHint));
        OnPropertyChanged(nameof(QuickAction));
        OnPropertyChanged(nameof(OpenFoldersLabel));
        OnPropertyChanged(nameof(StateLabel));
        OnPropertyChanged(nameof(IsServerOnline));
        OnPropertyChanged(nameof(ShowConnectedFor));
        OnPropertyChanged(nameof(ConnectedForText));
        OnPropertyChanged(nameof(MeasuredCapacity));
        OnPropertyChanged(nameof(HasMeasuredCapacity));
        OnPropertyChanged(nameof(LastConnectedText));
        OnPropertyChanged(nameof(HasLastConnected));
    }

    public void BindSession(ActiveSessionState session)
    {
        _session = session;
    }

    public DashboardViewModel(
        IProfileRepository profileRepository,
        ISmbService smbService,
        IDriveCapacityService capacityService,
        INetworkDiagnosticService diagnosticService,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _smbService = smbService;
        _capacityService = capacityService;
        _diagnosticService = diagnosticService;
        _ = logger;

        RefreshStatusCommand = new AsyncRelayCommand(() => RefreshServerStatusAsync());
        OpenThisPcCommand = new RelayCommand(() =>
        {
            try { Process.Start("explorer.exe", "shell:MyComputerFolder"); } catch { }
        });
    }

    public async Task InitializeAsync(NasProfile? currentActiveProfile = null)
    {
        if (currentActiveProfile != null)
        {
            ActiveProfile = currentActiveProfile;
        }
        else
        {
            var profiles = await _profileRepository.LoadProfilesAsync();
            ActiveProfile = profiles.FirstOrDefault(p => p.IsDefault) ?? profiles.FirstOrDefault();
        }

        if (ActiveProfile == null)
        {
            await RefreshServerStatusAsync();
        }
    }

    /// <summary>
    /// <paramref name="silent"/> : pour le ping de fond periodique (pas d'indicateur "occupe"
    /// visible, le message de statut n'est pas ecrase par ce qui n'est qu'une verification
    /// d'arriere-plan et non une action demandee par l'utilisateur).
    /// </summary>
    public async Task RefreshServerStatusAsync(bool silent = false)
    {
        if (ActiveProfile == null || string.IsNullOrWhiteSpace(ActiveProfile.ServerAddress))
        {
            IsServerOnline = false;
            if (!silent)
            {
                StatusMessage = ActiveProfile == null
                    ? "Aucun profil NAS actif sélectionné."
                    : "Indiquez l'adresse du serveur dans le profil avant de tester la connexion.";
            }

            await UpdateDriveCardsAsync();
            return;
        }

        await LoadDisplaySettingsAsync();

        if (!silent)
        {
            IsBusy = true;
        }

        var profile = ActiveProfile;

        try
        {
            bool online = await _diagnosticService.TestSmbPortAsync(profile.ServerAddress, _networkTimeoutMs);

            // Le profil actif peut avoir change pendant ce await (le test peut prendre jusqu'a
            // _networkTimeoutMs, et le minuteur de fond tourne en continu) : revalider avant
            // toute lecture/notification pour ne pas attribuer ce resultat au nouveau profil.
            if (!ReferenceEquals(profile, ActiveProfile))
            {
                return;
            }

            IsServerOnline = online;
            if (_lastKnownServerOnline.HasValue && _lastKnownServerOnline.Value != online)
            {
                ServerOnlineStateChanged?.Invoke(profile.Name, online);
            }
            _lastKnownServerOnline = online;

            if (!silent)
            {
                StatusMessage = IsServerOnline
                    ? $"Serveur {profile.ServerAddress} joignable (SMB 445 actif)."
                    : $"Serveur {profile.ServerAddress} injoignable sur le port SMB 445.";
            }

            await UpdateDriveCardsAsync();
        }
        finally
        {
            if (!silent)
            {
                IsBusy = false;
            }
        }
    }

    public async Task UpdateDriveCardsAsync()
    {
        await LoadDisplaySettingsAsync();

        int generation = ++_driveRefreshGeneration;
        var profile = ActiveProfile;
        var session = _session;
        bool showCapacity = _showDriveCapacityInfo;

        if (profile == null)
        {
            DriveCards.Clear();
            IsConnected = false;
            DriveStateChanged?.Invoke();
            return;
        }

        var probed = await Task.Run(() => ProbeDrives(profile, session, showCapacity));
        if (generation != _driveRefreshGeneration)
        {
            return;
        }

        DriveCards.Clear();
        foreach (var item in probed)
        {
            DriveCards.Add(new DriveCardViewModel
            {
                DriveLetter = item.DriveLetter,
                ShareName = item.ShareName,
                Description = item.Description,
                UncPath = item.UncPath,
                IsMounted = item.IsMounted,
                ShowCapacity = item.ShowCapacity && item.IsMounted,
                CapacityInfo = item.Capacity
            });
        }

        var mounted = probed.Where(item => item.IsMounted).ToList();
        IsConnected = mounted.Count > 0;
        if (IsConnected)
        {
            // Lecteur(s) monte(s) avec succes : preuve directe que le NAS repond, pas besoin
            // d'attendre le prochain ping de fond pour l'afficher (evite un "NAS deconnecte"
            // transitoire juste apres une connexion reussie).
            IsServerOnline = true;
        }

        SyncSession(profile, mounted);
        NotifyPresentation();
        DriveStateChanged?.Invoke();
    }

    private async Task LoadDisplaySettingsAsync()
    {
        var settings = await _profileRepository.LoadSettingsAsync();
        _showDriveCapacityInfo = settings.ShowDriveCapacityInfo;
        _networkTimeoutMs = NetworkTimeoutPolicy.Clamp(settings.NetworkTimeoutMs);
    }

    private void SyncSession(NasProfile profile, List<ProbedDrive> mounted)
    {
        if (_session == null)
        {
            return;
        }

        if (_session.ProfileId.HasValue && _session.ProfileId != profile.Id && mounted.Count == 0)
        {
            return;
        }

        if (mounted.Count == 0)
        {
            if (_session.ProfileId == profile.Id)
            {
                _session.Reset();
            }
            return;
        }

        _session.ProfileId = profile.Id;
        _session.ProfileName = profile.Name;
        _session.ConnectedServer = profile.ServerAddress;
        _session.ConnectedAt ??= DateTime.Now;
        _session.EffectiveDriveLetters.Clear();
        foreach (var item in mounted)
        {
            _session.EffectiveDriveLetters[item.ShareName] = item.DriveLetter;
        }
    }

    private List<ProbedDrive> ProbeDrives(NasProfile profile, ActiveSessionState? session, bool showCapacity)
    {
        var usedLetters = _smbService.GetUsedDriveLetters();
        var result = new List<ProbedDrive>();

        foreach (var share in profile.Shares)
        {
            string expectedUnc = ShareConnectionGuard.BuildUncPath(profile.ServerAddress, share);
            string preferred = DriveLetterHelper.NormalizeDriveLetter(share.PreferredDriveLetter);
            string? sessionLetter = null;
            if (session != null && session.EffectiveDriveLetters.TryGetValue(share.ShareName, out var remembered))
            {
                sessionLetter = DriveLetterHelper.NormalizeDriveLetter(remembered);
            }

            string? mountedLetter = null;
            foreach (string? candidate in new string?[] { sessionLetter, preferred })
            {
                if (string.IsNullOrEmpty(candidate) || !DriveLetterHelper.IsValidDriveLetter(candidate))
                {
                    continue;
                }

                if (ShareConnectionGuard.IsExactShareMatch(_smbService.GetRemotePathForDrive(candidate), expectedUnc))
                {
                    mountedLetter = DriveLetterHelper.NormalizeDriveLetter(candidate);
                    break;
                }
            }

            if (mountedLetter == null && expectedUnc.Length > 0)
            {
                foreach (string letter in usedLetters)
                {
                    if (ShareConnectionGuard.IsExactShareMatch(_smbService.GetRemotePathForDrive(letter), expectedUnc))
                    {
                        mountedLetter = DriveLetterHelper.NormalizeDriveLetter(letter);
                        break;
                    }
                }
            }

            string displayLetter = mountedLetter ?? preferred;
            result.Add(new ProbedDrive
            {
                DriveLetter = displayLetter,
                ShareName = share.ShareName,
                Description = string.IsNullOrWhiteSpace(share.Description) ? "Partage réseau" : share.Description,
                UncPath = expectedUnc,
                IsMounted = mountedLetter != null,
                ShowCapacity = showCapacity,
                Capacity = mountedLetter != null && showCapacity
                    ? _capacityService.GetCapacityInfo(mountedLetter)
                    : new DriveCapacityInfo()
            });
        }

        return result;
    }

    private sealed class ProbedDrive
    {
        public string DriveLetter { get; init; } = string.Empty;
        public string ShareName { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string UncPath { get; init; } = string.Empty;
        public bool IsMounted { get; init; }
        public bool ShowCapacity { get; init; }
        public DriveCapacityInfo Capacity { get; init; } = new();
    }
}

