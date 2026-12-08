using System.Collections.ObjectModel;
using System.Security;
using System.Windows;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Win32;

namespace NasConnector.App.ViewModels;

public class ConnectDialogViewModel : ViewModelBase, IDisposable
{
    private readonly ISmbService _smbService;
    private readonly ICredentialVault _credentialVault;
    private readonly IProfileRepository _profileRepository;
    private readonly ILoggerService _logger;

    private NasProfile _profile;
    private string _username = string.Empty;
    private bool _rememberPassword;
    private bool _rememberUsername = true;
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    private bool _isError;
    private bool _showConflict1219Options;
    private SmbConnectionInfo? _selectedServerConnection;
    private SecureString _securePassword = new();
    private Dictionary<string, string> _connectedDrives = new(StringComparer.OrdinalIgnoreCase);

    public NasProfile Profile
    {
        get => _profile;
        set => SetProperty(ref _profile, value);
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public bool RememberPassword
    {
        get => _rememberPassword;
        set => SetProperty(ref _rememberPassword, value);
    }

    public bool RememberUsername
    {
        get => _rememberUsername;
        set => SetProperty(ref _rememberUsername, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanInteract));
            }
        }
    }

    public bool CanInteract => !IsBusy;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsError
    {
        get => _isError;
        set => SetProperty(ref _isError, value);
    }

    public bool ShowConflict1219Options
    {
        get => _showConflict1219Options;
        set => SetProperty(ref _showConflict1219Options, value);
    }

    public ObservableCollection<SmbConnectionInfo> ExistingServerConnections { get; } = new();

    public SmbConnectionInfo? SelectedServerConnection
    {
        get => _selectedServerConnection;
        set => SetProperty(ref _selectedServerConnection, value);
    }

    public IReadOnlyDictionary<string, string> ConnectedDrives => _connectedDrives;

    public AsyncRelayCommand ConnectCommand { get; }
    public AsyncRelayCommand CloseSelectedConnectionCommand { get; }
    public RelayCommand CancelCommand { get; }

    public event Action<bool>? RequestClose;

    public ConnectDialogViewModel(
        NasProfile profile,
        ISmbService smbService,
        ICredentialVault credentialVault,
        IProfileRepository profileRepository,
        ILoggerService logger)
    {
        _profile = profile;
        _smbService = smbService;
        _credentialVault = credentialVault;
        _profileRepository = profileRepository;
        _logger = logger;

        ConnectCommand = new AsyncRelayCommand(ExecuteConnectAsync, () => CanInteract);
        CloseSelectedConnectionCommand = new AsyncRelayCommand(CloseSelectedConnectionAsync, () => CanInteract);
        CancelCommand = new RelayCommand(() => RequestClose?.Invoke(false), () => CanInteract);

        InitializeCredentials();
    }

    public void SetPassword(SecureString pass)
    {
        if (ReferenceEquals(pass, _securePassword))
        {
            return;
        }

        _securePassword.Dispose();
        _securePassword = pass;
    }

    /// <summary>
    /// Vrai si un mot de passe a ete retrouve dans le Gestionnaire d'identifiants Windows a
    /// la construction : une reconnexion automatique (ex: apres reveil du PC) ne peut etre
    /// tentee sans demander l'utilisateur que dans ce cas.
    /// </summary>
    public bool HasSavedCredentials { get; private set; }

    private void InitializeCredentials()
    {
        Username = Profile.RememberedUsername;
        RememberPassword = Profile.RememberPassword;

        if (_credentialVault.TryGetCredential(Profile.Id, out var savedUser, out var savedPass))
        {
            if (!string.IsNullOrWhiteSpace(savedUser))
            {
                Username = savedUser;
            }
            if (savedPass != null)
            {
                SetPassword(savedPass);
                RememberPassword = true;
                HasSavedCredentials = true;
            }
        }
    }

    public void Dispose()
    {
        _securePassword.Dispose();
    }

    /// <summary>
    /// Tente une reconnexion silencieuse avec les identifiants deja retrouves dans le
    /// Gestionnaire d'identifiants Windows, sans jamais afficher le dialogue. Ne fait rien si
    /// aucun mot de passe sauvegarde n'a ete trouve : impossible de deviner le mot de passe.
    /// </summary>
    public Task TryAutoConnectAsync() => HasSavedCredentials ? ExecuteConnectAsync() : Task.CompletedTask;

    private async Task ExecuteConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            StatusMessage = "Veuillez saisir votre nom d'utilisateur.";
            IsError = true;
            return;
        }

        if (_securePassword == null || _securePassword.Length == 0)
        {
            StatusMessage = "Veuillez saisir votre mot de passe.";
            IsError = true;
            return;
        }

        IsBusy = true;
        StatusMessage = "Connexion et montage des lecteurs réseau en cours...";
        IsError = false;
        ShowConflict1219Options = false;

        try
        {
            var result = await _smbService.ConnectProfileAsync(Profile, Username, _securePassword);

            if (result.Success)
            {
                StatusMessage = "Connexion réussie !";
                IsError = false;
                _connectedDrives = new Dictionary<string, string>(result.ConnectedDrives, StringComparer.OrdinalIgnoreCase);

                // Sauvegarder l'utilisateur si demandé
                Profile.RememberedUsername = RememberUsername ? Username : string.Empty;
                Profile.LastConnectedAt = DateTime.UtcNow;

                // Sauvegarder le mot de passe dans le Windows Credential Manager si demandé
                if (RememberPassword)
                {
                    _credentialVault.SaveCredential(Profile.Id, Username, _securePassword);
                }
                else
                {
                    _credentialVault.DeleteCredential(Profile.Id);
                }

                // Mettre à jour le profil (ne doit pas annuler une connexion SMB réussie)
                try
                {
                    var profiles = await _profileRepository.LoadProfilesAsync();
                    var existing = profiles.FirstOrDefault(p => p.Id == Profile.Id);
                    if (existing != null)
                    {
                        existing.RememberedUsername = Profile.RememberedUsername;
                        existing.RememberPassword = RememberPassword;
                        existing.LastConnectedAt = Profile.LastConnectedAt;
                        await _profileRepository.SaveProfilesAsync(profiles);
                    }
                }
                catch (LocalStoreWriteBlockedException ex)
                {
                    _logger.Warning(ex.Message);
                }

                RequestClose?.Invoke(true);
            }
            else
            {
                StatusMessage = result.Message;
                IsError = true;

                if (result.IsCredentialConflict1219)
                {
                    ShowConflict1219Options = true;
                    int listed = await RefreshExistingConnectionsAsync();
                    if (listed == 0)
                    {
                        StatusMessage = "Windows signale un conflit d'identifiants (1219), mais aucune connexion nommée n'a été trouvée. Rien n'a été fermé.";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur inattendue : {ex.Message}";
            IsError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<int> RefreshExistingConnectionsAsync()
    {
        ExistingServerConnections.Clear();
        SelectedServerConnection = null;
        var connections = await _smbService.ListServerConnectionsAsync(Profile.ServerAddress);
        foreach (var connection in connections)
        {
            ExistingServerConnections.Add(connection);
        }

        return ExistingServerConnections.Count;
    }

    private async Task CloseSelectedConnectionAsync()
    {
        var selected = SelectedServerConnection;
        if (selected == null)
        {
            StatusMessage = "Sélectionnez une connexion. Aucune session n'a été fermée.";
            IsError = true;
            return;
        }

        var confirm = AppDialog.Show(
            $"Fermer uniquement cette connexion ?\n\n{selected.DisplayText}\n\nLes autres lecteurs restent en place. Aucun fichier du NAS n'est supprimé.",
            "Confirmer la fermeture",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Fermeture de la connexion sélectionnée...";

        try
        {
            var closed = await _smbService.CloseNamedConnectionAsync(selected.DisconnectName, force: false);
            if (!closed.Success && closed.Win32ErrorCode == NativeErrorCodes.ERROR_OPEN_FILES)
            {
                var force = AppDialog.Show(
                    "Des fichiers sont ouverts sur cette connexion. Forcer la fermeture peut faire perdre les modifications non enregistrées. Continuer ?",
                    "Fichiers ouverts",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (force == MessageBoxResult.Yes)
                {
                    closed = await _smbService.CloseNamedConnectionAsync(selected.DisconnectName, force: true);
                }
            }

            StatusMessage = closed.Success
                ? $"{closed.Message} Vous pouvez réessayer la connexion."
                : closed.Message;
            IsError = !closed.Success;
            await RefreshExistingConnectionsAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "La connexion sélectionnée n'a pas pu être fermée.";
            IsError = true;
            _logger.Error("Fermeture de connexion SMB refusée ou impossible", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

