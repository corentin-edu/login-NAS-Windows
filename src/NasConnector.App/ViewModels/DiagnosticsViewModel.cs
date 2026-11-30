using System.Collections.ObjectModel;
using System.Windows;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.App.ViewModels;

public class DiagnosticsViewModel : ViewModelBase
{
    private readonly INetworkDiagnosticService _diagnosticService;
    private readonly IProfileRepository _profileRepository;
    private readonly ILoggerService _logger;

    private string _targetServer = string.Empty;
    private bool _isBusy;
    private string _statusMessage = "Prêt pour le diagnostic";
    private DiagnosticSeverity _statusSeverity = DiagnosticSeverity.Info;
    private DiagnosticReport? _lastReport;

    public string TargetServer
    {
        get => _targetServer;
        set => SetProperty(ref _targetServer, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanRun));
            }
        }
    }

    public bool CanRun => !IsBusy;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public DiagnosticSeverity StatusSeverity
    {
        get => _statusSeverity;
        private set => SetProperty(ref _statusSeverity, value);
    }

    public bool HasResults => Results.Count > 0;

    public ObservableCollection<DiagnosticItem> Results { get; } = new();

    public AsyncRelayCommand RunDiagnosticCommand { get; }
    public RelayCommand CopyReportCommand { get; }

    public DiagnosticsViewModel(
        INetworkDiagnosticService diagnosticService,
        IProfileRepository profileRepository,
        ILoggerService logger)
    {
        _diagnosticService = diagnosticService;
        _profileRepository = profileRepository;
        _logger = logger;

        Results.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasResults));
        RunDiagnosticCommand = new AsyncRelayCommand(ExecuteDiagnosticAsync, () => CanRun);
        CopyReportCommand = new RelayCommand(CopyReportToClipboard, () => _lastReport != null);
    }

    public async Task InitializeAsync(string? defaultServer = null)
    {
        if (!string.IsNullOrWhiteSpace(defaultServer))
        {
            TargetServer = defaultServer;
        }
        else
        {
            var profiles = await _profileRepository.LoadProfilesAsync();
            var active = profiles.FirstOrDefault(p => p.IsDefault) ?? profiles.FirstOrDefault();
            if (active != null)
            {
                TargetServer = active.ServerAddress;
            }
        }
    }

    private async Task ExecuteDiagnosticAsync()
    {
        IsBusy = true;
        StatusSeverity = DiagnosticSeverity.Info;
        StatusMessage = "Diagnostic en cours…";
        Results.Clear();

        try
        {
            var settings = await _profileRepository.LoadSettingsAsync();
            int timeoutMs = NetworkTimeoutPolicy.Clamp(settings.NetworkTimeoutMs);
            _lastReport = await _diagnosticService.RunDiagnosticAsync(TargetServer, timeoutMs);

            foreach (var item in _lastReport.Items)
            {
                Results.Add(item);
            }

            StatusSeverity = _lastReport.HasErrors
                ? DiagnosticSeverity.Error
                : _lastReport.HasWarnings
                    ? DiagnosticSeverity.Warning
                    : DiagnosticSeverity.Success;
            StatusMessage = _lastReport.HasErrors
                ? "Des tests ont échoué."
                : _lastReport.HasWarnings
                    ? "Certains tests demandent attention."
                    : "Tous les tests sont OK.";

            _logger.Info($"Diagnostic exécuté pour {TargetServer} : {Results.Count} tests complétés.");
        }
        catch (Exception ex)
        {
            StatusSeverity = DiagnosticSeverity.Error;
            StatusMessage = $"Erreur lors de l'exécution du diagnostic : {ex.Message}";
            _logger.Error("Erreur diagnostic", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CopyReportToClipboard()
    {
        if (_lastReport == null) return;

        try
        {
            Clipboard.SetText(_lastReport.ToPlainTextReport());
            AppDialog.Show("Le rapport de diagnostic a été copié dans le presse-papiers.", "Copié", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppDialog.Show($"Impossible de copier dans le presse-papiers : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

