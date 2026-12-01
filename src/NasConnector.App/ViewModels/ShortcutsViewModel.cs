using System.Collections.ObjectModel;
using System.Windows;
using NasConnector.App.Services;
using NasConnector.Core.Models;
using NasConnector.Core.Services;

namespace NasConnector.App.ViewModels;

public class ShortcutsViewModel : ViewModelBase
{
    private readonly IProfileRepository _profiles;
    private readonly ILoggerService? _logger;
    private AppSettings _settings = new();
    private ManagedShortcut? _selected;
    private string _name = string.Empty;
    private string _action = "connect";
    private Guid _profileId;
    private string _status = "Les raccourcis sont des fichiers du Bureau. Ils ne contiennent pas de mot de passe.";

    public ShortcutsViewModel(IProfileRepository profiles, ILoggerService? logger = null)
    {
        _profiles = profiles;
        _logger = logger;
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => Selected != null);
        RecreateCommand = new AsyncRelayCommand(RecreateAsync, () => Selected != null);
        NewCommand = new RelayCommand(BeginNew);
        CreateDefaultsCommand = new AsyncRelayCommand(CreateDefaultsAsync);
    }

    public ObservableCollection<ManagedShortcut> Shortcuts { get; } = new();
    public ObservableCollection<NasProfile> Profiles { get; } = new();
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand RecreateCommand { get; }
    public RelayCommand NewCommand { get; }
    public AsyncRelayCommand CreateDefaultsCommand { get; }

    public ManagedShortcut? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value) && value != null)
            {
                Name = value.Name;
                Action = value.Action;
                ProfileId = value.ProfileId;
            }
        }
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Action
    {
        get => _action;
        set => SetProperty(ref _action, value);
    }

    public Guid ProfileId
    {
        get => _profileId;
        set => SetProperty(ref _profileId, value);
    }

    public bool HasProfiles => Profiles.Count > 0;

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public async Task LoadAsync()
    {
        _settings = await _profiles.LoadSettingsAsync();
        Profiles.Clear();
        foreach (NasProfile profile in await _profiles.LoadProfilesAsync())
        {
            Profiles.Add(profile);
        }

        Shortcuts.Clear();
        foreach (ManagedShortcut shortcut in _settings.Shortcuts)
        {
            Shortcuts.Add(shortcut);
        }

        if (ProfileId == Guid.Empty)
        {
            ProfileId = Profiles.FirstOrDefault(profile => profile.IsDefault)?.Id ?? Profiles.FirstOrDefault()?.Id ?? Guid.Empty;
        }

        OnPropertyChanged(nameof(HasProfiles));
    }

    public async Task EnsureDefaultsAsync()
    {
        await LoadAsync();
        if (_settings.DefaultShortcutsCreated || Profiles.Count == 0)
        {
            return;
        }

        Guid profileId = Profiles.FirstOrDefault(profile => profile.IsDefault)?.Id ?? Profiles[0].Id;
        foreach (ManagedShortcut shortcut in ShortcutStore.CreateDefaults(profileId))
        {
            ShortcutStore.Write(shortcut);
            _settings.Shortcuts.Add(shortcut);
            Shortcuts.Add(shortcut);
        }

        _settings.DefaultShortcutsCreated = true;
        if (!await TrySaveSettingsAsync())
        {
            return;
        }

        Status = "Les raccourcis Connecter NAS, Déconnecter NAS et Dossier NAS ont été créés sur le Bureau.";
    }

    private void BeginNew()
    {
        Selected = null;
        Name = string.Empty;
        Action = "connect";
        ProfileId = Profiles.FirstOrDefault(profile => profile.IsDefault)?.Id ?? Profiles.FirstOrDefault()?.Id ?? Guid.Empty;
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name) || ProfileId == Guid.Empty)
        {
            Status = "Indiquez un nom et un profil. Créez d'abord un profil si la liste est vide.";
            return;
        }

        ManagedShortcut shortcut = Selected ?? new ManagedShortcut();
        if (Selected != null && !string.Equals(Selected.Name, Name, StringComparison.OrdinalIgnoreCase))
        {
            ShortcutStore.DeleteLink(Selected);
        }

        shortcut.Name = Name.Trim();
        shortcut.Action = Action;
        shortcut.ProfileId = ProfileId;
        ShortcutStore.Write(shortcut);
        _logger?.Info($"Raccourci '{shortcut.Name}' ({shortcut.Action}) ecrit sur le Bureau.");
        if (Selected == null)
        {
            _settings.Shortcuts.Add(shortcut);
            Shortcuts.Add(shortcut);
            Selected = shortcut;
        }

        if (!await TrySaveSettingsAsync())
        {
            return;
        }

        Status = "Raccourci enregistré sur le Bureau.";
    }

    private async Task DeleteAsync()
    {
        if (Selected == null)
        {
            return;
        }

        if (AppDialog.Show($"Supprimer le raccourci « {Selected.Name} » ?", "Raccourci", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _logger?.Info($"Raccourci '{Selected.Name}' supprime.");
        ShortcutStore.DeleteLink(Selected);
        _settings.Shortcuts.Remove(Selected);
        Shortcuts.Remove(Selected);
        Selected = null;
        if (!await TrySaveSettingsAsync())
        {
            return;
        }

        Status = "Raccourci supprimé.";
    }

    private async Task RecreateAsync()
    {
        if (Selected == null)
        {
            return;
        }

        ShortcutStore.Write(Selected);
        await Task.CompletedTask;
        Status = "Raccourci recréé sur le Bureau.";
    }

    private async Task CreateDefaultsAsync()
    {
        if (Profiles.Count == 0)
        {
            Status = "Créez un profil avant les raccourcis.";
            return;
        }

        Guid profileId = Profiles.FirstOrDefault(profile => profile.IsDefault)?.Id ?? Profiles[0].Id;
        foreach (ManagedShortcut shortcut in ShortcutStore.CreateDefaults(profileId))
        {
            ManagedShortcut? existing = _settings.Shortcuts.FirstOrDefault(item => item.Name == shortcut.Name);
            if (existing != null)
            {
                ShortcutStore.DeleteLink(existing);
                existing.Action = shortcut.Action;
                existing.ProfileId = profileId;
                ShortcutStore.Write(existing);
            }
            else
            {
                ShortcutStore.Write(shortcut);
                _settings.Shortcuts.Add(shortcut);
                Shortcuts.Add(shortcut);
            }
        }

        _settings.DefaultShortcutsCreated = true;
        if (!await TrySaveSettingsAsync())
        {
            return;
        }

        Status = "Les trois raccourcis du Bureau ont été créés ou recréés.";
    }

    private async Task<bool> TrySaveSettingsAsync()
    {
        try
        {
            await _profiles.SaveSettingsAsync(_settings);
            return true;
        }
        catch (LocalStoreWriteBlockedException ex)
        {
            Status = ex.Message;
            AppDialog.Show(ex.Message, "Enregistrement refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
}
