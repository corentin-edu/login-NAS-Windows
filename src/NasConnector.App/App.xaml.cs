using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using NasConnector.App.Services;
using NasConnector.App.ViewModels;
using NasConnector.App.Views;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Diagnostics;
using NasConnector.Infrastructure.Smb;
using NasConnector.Infrastructure.Storage;
using NasConnector.Infrastructure.Updates;
using Velopack;

namespace NasConnector.App;

public partial class App : Application
{
    public App()
    {
        // PerMonitorV2 avant toute fenêtre. Le manifeste ne redéclare pas le DPI :
        // Windows Forms émettait WFO0003 lorsque les deux mécanismes étaient présents.
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
    }

    private Mutex? _singleInstanceMutex;
    private const string MutexName = "NASConnector_SingleInstance_Mutex";

    // Les pipes nommes vivent dans \Device\NamedPipe, un espace global non isole par session
    // (contrairement aux Mutex, isoles automatiquement). Sans le suffixe de session, deux
    // utilisateurs Windows differents lances en meme temps (changement rapide d'utilisateur,
    // RDP) se disputeraient le meme pipe et l'un des deux resterait sans IPC fonctionnel.
    private static readonly string PipeName = $"NASConnector_IPC_v1_s{System.Diagnostics.Process.GetCurrentProcess().SessionId}";
    private MainViewModel? _mainVm;
    private CancellationTokenSource? _ipcCts;
    private ILoggerService? _appLogger;

    protected override void OnStartup(StartupEventArgs e)
    {
        VelopackApp.Build().Run();

        EventManager.RegisterClassHandler(
            typeof(Window),
            UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnPreviewMouseWheel));

