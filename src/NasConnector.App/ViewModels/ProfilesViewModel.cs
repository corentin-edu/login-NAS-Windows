using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using NasConnector.App.Services;
using NasConnector.App.Views;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.App.ViewModels;

public class ProfilesViewModel : ViewModelBase
{
    private readonly IProfileRepository _profileRepository;
    private readonly INetworkDiagnosticService _diagnosticService;
    private readonly ISmbService _smbService;
    private readonly ILoggerService _logger;

    private NasProfile? _selectedProfile;
    private NasProfile? _editingProfile;
    private bool _isEditing;
    private string? _editingSnapshotJson;

    public ObservableCollection<NasProfile> Profiles { get; } = new();

    public NasProfile? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetProperty(ref _selectedProfile, value))
            {
                OnPropertyChanged(nameof(HasSelectedProfile));
                BeginEditingSelectedProfile();
            }
        }
    }

    public NasProfile? EditingProfile
    {
        get => _editingProfile;
        set
        {
            if (SetProperty(ref _editingProfile, value))
            {
                RefreshExtraShares();
            }
        }
    }

    public ObservableCollection<ShareMapping> ExtraShares { get; } = new();

    private void RefreshExtraShares()
    {
        ExtraShares.Clear();
        if (EditingProfile == null)
        {
            return;
        }

        for (int i = 1; i < EditingProfile.Shares.Count; i++)
        {
            ExtraShares.Add(EditingProfile.Shares[i]);
        }
    }

    public bool HasSelectedProfile => SelectedProfile != null;
    public bool HasProfiles => Profiles.Count > 0;

    private string _setupGuide = "Ouvrez un NAS, ou ajoutez-en un.";
    public string SetupGuide
    {
        get => _setupGuide;
        private set => SetProperty(ref _setupGuide, value);
    }

    private bool _connectionReady;
    public bool ConnectionReady
    {
        get => _connectionReady;
        private set => SetProperty(ref _connectionReady, value);
    }

    private bool _sharesReady;
    public bool SharesReady
    {
        get => _sharesReady;
        private set => SetProperty(ref _sharesReady, value);
    }

    public void RefreshGuide()
    {
        NasProfile? profile = EditingProfile;
        if (profile == null)
        {
            SetupGuide = "Ouvrez un NAS, ou ajoutez-en un.";
            ConnectionReady = false;
            SharesReady = false;
            return;
        }

        bool nameReady = !string.IsNullOrWhiteSpace(profile.Name);
        bool serverReady = !string.IsNullOrWhiteSpace(profile.ServerAddress);
        ConnectionReady = nameReady && serverReady;
        SharesReady = profile.Shares.Count > 0 && profile.Shares.All(share =>
            !string.IsNullOrWhiteSpace(share.ShareName)
            && DriveLetterHelper.IsValidDriveLetter(share.PreferredDriveLetter));

        if (!nameReady)
        {
            SetupGuide = "Étape 1 — donnez un nom, celui qui apparaîtra dans la liste.";
        }
        else if (!serverReady)
        {
            SetupGuide = "Étape 1 — indiquez l'adresse du NAS, sans \\\\.";
        }
        else if (profile.Shares.Count == 0 || profile.Shares.Any(share => string.IsNullOrWhiteSpace(share.ShareName)))
        {
            SetupGuide = "Étape 2 — indiquez le nom du partage publié par le NAS, par exemple home.";
        }
        else if (!SharesReady)
        {
            SetupGuide = "Étape 2 — indiquez une lettre de lecteur, par exemple H.";
        }
        else
        {
            SetupGuide = "La fiche est complète. Enregistrez-la : rien n'est conservé avant.";
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
        set => SetProperty(ref _isEditing, value);
    }

    public RelayCommand AddProfileCommand { get; }
    public RelayCommand DuplicateProfileCommand { get; }
    public RelayCommand DeleteProfileCommand { get; }
    public AsyncRelayCommand SaveProfileCommand { get; }
    public RelayCommand SetDefaultProfileCommand { get; }
    public RelayCommand AddShareCommand { get; }
    public RelayCommand<ShareMapping> RemoveShareCommand { get; }
    public AsyncRelayCommand ExportProfileCommand { get; }
    public AsyncRelayCommand ImportProfileCommand { get; }
    public RelayCommand OpenAccessHelpCommand { get; }
    public RelayCommand CreateShortcutCommand { get; }
    public RelayCommand<NasProfile> DeleteProfileItemCommand { get; }
    public RelayCommand<NasProfile> SelectProfileCommand { get; }
    public RelayCommand<NasProfile> TogglePinCommand { get; }

    public event Action<NasProfile>? ProfileSaved;

    public ProfilesViewModel(
        IProfileRepository profileRepository,
        INetworkDiagnosticService diagnosticService,
        ISmbService smbService,
        ILoggerService logger)
    {
        _profileRepository = profileRepository;
        _diagnosticService = diagnosticService;
        _smbService = smbService;
        _logger = logger;

        AddProfileCommand = new RelayCommand(() =>
        {
            if (ConfirmDiscardChangesIfNeeded())
            {
                AddNewProfile();
            }
        });
        DuplicateProfileCommand = new RelayCommand(DuplicateProfile, () => HasSelectedProfile);
        DeleteProfileCommand = new RelayCommand(DeleteProfile, () => HasSelectedProfile);
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync, () => HasSelectedProfile);
        SetDefaultProfileCommand = new RelayCommand(SetSelectedAsDefault, () => HasSelectedProfile && !(SelectedProfile?.IsDefault ?? false));
        AddShareCommand = new RelayCommand(AddShareToEditingProfile, () => EditingProfile != null);
        RemoveShareCommand = new RelayCommand<ShareMapping>(RemoveShareFromEditingProfile);
        ExportProfileCommand = new AsyncRelayCommand(ExportSelectedProfileAsync, () => HasSelectedProfile);
        ImportProfileCommand = new AsyncRelayCommand(ImportProfileAsync);
        OpenAccessHelpCommand = new RelayCommand(OpenAccessHelp, () => EditingProfile != null);
        CreateShortcutCommand = new RelayCommand(CreateShortcut, () => HasSelectedProfile);
        SelectProfileCommand = new RelayCommand<NasProfile>(profile =>
        {
            if (profile == null || profile == SelectedProfile || !ConfirmDiscardChangesIfNeeded())
            {
                return;
            }

            SelectedProfile = profile;
        });
        DeleteProfileItemCommand = new RelayCommand<NasProfile>(profile =>
        {
            if (profile == null)
            {
                return;
            }

            SelectedProfile = profile;
            DeleteProfile();
        });
        TogglePinCommand = new RelayCommand<NasProfile>(TogglePin);
    }

    /// <summary>
    /// Epingle ou desepingle un profil pour un acces rapide : les profils epingles
    /// remontent en haut de la liste "Mes NAS", comme un favori.
    /// </summary>
    private async void TogglePin(NasProfile? profile)
    {
        if (profile == null) return;

        profile.IsPinned = !profile.IsPinned;
        SortProfiles();

        try
        {
            await _profileRepository.SaveProfilesAsync(Profiles);
        }
        catch (LocalStoreWriteBlockedException ex)
        {
            AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SortProfiles()
    {
        var sorted = Profiles.OrderByDescending(p => p.IsPinned).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        for (int i = 0; i < sorted.Count; i++)
        {
            int current = Profiles.IndexOf(sorted[i]);
            if (current != i)
            {
                Profiles.Move(current, i);
            }
        }
    }

    public async Task LoadProfilesAsync()
    {
        Profiles.Clear();
        var list = await _profileRepository.LoadProfilesAsync();
        foreach (var p in list)
        {
            Profiles.Add(p);
        }

        SortProfiles();
        SelectedProfile = Profiles.FirstOrDefault(p => p.IsDefault) ?? Profiles.FirstOrDefault();
        OnPropertyChanged(nameof(HasProfiles));

        if (_profileRepository.ProfilesLoadFailed)
        {
            AppDialog.Show(
                "Les profils locaux n'ont pas pu être lus. Vos fichiers n'ont pas été modifiés. Restaurez une sauvegarde avant d'enregistrer.",
                "Profils illisibles",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void BeginEditingSelectedProfile()
    {
        if (SelectedProfile != null)
        {
            EditingProfile = SelectedProfile.Clone();
            if (EditingProfile.Shares.Count == 0)
            {
                EditingProfile.Shares.Add(new ShareMapping());
            }

            IsEditing = true;
        }
        else
        {
            EditingProfile = null;
            IsEditing = false;
        }

        _editingSnapshotJson = EditingProfile == null ? null : JsonSerializer.Serialize(EditingProfile);
        RefreshGuide();
    }

    /// <summary>
    /// Vrai si la fiche en cours d'edition differe de ce qui a ete charge/enregistre en
    /// dernier : sans ce controle, changer de NAS selectionne, ajouter un NAS ou quitter la
    /// page perdait silencieusement toute modification non enregistree.
    /// </summary>
    private bool HasUnsavedEdits()
    {
        if (EditingProfile == null || _editingSnapshotJson == null)
        {
            return false;
        }

        return JsonSerializer.Serialize(EditingProfile) != _editingSnapshotJson;
    }

    public bool ConfirmDiscardChangesIfNeeded()
    {
        if (!HasUnsavedEdits())
        {
            return true;
        }

        var result = AppDialog.Show(
            "Ce NAS a des modifications non enregistrées. Elles seront perdues si vous continuez.\n\nContinuer sans enregistrer ?",
            "Modifications non enregistrées",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        return result == MessageBoxResult.Yes;
    }

    private void AddNewProfile()
    {
        var newProfile = new NasProfile
        {
            Name = "Mon NAS",
            ServerAddress = string.Empty,
            IsDefault = Profiles.Count == 0,
            AutoFallbackLetter = false,
            FallbackLetterCandidates = string.Empty,
            Shares = new List<ShareMapping> { new ShareMapping() }
        };

        Profiles.Add(newProfile);
        SelectedProfile = newProfile;
        OnPropertyChanged(nameof(HasProfiles));
    }

    private void DuplicateProfile()
    {
        if (SelectedProfile == null) return;

        var dup = SelectedProfile.Clone();
        dup.Id = Guid.NewGuid();
        dup.Name += " (Copie)";
        dup.IsDefault = false;

        Profiles.Add(dup);
        SelectedProfile = dup;
        OnPropertyChanged(nameof(HasProfiles));
    }

    private async void DeleteProfile()
    {
        if (SelectedProfile == null) return;

        var result = AppDialog.Show(
            $"Êtes-vous sûr de vouloir supprimer le profil '{SelectedProfile.Name}' ?",
            "Confirmer la suppression",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            var toRemove = SelectedProfile;
            _logger.Info($"Profil '{toRemove.Name}' supprime.");
            int idx = Profiles.IndexOf(toRemove);
            Profiles.Remove(toRemove);

            if (Profiles.Count > 0)
            {
                SelectedProfile = Profiles[Math.Min(idx, Profiles.Count - 1)];
            }
            else
            {
                SelectedProfile = null;
            }

            OnPropertyChanged(nameof(HasProfiles));

            try
            {
                await _profileRepository.SaveProfilesAsync(Profiles);
            }
            catch (LocalStoreWriteBlockedException ex)
            {
                AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private async Task SaveProfileAsync()
    {
        if (EditingProfile == null || SelectedProfile == null) return;

        // Validation
        if (string.IsNullOrWhiteSpace(EditingProfile.Name))
        {
            AppDialog.Show("Veuillez saisir un nom pour ce profil.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(EditingProfile.ServerAddress))
        {
            AppDialog.Show("Veuillez saisir l'adresse IP ou le nom d'hôte du serveur.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        EditingProfile.ServerAddress = ServerAddressValidator.Normalize(EditingProfile.ServerAddress);

        foreach (var s in EditingProfile.Shares)
        {
            if (string.IsNullOrWhiteSpace(s.ShareName))
            {
                AppDialog.Show("Indiquez le nom du partage, par exemple home.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            s.ShareName = s.ShareName.Trim().Trim('\\', '/');
            s.PreferredDriveLetter = DriveLetterHelper.NormalizeDriveLetter(s.PreferredDriveLetter);
            if (!DriveLetterHelper.IsValidDriveLetter(s.PreferredDriveLetter))
            {
                AppDialog.Show($"Indiquez une lettre de lecteur valide pour le partage « {s.ShareName} ».", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        // Vérifier les doublons de lettres au sein d'un même profil
        var letterGroups = EditingProfile.Shares.GroupBy(s => s.PreferredDriveLetter, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList();
        if (letterGroups.Count > 0)
        {
            AppDialog.Show($"Chaque partage doit avoir une lettre de lecteur distincte. Conflit sur la lettre : {letterGroups[0].Key}", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Application des modifications
        int index = Profiles.IndexOf(SelectedProfile);
        if (index >= 0)
        {
            Profiles[index] = EditingProfile.Clone();
            SelectedProfile = Profiles[index];
        }

        try
        {
            await _profileRepository.SaveProfilesAsync(Profiles);
        }
        catch (LocalStoreWriteBlockedException ex)
        {
            AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _logger.Info($"Profil '{SelectedProfile.Name}' enregistre (serveur={SelectedProfile.ServerAddress}, partages={SelectedProfile.Shares.Count}).");
        ProfileSaved?.Invoke(SelectedProfile);
        ToastService.Instance.Show("Profil enregistré avec succès.");
    }

    private async void SetSelectedAsDefault()
    {
        if (SelectedProfile == null) return;

        foreach (var p in Profiles)
        {
            p.IsDefault = (p.Id == SelectedProfile.Id);
        }

        _logger.Info($"Profil '{SelectedProfile.Name}' defini comme profil par defaut.");
        OnPropertyChanged(nameof(SelectedProfile));
        try
        {
            await _profileRepository.SaveProfilesAsync(Profiles);
        }
        catch (LocalStoreWriteBlockedException ex)
        {
            AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AddShareToEditingProfile()
    {
        if (EditingProfile == null) return;

        EditingProfile.Shares.Add(new ShareMapping());

        // Forcer le rafraîchissement
        var temp = EditingProfile;
        EditingProfile = null;
        EditingProfile = temp;
    }

    private void RemoveShareFromEditingProfile(ShareMapping? share)
    {
        if (EditingProfile == null || share == null) return;

        EditingProfile.Shares.Remove(share);

        var temp = EditingProfile;
        EditingProfile = null;
        EditingProfile = temp;
    }

    private async Task ExportSelectedProfileAsync()
    {
        if (SelectedProfile == null) return;

        var sfd = new SaveFileDialog
        {
            Filter = "Profil NAS (*.nasprofile)|*.nasprofile|Fichier JSON (*.json)|*.json",
            FileName = $"{SelectedProfile.Name}.nasprofile"
        };

        if (sfd.ShowDialog() == true)
        {
            try
            {
                await _profileRepository.ExportProfileAsync(SelectedProfile, sfd.FileName);
                AppDialog.Show($"Profil exporté avec succès (aucun secret ni mot de passe inclus).", "Export réussi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppDialog.Show($"Erreur lors de l'export : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async Task ImportProfileAsync()
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Profils NAS (*.nasprofile;*.json)|*.nasprofile;*.json|Tous les fichiers (*.*)|*.*"
        };

        if (ofd.ShowDialog() == true && ConfirmDiscardChangesIfNeeded())
        {
            try
            {
                var imported = await _profileRepository.ImportProfileAsync(ofd.FileName);
                Profiles.Add(imported);
                SelectedProfile = imported;
                OnPropertyChanged(nameof(HasProfiles));
                await _profileRepository.SaveProfilesAsync(Profiles);
                AppDialog.Show($"Profil '{imported.Name}' importé avec succès.", "Import réussi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppDialog.Show($"Impossible d'importer le profil : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OpenAccessHelp()
    {
        if (EditingProfile == null)
        {
            return;
        }

        var window = new ShareAccessWindow(EditingProfile.ServerAddress, _diagnosticService, _smbService)
        {
            Owner = Application.Current?.MainWindow
        };
        if (window.ShowDialog() == true && window.ChosenShare != null)
        {
            var target = EditingProfile.Shares.FirstOrDefault(share => string.IsNullOrWhiteSpace(share.ShareName));
            if (target == null)
            {
                target = new ShareMapping();
                EditingProfile.Shares.Add(target);
            }

            target.ShareName = window.ChosenShare;
        }
    }

    private void CreateShortcut()
    {
        if (SelectedProfile == null)
        {
            return;
        }

        var window = new ProfileShortcutWindow(SelectedProfile)
        {
            Owner = Application.Current?.MainWindow
        };
        window.ShowDialog();
    }
}

