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
        StatusMessage = "Diagnostic réseau en cours d'exécution...";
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

            StatusMessage = _lastReport.HasErrors
                ? "Diagnostic terminé : des anomalies ont été relevées."
                : _lastReport.HasWarnings
                    ? "Diagnostic terminé : avertissements détectés."
                    : "Diagnostic terminé : tous les tests sont au vert.";

            _logger.Info($"Diagnostic exécuté pour {TargetServer} : {Results.Count} tests complétés.");
        }
        catch (Exception ex)
        {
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
            MessageBox.Show("Le rapport de diagnostic a été copié dans le presse-papiers.", "Copié", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Impossible de copier dans le presse-papiers : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

