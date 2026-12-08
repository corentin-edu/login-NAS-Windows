using System.Windows;
using NasConnector.App.ViewModels;

namespace NasConnector.App.Views;

public partial class ConnectDialog : Window
{
    private readonly ConnectDialogViewModel _viewModel;

    public ConnectDialog(ConnectDialogViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _viewModel.RequestClose += (success) =>
        {
            DialogResult = success;
            Close();
        };

        // Bloque Annuler/X/Alt+F4 pendant IsBusy : fermer la fenetre disposerait le
        // SecureString pendant qu'ExecuteConnectAsync() l'utilise encore.
        Closing += (s, e) =>
        {
            if (_viewModel.IsBusy)
            {
                e.Cancel = true;
            }
        };

        Closed += (s, e) => _viewModel.Dispose();

        Loaded += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(TxtUsername.Text))
            {
                TxtUsername.Focus();
            }
            else
            {
                PbPassword.Focus();
            }
        };
    }

    private void PbPassword_PasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.SetPassword(PbPassword.SecurePassword);
    }
}

