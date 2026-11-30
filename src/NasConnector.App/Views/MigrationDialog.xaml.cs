using System.Windows;
using NasConnector.App.ViewModels;

namespace NasConnector.App.Views;

public partial class MigrationDialog : Window
{
    private readonly MigrationViewModel _viewModel;

    public MigrationDialog(MigrationViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _viewModel.RequestClose += (migrated) =>
        {
            DialogResult = migrated;
            Close();
        };
    }
}

