using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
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
            onOpenSharesRequested: () => Dispatcher.Invoke(() =>
            {
                foreach (var card in _viewModel.DashboardVM.DriveCards)
                {
                    if (card.IsMounted)
                    {
                        try { Process.Start("explorer.exe", card.DriveLetter + @"\"); } catch { }
                    }
                }
            }),
            onExitRequested: () => Dispatcher.BeginInvoke(new Action(() =>
            {
                _isExplicitExit = true;
                Close();
            })));

        _viewModel.UserNotificationRequested += (title, message) =>
        {
            Dispatcher.Invoke(() => _trayManager.ShowNotification(title, message));
        };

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

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_isExplicitExit)
        {
            _trayManager.Dispose();
            base.OnClosing(e);
            return;
        }

        // L'annulation doit être posée tout de suite : après un await, WPF a déjà poursuivi la fermeture.
        e.Cancel = true;
        var settings = await _profileRepository.LoadSettingsAsync();
        if (settings.MinimizeToTrayOnClose)
        {
            Hide();
            if (settings.ShowNotifications)
            {
                _trayManager.ShowNotification(
                    "NAS Connector",
                    "L'application continue de fonctionner en arrière-plan dans la zone de notification.");
            }
            return;
        }

        _isExplicitExit = true;
        _trayManager.Dispose();
        Close();
    }
}

