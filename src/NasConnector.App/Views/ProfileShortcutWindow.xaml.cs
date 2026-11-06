using System.IO;
using System.Windows;
using NasConnector.Core.Models;

namespace NasConnector.App.Views;

public partial class ProfileShortcutWindow : Window
{
    private readonly NasProfile _profile;

    public ProfileShortcutWindow(NasProfile profile)
    {
        InitializeComponent();
        _profile = profile;
        Intro.Text = $"Le raccourci lancera NAS Connector pour « {profile.Name} ». Il ne modifie pas le profil par défaut.";
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            ResultText.Text = "L'emplacement de l'application est introuvable.";
            return;
        }

        string action = ConnectOption.IsChecked == true ? "connect" : SharesOption.IsChecked == true ? "shares" : "show";
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string path = Path.Combine(desktop, $"NAS Connector - {_profile.Name}.lnk");
        try
        {
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                ResultText.Text = "Windows n'a pas fourni le composant de raccourci.";
                return;
            }

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(path);
            shortcut.TargetPath = exe;
            shortcut.Arguments = $"--profile {_profile.Id:D} --action {action}";
            shortcut.WorkingDirectory = Path.GetDirectoryName(exe);
            shortcut.Description = "NAS Connector";
            shortcut.Save();
            ResultText.Text = "Raccourci créé sur le Bureau. Il ne contient pas de mot de passe.";
        }
        catch (Exception ex)
        {
            ResultText.Text = ex.Message;
        }
    }
}
