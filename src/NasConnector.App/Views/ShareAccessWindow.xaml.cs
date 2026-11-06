using System.Net.Sockets;
using System.Security;
using System.Windows;
using NasConnector.Core.Services;

namespace NasConnector.App.Views;

public partial class ShareAccessWindow : Window
{
    private readonly INetworkDiagnosticService _diagnosticService;
    private readonly ISmbService _smbService;

    public string? ChosenShare { get; private set; }

    public ShareAccessWindow(string server, INetworkDiagnosticService diagnosticService, ISmbService smbService)
    {
        InitializeComponent();
        ServerBox.Text = server;
        _diagnosticService = diagnosticService;
        _smbService = smbService;
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        string server = ServerBox.Text.Trim();
        string user = UserBox.Text.Trim();
        if (server.Length == 0 || user.Length == 0 || PasswordBox.SecurePassword.Length == 0)
        {
            ResultText.Text = "Renseignez le serveur, le nom d'utilisateur et le mot de passe, puis cliquez à nouveau.";
            return;
        }

        ResultText.Text = "Test du port 445…";
        bool open = await _diagnosticService.TestSmbPortAsync(server, 1500);
        if (!open)
        {
            ResultText.Text = "Le serveur ne répond pas sur le port SMB. Aucun partage n'a été demandé.";
            return;
        }

        ResultText.Text = "Port ouvert. Lecture des partages…";
        using SecureString password = PasswordBox.SecurePassword.Copy();
        try
        {
            ShareBrowseResult result = await _smbService.BrowseSharesAsync(server, user, password);
            ResultText.Text = result.Message;
            ShareList.ItemsSource = result.ShareNames;
        }
        catch (SocketException)
        {
            ResultText.Text = "La connexion a été interrompue. Aucun lecteur n'a été ajouté.";
        }
    }

    private void Use_Click(object sender, RoutedEventArgs e)
    {
        if (ShareList.SelectedItem is not string share)
        {
            ResultText.Text = "Sélectionnez un partage dans la liste.";
            return;
        }

        ChosenShare = share;
        DialogResult = true;
    }
}
