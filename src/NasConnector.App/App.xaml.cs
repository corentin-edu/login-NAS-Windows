using System.Threading;
using System.Windows;
using NasConnector.App.Services;
using NasConnector.App.ViewModels;
using NasConnector.App.Views;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Diagnostics;
using NasConnector.Infrastructure.Smb;
using NasConnector.Infrastructure.Storage;
using NasConnector.Infrastructure.Updates;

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

    protected override void OnStartup(StartupEventArgs e)
    {
        // 1. Verrou d'instance unique
        _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("NAS Connector est déjà en cours d'exécution.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // 2. Gestion globale des exceptions non interceptées
        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                var logger = new FileLoggerService();
                logger.Error("Exception non gérée au niveau de l'AppDomain", ex);
            }
        };

        DispatcherUnhandledException += (s, args) =>
        {
            var logger = new FileLoggerService();
            logger.Error("Exception non gérée au niveau du Dispatcher UI", args.Exception);
            MessageBox.Show($"Une erreur est survenue : {args.Exception.Message}", "Erreur inattendue", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        base.OnStartup(e);

        // 3. Composition des services (Injection de dépendances manuelle légère et robuste)
        ILoggerService logger = new FileLoggerService();
        logger.Info($"Démarrage de NAS Connector v{AppVersionInfo.Display}");

        IProfileRepository profileRepo = new JsonProfileRepository(logger);
        ISmbService smbService = new Win32SmbService(logger);
        ICredentialVault credentialVault = new CredentialVault();
        IDriveCapacityService capacityService = new DriveCapacityService(smbService);
        INetworkDiagnosticService diagnosticService = new NetworkDiagnosticService(smbService);
        IMigrationService migrationService = new MigrationService(profileRepo, logger);
        IUpdateCatalog updateCatalog = new GitHubReleaseCatalog();

        var mainVm = new MainViewModel(
            profileRepo,
            smbService,
            credentialVault,
            capacityService,
            diagnosticService,
            migrationService,
            updateCatalog,
            logger);

        var mainWindow = new MainWindow(mainVm, profileRepo);

        // Initialisation du thème sauvegardé
        _ = Task.Run(async () =>
        {
            var settings = await profileRepo.LoadSettingsAsync();
            Dispatcher.Invoke(() => ThemeManager.Instance.ApplyTheme(settings.Theme));
        });

        mainWindow.Show();
        LaunchRequest.TryParse(e.Args, out LaunchRequest? launch);
        _ = mainVm.InitializeAsync(launch);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}

