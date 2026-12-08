using System;
using System.Diagnostics;
using System.IO;
using System.Management;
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
                if (!IsNewer(tag, args[1]))
                {
                    return 0;
                }

                string msiUrl = FindAssetUrl(body, "NASConnector-Setup.msi");
                if (string.IsNullOrEmpty(msiUrl))
                {
                    // Pas de .msi trouve dans la release : on ne peut proposer d'installer
                    // automatiquement, on se contente de l'informer comme avant.
                    MessageBox.Show(
                        "Une version plus récente est publiée : " + tag + "." + Environment.NewLine +
                        "Cette installation continue. Téléchargez la nouvelle version séparément et vérifiez son éditeur avant de l'ouvrir.",
                        "NAS Connector",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return 0;
                }

                DialogResult choice = MessageBox.Show(
                    "Une version plus récente (" + tag + ") est disponible." + Environment.NewLine +
                    "L'installer maintenant à la place, puis ouvrir l'application ?",
                    "NAS Connector",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (choice != DialogResult.Yes)
                {
                    return 0;
                }

                string newMsiPath = Path.Combine(Path.GetTempPath(), "NASConnector-Setup-" + tag + ".msi");
                byte[] data = client.GetByteArrayAsync(msiUrl).GetAwaiter().GetResult();
                File.WriteAllBytes(newMsiPath, data);

                // On ne peut pas lancer un second msiexec pendant que celui-ci tourne encore
                // (erreur 1618, "une autre installation est en cours") : un script detache
                // attend que CETTE installation se termine (annulee juste apres, donc rapide)
                // avant de lancer la version plus recente, puis l'application une fois installee.
                int parentPid = GetParentProcessId();
                string scriptPath = Path.Combine(Path.GetTempPath(), "NASConnector-NewerVersion-" + Guid.NewGuid().ToString("N") + ".ps1");
                string script =
                    "Wait-Process -Id " + parentPid + " -ErrorAction SilentlyContinue" + Environment.NewLine +
                    "Start-Process msiexec.exe -ArgumentList '/i','" + newMsiPath.Replace("'", "''") + "' -Wait" + Environment.NewLine +
                    "$loc = (Get-ItemProperty 'HKCU:\\Software\\NAS Connector' -Name InstallLocation -ErrorAction SilentlyContinue).InstallLocation" + Environment.NewLine +
                    "if ($loc) { Start-Process (Join-Path $loc 'NASConnector.exe') }";
                File.WriteAllText(scriptPath, script);

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(startInfo);

                // Annule proprement cette installation (rien n'est encore copie a ce stade de
                // la sequence) : 1602 = ERROR_INSTALL_USEREXIT, l'equivalent d'un clic sur
                // Annuler, pris en charge nativement par Windows Installer.
                return 1602;
            }
        }
        catch
        {
            // Pas de réseau, ou dépôt encore absent : l'installation continue.
        }

        return 0;
    }

    private static int GetParentProcessId()
    {
        try
        {
            int pid = Process.GetCurrentProcess().Id;
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT ParentProcessId FROM Win32_Process WHERE ProcessId=" + pid))
            {
                foreach (ManagementObject result in searcher.Get())
                {
                    return Convert.ToInt32(result["ParentProcessId"]);
                }
            }
        }
        catch
        {
        }

        return 0;
    }

    private static string FindAssetUrl(string json, string assetName)
    {
        int nameIndex = json.IndexOf("\"" + assetName + "\"", StringComparison.OrdinalIgnoreCase);
        if (nameIndex < 0)
        {
            return null;
        }

        int urlMarker = json.IndexOf("\"browser_download_url\"", nameIndex, StringComparison.Ordinal);
        if (urlMarker < 0)
        {
            return null;
        }

        int start = json.IndexOf('"', json.IndexOf(':', urlMarker) + 1) + 1;
        int end = json.IndexOf('"', start);
        return start > 0 && end > start ? json.Substring(start, end - start) : null;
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
