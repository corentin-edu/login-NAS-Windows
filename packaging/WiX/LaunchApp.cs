using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        try
        {
            string installLocation = Registry.GetValue(@"HKEY_CURRENT_USER\Software\NAS Connector", "InstallLocation", null) as string;
            if (string.IsNullOrWhiteSpace(installLocation))
            {
                return 0;
            }

            string exePath = Path.Combine(installLocation, "NASConnector.exe");
            if (!File.Exists(exePath))
            {
                return 0;
            }

            DialogResult answer = MessageBox.Show(
                "Installation terminée. Ouvrir NAS Connector maintenant ?",
                "NAS Connector",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer == DialogResult.Yes)
            {
                Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
            }
        }
        catch
        {
            // L'installation a deja reussi a ce stade : ne jamais faire echouer le setup pour ca.
        }

        return 0;
    }
}
