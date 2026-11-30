using System;
using System.IO;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NASConnector");
        if (!Directory.Exists(folder))
        {
            return 0;
        }

        DialogResult answer = MessageBox.Show(
            "NAS Connector va être désinstallé." + Environment.NewLine + Environment.NewLine +
            "Supprimer aussi les profils et réglages enregistrés pour ce compte Windows ?" + Environment.NewLine + Environment.NewLine +
            "Non : ils sont conservés. Aucun fichier n'est effacé sans cette confirmation.",
            "Désinstallation de NAS Connector",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);

        if (answer != DialogResult.Yes)
        {
            return 0;
        }

        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Les profils n'ont pas pu être supprimés. Ils sont toujours dans :" + Environment.NewLine + folder + Environment.NewLine + Environment.NewLine + ex.Message,
                "Désinstallation de NAS Connector",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        return 0;
    }
}
