using System;
using System.Net.Http;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[0]) || args[0].IndexOf('/') < 0)
        {
            return 0;
        }

        try
        {
            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(6);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("NASConnector-Setup");
                string repository = args[0].Trim().Trim('/');
                string body = client.GetStringAsync("https://api.github.com/repos/" + repository + "/releases/latest").GetAwaiter().GetResult();
                int marker = body.IndexOf("\"tag_name\"", StringComparison.Ordinal);
                if (marker < 0)
                {
                    return 0;
                }

                int start = body.IndexOf('"', body.IndexOf(':', marker) + 1) + 1;
                int end = body.IndexOf('"', start);
                string tag = body.Substring(start, end - start).Trim().TrimStart('v', 'V');
                if (IsNewer(tag, args[1]))
                {
                    MessageBox.Show(
                        "Une version plus récente est publiée : " + tag + "." + Environment.NewLine +
                        "Cette installation continue. Téléchargez la nouvelle version séparément et vérifiez son éditeur avant de l'ouvrir.",
                        "NAS Connector",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
        }
        catch
        {
            // Pas de réseau, ou dépôt encore absent : l'installation continue.
        }

        return 0;
    }

    private static bool IsNewer(string published, string current)
    {
        int pMajor;
        int pMinor;
        int pPatch;
        bool pBeta;
        int pBetaN;
        int cMajor;
        int cMinor;
        int cPatch;
        bool cBeta;
        int cBetaN;
        if (!TryParse(published, out pMajor, out pMinor, out pPatch, out pBeta, out pBetaN))
        {
            return false;
        }

        if (!TryParse(current, out cMajor, out cMinor, out cPatch, out cBeta, out cBetaN))
        {
            return false;
        }

        if (pMajor != cMajor) return pMajor > cMajor;
        if (pMinor != cMinor) return pMinor > cMinor;
        if (pPatch != cPatch) return pPatch > cPatch;
        if (pBeta == cBeta) return pBeta && pBetaN > cBetaN;
        return !pBeta && cBeta;
    }

    private static bool TryParse(string text, out int major, out int minor, out int patch, out bool beta, out int betaNumber)
    {
        major = 0;
        minor = 0;
        patch = 0;
        betaNumber = 0;
        beta = false;
        string core = (text ?? string.Empty).Trim();
        int marker = core.IndexOf("-beta.", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
        {
            if (!int.TryParse(core.Substring(marker + 6), out betaNumber) || betaNumber < 1)
            {
                return false;
            }

            beta = true;
            core = core.Substring(0, marker);
        }

        string[] parts = core.Split('.');
        if (parts.Length < 1 || parts.Length > 3 || !int.TryParse(parts[0], out major))
        {
            return false;
        }

        if (parts.Length > 1 && !int.TryParse(parts[1], out minor)) return false;
        if (parts.Length > 2 && !int.TryParse(parts[2], out patch)) return false;
        return true;
    }
}
