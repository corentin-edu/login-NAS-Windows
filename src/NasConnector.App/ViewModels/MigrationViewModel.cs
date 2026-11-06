using System.Collections.ObjectModel;
using System.Windows;
using NasConnector.Core.Models;
using NasConnector.Core.Services;

namespace NasConnector.App.ViewModels;

public class MigrationViewModel : ViewModelBase
{
    private readonly IMigrationService _migrationService;
    private readonly IProfileRepository _profileRepository;
    private readonly ILoggerService _logger;

    private MigrationInspectionResult? _inspectionResult;
    private bool _createBackup = true;
    private bool _isBusy;
    private string _statusMessage = string.Empty;

    public MigrationInspectionResult? InspectionResult
    {
        get => _inspectionResult;
        set
        {
            if (SetProperty(ref _inspectionResult, value))
            {
                OnPropertyChanged(nameof(HasInspection));
                OnPropertyChanged(nameof(HasWeakPinWarning));
                OnPropertyChanged(nameof(WarningMessage));
                UpdateConvertedProfilesList();
            }
        }
    }

    public bool HasInspection => InspectionResult != null && InspectionResult.LegacyConfigDetected;
    public bool HasWeakPinWarning => InspectionResult?.HasWeakPinWarning ?? false;
    public string WarningMessage => InspectionResult?.WarningMessage ?? string.Empty;

    public bool CreateBackup
    {
        get => _createBackup;
        set => SetProperty(ref _createBackup, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public ObservableCollection<NasProfile> DetectedProfiles { get; } = new();

    public AsyncRelayCommand ApplyMigrationCommand { get; }
    public RelayCommand CancelCommand { get; }

    public event Action<bool>? RequestClose;

    public MigrationViewModel(
        IMigrationService migrationService,
        IProfileRepository profileRepository,
        ILoggerService logger)
    {
        _migrationService = migrationService;
        _profileRepository = profileRepository;
        _logger = logger;

        ApplyMigrationCommand = new AsyncRelayCommand(ExecuteMigrationAsync);
        CancelCommand = new RelayCommand(() => RequestClose?.Invoke(false));
    }

    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            InspectionResult = await _migrationService.InspectLegacyConfigurationAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateConvertedProfilesList()
    {
        DetectedProfiles.Clear();
        if (InspectionResult != null)
        {
            foreach (var p in InspectionResult.ConvertedProfiles)
            {
                DetectedProfiles.Add(p);
            }
        }
    }

    private async Task ExecuteMigrationAsync()
    {
        if (InspectionResult == null || DetectedProfiles.Count == 0)
        {
            RequestClose?.Invoke(false);
            return;
        }

        IsBusy = true;
        try
        {
            bool success = await _migrationService.ApplyMigrationAsync(InspectionResult, CreateBackup);
            if (success)
            {
                MessageBox.Show(
                    $"{DetectedProfiles.Count} profil(s) ont été importés avec succès dans NAS Connector.",
                    "Migration réussie",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                RequestClose?.Invoke(true);
            }
            else
            {
                MessageBox.Show("La migration a rencontré une erreur. Consultez le journal des événements.", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}

