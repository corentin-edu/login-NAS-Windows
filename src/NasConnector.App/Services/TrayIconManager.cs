using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace NasConnector.App.Services;

public class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private readonly Action _onConnectRequested;
    private readonly Action _onDisconnectRequested;
    private readonly Action _onOpenSharesRequested;
    private readonly Action _onExitRequested;
    private readonly bool _ownsIcon;

    public TrayIconManager(
        Window mainWindow,
        Action onConnectRequested,
        Action onDisconnectRequested,
        Action onOpenSharesRequested,
        Action onExitRequested)
    {
        _mainWindow = mainWindow;
        _onConnectRequested = onConnectRequested;
        _onDisconnectRequested = onDisconnectRequested;
        _onOpenSharesRequested = onOpenSharesRequested;
        _onExitRequested = onExitRequested;
        Icon icon = LoadApplicationIcon(out _ownsIcon);

        _notifyIcon = new NotifyIcon
        {
            Text = "NAS Gestionnaire",
            Visible = true,
            Icon = icon
        };

        _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();

        BuildContextMenu();
    }

    public void BuildContextMenu(string? activeProfileName = null, bool isConnected = false)
    {
        var menu = new ContextMenuStrip();

        var titleItem = new ToolStripMenuItem(string.IsNullOrWhiteSpace(activeProfileName) ? "NAS Gestionnaire" : $"NAS Gestionnaire - {activeProfileName}")
        {
            Font = new Font(menu.Font, System.Drawing.FontStyle.Bold)
        };
        titleItem.Click += (s, e) => ShowMainWindow();
        menu.Items.Add(titleItem);

        menu.Items.Add(new ToolStripSeparator());

        if (isConnected)
        {
            var openItem = new ToolStripMenuItem("Ouvrir les partages réseau", null, (s, e) => _onOpenSharesRequested());
            menu.Items.Add(openItem);

            var disconnectItem = new ToolStripMenuItem("Déconnecter les lecteurs", null, (s, e) => _onDisconnectRequested());
            menu.Items.Add(disconnectItem);
        }
        else
        {
            var connectItem = new ToolStripMenuItem("Se connecter au NAS...", null, (s, e) => _onConnectRequested());
            menu.Items.Add(connectItem);
        }

        menu.Items.Add(new ToolStripSeparator());

        var showAppItem = new ToolStripMenuItem("Afficher la fenêtre", null, (s, e) => ShowMainWindow());
        menu.Items.Add(showAppItem);

        var exitItem = new ToolStripMenuItem("Quitter", null, (s, e) => _onExitRequested());
        menu.Items.Add(exitItem);

        _notifyIcon.ContextMenuStrip = menu;
    }

    public void ShowNotification(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _notifyIcon.ShowBalloonTip(3000, title, message, icon);
    }

    public void ShowMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        if (_ownsIcon)
        {
            _notifyIcon.Icon?.Dispose();
        }
        _notifyIcon.Dispose();
    }

    private static Icon LoadApplicationIcon(out bool ownsIcon)
    {
        try
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/nas-connector.ico"));
            if (resource?.Stream != null)
            {
                using var stream = resource.Stream;
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                ownsIcon = true;
                return new Icon(new MemoryStream(copy.ToArray()));
            }
        }
        catch
        {
        }

        try
        {
            string? executable = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(executable))
            {
                Icon? associated = Icon.ExtractAssociatedIcon(executable);
                if (associated != null)
                {
                    ownsIcon = true;
                    return associated;
                }
            }
        }
        catch
        {
        }

        ownsIcon = false;
        return SystemIcons.Application;
    }
}