        // 1. Verrou d'instance unique
        _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            _singleInstanceMutex = null;
            new FileLoggerService().Info("Instance deja en cours d'execution detectee (mutex) : transfert des arguments via le pipe IPC.");
            TryForwardToRunningInstance(e.Args);
            Shutdown();
            return;
        }

        // 2. Logger partagé — créé avant les handlers pour éviter plusieurs instances concurrentes
        ILoggerService logger = new FileLoggerService();
        _appLogger = logger;

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                logger.Error("Exception non gérée au niveau de l'AppDomain", ex);
            }
        };

        DispatcherUnhandledException += (s, args) =>
        {
            logger.Error("Exception non gérée au niveau du Dispatcher UI", args.Exception);
            args.Handled = true;

            // Race benigne connue : une fenetre recoit un appel (Show/Close/Visibility) pendant
            // sa propre fermeture. Le journal suffit, rien a montrer a l'utilisateur.
            if (args.Exception is InvalidOperationException && args.Exception.Message.Contains("en cours de fermeture"))
            {
                return;
            }

            if (Current.MainWindow is not { IsLoaded: true })
                return;
            try
            {
                AppDialog.Show($"Une erreur est survenue : {args.Exception.Message}", "Erreur inattendue", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
        };

        base.OnStartup(e);

        // 3. Composition des services (Injection de dépendances manuelle légère et robuste)
        logger.Info($"Démarrage de NAS Connector v{AppVersionInfo.Display}");

        IProfileRepository profileRepo = new JsonProfileRepository(logger);
        ISmbService smbService = new Win32SmbService(logger);
        ICredentialVault credentialVault = new CredentialVault(logger);
        IDriveCapacityService capacityService = new DriveCapacityService(smbService);
        INetworkDiagnosticService diagnosticService = new NetworkDiagnosticService(smbService);
        IMigrationService migrationService = new MigrationService(profileRepo, logger);
        IUpdateCatalog updateCatalog = new GitHubReleaseCatalog(logger);
        IUpdateInstaller updateInstaller = new VelopackUpdateInstaller(UpdateSource.Repository, logger);

        var mainVm = new MainViewModel(
            profileRepo,
            smbService,
            credentialVault,
            capacityService,
            diagnosticService,
            migrationService,
            updateCatalog,
            updateInstaller,
            logger);

        var saved = profileRepo.LoadSettingsAsync().GetAwaiter().GetResult();
        ThemeManager.Instance.ApplyTheme(saved.Theme);

        _mainVm = mainVm;
        var mainWindow = new MainWindow(mainVm, profileRepo);

        // Declenche aussi pendant une installation/MAJ en cours (le gestionnaire de redemarrage
        // de Windows ferme les apps qui verrouillent les fichiers a remplacer) : sans ceci, la
        // fenetre se contentait de se reduire dans la zone de notification (ou demandait une
        // confirmation), le .exe restait verrouille, et Windows exigeait un redemarrage complet
        // de la machine pour terminer l'installation au lieu de simplement relancer l'app.
        SessionEnding += (_, _) => mainWindow.CloseForSessionEnding();

        mainWindow.Show();
        LaunchRequest.TryParse(e.Args, out LaunchRequest? launch);
        _ipcCts = new CancellationTokenSource();
        _ = Task.Run(StartIpcServerAsync);
        _ = mainVm.InitializeAsync(launch);
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || e.OriginalSource is not DependencyObject origin)
        {
            return;
        }

        if (FindAncestor<TextBoxBase>(origin) != null || FindAncestor<ComboBox>(origin) != null || FindAncestor<ListBox>(origin) != null)
        {
            return;
        }

        ScrollViewer? viewer = FindScrollTarget(origin, e.Delta);
        if (viewer == null)
        {
            return;
        }

        int lines = SystemParameters.WheelScrollLines;
        if (lines == 0)
        {
            return;
        }

        double notches = e.Delta / 120.0;
        double distance = lines < 0
            ? viewer.ViewportHeight * notches
            : lines * 16.0 * notches;

        double next = viewer.VerticalOffset - distance;
        if (next < 0)
        {
            next = 0;
        }
        else if (next > viewer.ScrollableHeight)
        {
            next = viewer.ScrollableHeight;
        }

        viewer.ScrollToVerticalOffset(next);
        e.Handled = true;
    }

    private static ScrollViewer? FindScrollTarget(DependencyObject origin, int delta)
    {
        ScrollViewer? current = FindAncestor<ScrollViewer>(origin);
        bool downward = delta < 0;
        while (current != null)
        {
            bool canMove = current.ScrollableHeight > 0
                && (downward
                    ? current.VerticalOffset < current.ScrollableHeight - 0.5
                    : current.VerticalOffset > 0.5);
            if (canMove)
            {
                return current;
            }

            current = FindAncestor<ScrollViewer>(ParentOf(current));
        }

        return null;
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node != null)
        {
            if (node is T match)
            {
                return match;
            }

            node = ParentOf(node);
        }

        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject node)
    {
        if (node is Visual or System.Windows.Media.Media3D.Visual3D)
        {
            return VisualTreeHelper.GetParent(node);
        }

        return LogicalTreeHelper.GetParent(node);
    }

    private void TryForwardToRunningInstance(string[] args)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            pipe.Connect(500);
            using var writer = new StreamWriter(pipe);
            writer.WriteLine(string.Join(" ", args));
        }
        catch { }
    }

    private async Task StartIpcServerAsync()
    {
        while (_ipcCts is { IsCancellationRequested: false })
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(_ipcCts!.Token);
                using var reader = new StreamReader(pipe);
                string? line = await reader.ReadLineAsync(_ipcCts.Token);
                if (!string.IsNullOrEmpty(line) && _mainVm != null)
                {
                    string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (LaunchRequest.TryParse(parts, out LaunchRequest? req) && req != null)
                    {
                        _appLogger?.Info($"Requete IPC recue d'une 2e instance : action={req.Action} profil={req.ProfileId}");
                        await Dispatcher.InvokeAsync(() => _mainVm.HandleIpcLaunch(req));
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch { }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _ipcCts?.Cancel();
        _ipcCts?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}

