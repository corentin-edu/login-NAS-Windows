using System.Collections.ObjectModel;
using System.Windows;
using Microsoft.Win32;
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
        set => SetProperty(ref _editingProfile, value);
    }

    public bool HasSelectedProfile => SelectedProfile != null;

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

        AddProfileCommand = new RelayCommand(AddNewProfile);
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
    }

    public async Task LoadProfilesAsync()
    {
        Profiles.Clear();
        var list = await _profileRepository.LoadProfilesAsync();
        foreach (var p in list)
        {
            Profiles.Add(p);
        }

        SelectedProfile = Profiles.FirstOrDefault(p => p.IsDefault) ?? Profiles.FirstOrDefault();
    }

    private void BeginEditingSelectedProfile()
    {
        if (SelectedProfile != null)
        {
            EditingProfile = SelectedProfile.Clone();
            IsEditing = true;
        }
        else
        {
            EditingProfile = null;
            IsEditing = false;
        }
    }

    private void AddNewProfile()
    {
        var newProfile = new NasProfile
        {
            Name = "Nouveau profil",
            ServerAddress = string.Empty,
            IsDefault = Profiles.Count == 0,
            AutoFallbackLetter = false,
            FallbackLetterCandidates = string.Empty,
            Shares = new List<ShareMapping>()
        };

        Profiles.Add(newProfile);
        SelectedProfile = newProfile;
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
    }

    private void DeleteProfile()
    {
        if (SelectedProfile == null) return;

        var result = MessageBox.Show(
            $"Êtes-vous sûr de vouloir supprimer le profil '{SelectedProfile.Name}' ?",
            "Confirmer la suppression",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            var toRemove = SelectedProfile;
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

            _ = _profileRepository.SaveProfilesAsync(Profiles);
        }
    }

    private async Task SaveProfileAsync()
    {
        if (EditingProfile == null || SelectedProfile == null) return;

        // Validation
        if (string.IsNullOrWhiteSpace(EditingProfile.Name))
        {
            MessageBox.Show("Veuillez saisir un nom pour ce profil.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(EditingProfile.ServerAddress))
        {
            MessageBox.Show("Veuillez saisir l'adresse IP ou le nom d'hôte du serveur.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        EditingProfile.ServerAddress = ServerAddressValidator.Normalize(EditingProfile.ServerAddress);

        foreach (var s in EditingProfile.Shares)
        {
            if (string.IsNullOrWhiteSpace(s.ShareName))
            {
                MessageBox.Show("Chaque ligne de partage doit avoir un nom. Laissez la liste vide si vous n'ajoutez pas encore de partage.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            s.ShareName = s.ShareName.Trim().Trim('\\', '/');
            s.PreferredDriveLetter = DriveLetterHelper.NormalizeDriveLetter(s.PreferredDriveLetter);
            if (!DriveLetterHelper.IsValidDriveLetter(s.PreferredDriveLetter))
            {
                MessageBox.Show($"Indiquez une lettre de lecteur valide pour le partage « {s.ShareName} ».", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        // Vérifier les doublons de lettres au sein d'un même profil
        var letterGroups = EditingProfile.Shares.GroupBy(s => s.PreferredDriveLetter, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList();
        if (letterGroups.Count > 0)
        {
            MessageBox.Show($"Chaque partage doit avoir une lettre de lecteur distincte. Conflit sur la lettre : {letterGroups[0].Key}", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Application des modifications
        int index = Profiles.IndexOf(SelectedProfile);
        if (index >= 0)
        {
            Profiles[index] = EditingProfile.Clone();
            SelectedProfile = Profiles[index];
        }

        await _profileRepository.SaveProfilesAsync(Profiles);
        ProfileSaved?.Invoke(SelectedProfile);
        MessageBox.Show("Profil enregistré avec succès.", "Succès", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SetSelectedAsDefault()
    {
        if (SelectedProfile == null) return;

        foreach (var p in Profiles)
        {
            p.IsDefault = (p.Id == SelectedProfile.Id);
        }

        OnPropertyChanged(nameof(SelectedProfile));
        _ = _profileRepository.SaveProfilesAsync(Profiles);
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
                MessageBox.Show($"Profil exporté avec succès (aucun secret ni mot de passe inclus).", "Export réussi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors de l'export : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async Task ImportProfileAsync()
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Profils NAS (*.nasprofile;*.json)|*.nasprofile;*.json|Tous les fichiers (*.*)|*.*"
        };

        if (ofd.ShowDialog() == true)
        {
            try
            {
                var imported = await _profileRepository.ImportProfileAsync(ofd.FileName);
                Profiles.Add(imported);
                SelectedProfile = imported;
                await _profileRepository.SaveProfilesAsync(Profiles);
                MessageBox.Show($"Profil '{imported.Name}' importé avec succès.", "Import réussi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Impossible d'importer le profil : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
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

