using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using NasConnector.App.Services;
using NasConnector.App.ViewModels;
using NasConnector.Core.Services;

namespace NasConnector.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IProfileRepository _profileRepository;
    private readonly TrayIconManager _trayManager;
    private bool _isExplicitExit;
    private bool _closeHandlingInProgress;
    private bool _isUpdateRestart;
    private bool _isSessionEnding;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.2) };

    // Statut NAS : ping SMB de fond toutes les 15s, accéléré à 5s dès qu'un ping échoue (coupure
    // réseau, NAS éteint) et jusqu'à ce qu'il réussisse à nouveau. NetworkAvailabilityChanged
    // (Wi-Fi coupé/retrouvé) accélère aussi, mais ne se déclenche pas de façon fiable pour le
    // mode avion ou une coupure côté NAS : l'accélération sur échec ne dépend donc plus de lui.
    private static readonly TimeSpan NormalReachabilityInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan FastReachabilityInterval = TimeSpan.FromSeconds(5);
    private readonly DispatcherTimer _reachabilityTimer = new() { Interval = NormalReachabilityInterval };

    public MainWindow(MainViewModel viewModel, IProfileRepository profileRepository)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _profileRepository = profileRepository;
        DataContext = _viewModel;

        // Gestion du System Tray
        _trayManager = new TrayIconManager(
            this,
            onConnectRequested: () => Dispatcher.Invoke(() => _viewModel.OpenConnectDialog()),
            onDisconnectRequested: () => Dispatcher.Invoke(() => _ = _viewModel.ExecuteDisconnectAsync()),
            onOpenSharesRequested: () => Dispatcher.Invoke(_viewModel.OpenMountedFolders),
            onExitRequested: () => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!ConfirmCloseConnectionIfNeeded())
                {
                    return;
                }

                _isExplicitExit = true;
                Close();
            })));

        _viewModel.UserNotificationRequested += (title, message) =>
        {
            Dispatcher.Invoke(() => _trayManager.ShowNotification(title, message));
        };

        _viewModel.RestartForUpdateRequested += () => Dispatcher.BeginInvoke(new Action(() =>
        {
            _isExplicitExit = true;
            _isUpdateRestart = true;
            Close();
        }));

        _viewModel.TrayMenuUpdateRequested += () =>
        {
            Dispatcher.Invoke(() =>
            {
                _trayManager.BuildContextMenu(
                    _viewModel.DashboardVM.ActiveProfileName,
                    _viewModel.SessionState.IsConnected);
            });
        };

        _viewModel.ShowConnectDialogRequested += ShowConnectDialog;
        _viewModel.ShowMigrationDialogRequested += ShowMigrationDialog;

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); HideToast(); };
        ToastService.Instance.ToastRequested += message => Dispatcher.BeginInvoke(new Action(() => ShowToast(message)));

        // Le partage reseau se demonte souvent pendant la veille/hibernation : on retente une
        // connexion silencieuse (identifiants deja sauvegardes uniquement) au reveil du PC.
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        _reachabilityTimer.Tick += async (_, _) =>
        {
            await _viewModel.DashboardVM.RefreshServerStatusAsync(silent: true);
            _reachabilityTimer.Interval = _viewModel.DashboardVM.IsServerOnline
                ? NormalReachabilityInterval
                : FastReachabilityInterval;
        };
        _reachabilityTimer.Start();
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        _viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.IsDarkMode))
            {
                ApplyWindowBackdrop();
            }

            if (args.PropertyName == nameof(MainViewModel.CurrentView))
            {
                FadePageIn();
            }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Rect work = SystemParameters.WorkArea;
        MaxWidth = work.Width;
        MaxHeight = work.Height;
        if (Width > work.Width)
        {
            Width = work.Width;
        }

        if (Height > work.Height)
        {
            Height = work.Height;
        }

        ApplyWindowBackdrop();
    }

    private void FadePageIn()
    {
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        PageHost.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private void ApplyWindowBackdrop()
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int dark = _viewModel.IsDarkMode ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            int build = 0;
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key?.GetValue("CurrentBuild") is string text)
            {
                int.TryParse(text, out build);
            }

            if (build >= 22000)
            {
                int backdrop = 1;
                DwmSetWindowAttribute(hwnd, 38, ref backdrop, sizeof(int));
            }
        }
        catch
        {
            // Le fond uni reste en place si Mica n'est pas disponible.
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Dispatcher.BeginInvoke(new Action(() => _ = _viewModel.ReconnectAfterWakeAsync()));
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        // Confirme tout de suite sans attendre le prochain top du minuteur de fond ; celui-ci
        // choisit ensuite seul la cadence (rapide si hors ligne, normale sinon).
        Dispatcher.BeginInvoke(new Action(async () =>
        {
            await _viewModel.DashboardVM.RefreshServerStatusAsync(silent: true);
            _reachabilityTimer.Interval = _viewModel.DashboardVM.IsServerOnline
                ? NormalReachabilityInterval
                : FastReachabilityInterval;
        }));
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastHost.Visibility = Visibility.Visible;
        var fadeIn = new DoubleAnimation(ToastHost.Opacity, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        var slideIn = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        ToastHost.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        ToastShift.BeginAnimation(TranslateTransform.YProperty, slideIn);

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        var fadeOut = new DoubleAnimation(ToastHost.Opacity, 0, TimeSpan.FromMilliseconds(220));
        fadeOut.Completed += (_, _) => ToastHost.Visibility = Visibility.Collapsed;
        ToastHost.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }

    private void ShowConnectDialog(ConnectDialogViewModel dialogVm)
    {
        var dialog = new ConnectDialog(dialogVm)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    private void ShowMigrationDialog(MigrationViewModel migrationVm)
    {
        var dialog = new MigrationDialog(migrationVm)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    /// <summary>
    /// Fermeture demandee par Windows (gestionnaire de redemarrage pendant une installation/MAJ
    /// en cours, arret de session) : doit etre immediate et inconditionnelle. Minimiser en tray
    /// ou demander une confirmation laisserait le fichier .exe verrouille, forçant Windows a
    /// exiger un redemarrage complet de la machine au lieu de simplement relancer l'app.
    /// </summary>
    public void CloseForSessionEnding()
    {
        _isExplicitExit = true;
        _isSessionEnding = true;
        Close();
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_isExplicitExit)
        {
            // Si cette fermeture definitive n'est pas elle-meme le redemarrage d'une mise a
            // jour, ni une fermeture imposee par Windows (sinon on reinstallerait deux fois, ou
            // on retarderait une fermeture qui doit rester immediate), on verifie une derniere
            // fois une MAJ prete, avant que les fichiers de l'application ne deviennent
            // inaccessibles.
            if (!_isUpdateRestart && !_isSessionEnding)
            {
                await _viewModel.SettingsVM.InstallPendingUpdateOnExitAsync();
            }

            // SystemEvents est un event statique partage par tout le processus : sans ce
            // desabonnement, la fenetre (et la vue-modele qu'elle capture) ne serait jamais
            // liberee par le ramasse-miettes.
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
            _reachabilityTimer.Stop();
            _trayManager.Dispose();
            base.OnClosing(e);
            return;
        }

        // Un second appel (double clic sur la croix, ou fermeture demandee depuis la zone de
        // notification pendant le chargement des reglages ci-dessous) ne doit rien refaire :
        // sans cette garde, Hide()/Close() pouvaient s'executer deux fois sur la meme fenetre
        // et declencher "objet Window en cours de fermeture".
        if (_closeHandlingInProgress)
        {
            e.Cancel = true;
            return;
        }

        _closeHandlingInProgress = true;
        try
        {
            // L'annulation doit être posée tout de suite : après un await, WPF a déjà poursuivi la fermeture.
            e.Cancel = true;
            var settings = await _profileRepository.LoadSettingsAsync();
            if (settings.MinimizeToTrayOnClose)
            {
                Hide();
                if (settings.ShowNotifications)
                {
                    _trayManager.ShowNotification(
                        "NAS Gestionnaire",
                        "L'application continue de fonctionner en arrière-plan dans la zone de notification.");
                }

                // Fermer la fenetre (meme reduite dans la zone de notification) est un bon
                // moment pour verifier/mettre en cache une MAJ ; si une installation
                // automatique etait deja prete, ceci referme reellement puis relance l'app.
                _ = _viewModel.SettingsVM.CheckForUpdatesQuietlyAsync();
                return;
            }

            if (!ConfirmCloseConnectionIfNeeded())
            {
                return;
            }

            _isExplicitExit = true;
            _trayManager.Dispose();
            // Close() ne peut pas etre rappele de maniere fiable juste apres e.Cancel = true
            // dans la continuation d'un await : WPF considere parfois encore la fenetre comme
            // en cours de fermeture a cet instant precis (timing async/await), ce qui declenche
            // VerifyNotClosing(). On reporte l'appel sur une toute nouvelle frame du dispatcher.
            _ = Dispatcher.BeginInvoke(new Action(Close), System.Windows.Threading.DispatcherPriority.Background);
        }
        finally
        {
            _closeHandlingInProgress = false;
        }
    }

    // Securite demandee : fermer l'app pendant qu'un NAS est connecte demonte les lecteurs
    // reseau sans prevenir (fichiers ouverts compris). On confirme avant, que ce soit via la
    // croix (minimisation en tray desactivee) ou "Quitter" dans le menu de la zone de notification.
    private bool ConfirmCloseConnectionIfNeeded()
    {
        if (!_viewModel.SessionState.IsConnected)
        {
            return true;
        }

        var result = AppDialog.Show(
            "Un NAS est actuellement connecté. Fermer l'application va démonter les lecteurs réseau et couper la connexion.\n\nTerminer la connexion et quitter ?",
            "Terminer la connexion ?",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        return result == MessageBoxResult.Yes;
    }
}

