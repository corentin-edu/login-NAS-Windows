namespace NasConnector.Setup;

internal enum WizardMode
{
    Setup,
    Update,
    Maintenance,
    Uninstall
}

internal sealed class SetupWizardForm : Form
{
    private readonly WizardMode _mode;
    private readonly List<string> _pages = new();
    private int _index;
    private string _choice = "install";
    private readonly Label _title = new() { AutoSize = false, Height = 36, Dock = DockStyle.Top, Font = new Font("Segoe UI", 16, FontStyle.Bold) };
    private readonly Label _text = new() { AutoSize = false, Dock = DockStyle.Top, Height = 88 };
    private readonly Panel _body = new() { Dock = DockStyle.Fill };
    private readonly Button _back = new() { Text = "Précédent", Width = 110 };
    private readonly Button _next = new() { Text = "Suivant", Width = 110 };
    private readonly Button _cancel = new() { Text = "Annuler", Width = 110 };
    private readonly TextBox _path = new() { Width = 420 };
    private readonly CheckBox _desktop = new() { Text = "Créer un raccourci sur le Bureau", AutoSize = true };
    private readonly CheckBox _deleteData = new() { Text = "Supprimer aussi mes profils et réglages locaux", AutoSize = true };
    private readonly ProgressBar _progress = new() { Width = 460, Height = 22, Style = ProgressBarStyle.Marquee };
    private readonly Label _progressText = new() { AutoSize = false, Height = 48, Width = 460 };
    private readonly RadioButton _modify = new() { Text = "Modifier l'emplacement et les raccourcis", AutoSize = true, Checked = true };
    private readonly RadioButton _repair = new() { Text = "Réparer les fichiers du programme", AutoSize = true };
    private readonly RadioButton _remove = new() { Text = "Désinstaller NAS Connector", AutoSize = true };

    public SetupWizardForm(WizardMode mode)
    {
        _mode = mode;
        Text = "Installation de NAS Connector";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 420);
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(24);

        if (mode == WizardMode.Uninstall)
        {
            _pages.AddRange(new[] { "uninstall", "progress", "finish" });
            _choice = "uninstall";
        }
        else if (mode == WizardMode.Maintenance)
        {
            _pages.Add("maintenance");
        }
        else if (mode == WizardMode.Update)
        {
            _pages.AddRange(new[] { "welcome", "disk", "progress", "finish" });
            _choice = "update";
        }
        else
        {
            _pages.AddRange(new[] { "welcome", "location", "disk", "options", "progress", "finish" });
        }

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(_title, 0, 0);
        layout.Controls.Add(_text, 0, 1);
        layout.Controls.Add(_body, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 48
        };
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_next);
        buttons.Controls.Add(_back);
        _back.Click += (_, _) => ShowStep(-1);
        _next.Click += async (_, _) => await MoveNextAsync();
        _cancel.Click += (_, _) => Close();

        Controls.Add(layout);
        Controls.Add(buttons);
        ShowPage();
    }

    private Task MoveNextAsync()
    {
        string page = _pages[_index];
        if (page == "maintenance")
        {
            _choice = _remove.Checked ? "uninstall" : _repair.Checked ? "repair" : "modify";
            _pages.RemoveRange(1, Math.Max(0, _pages.Count - 1));
            if (_choice == "uninstall")
            {
                _pages.AddRange(new[] { "uninstall", "progress", "finish" });
            }
            else if (_choice == "repair")
            {
                _pages.AddRange(new[] { "disk", "progress", "finish" });
            }
            else
            {
                _pages.AddRange(new[] { "location", "disk", "options", "progress", "finish" });
            }
        }
        else if (page == "disk")
        {
            string target = _choice is "repair" or "update" ? InstallOperations.DefaultDirectory() : _path.Text;
            if (!InstallOperations.TryGetFreeSpace(target, out long available))
            {
                MessageBox.Show("Impossible de lire l'espace disponible à cet emplacement.", InstallOperations.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return Task.CompletedTask;
            }

            long required = InstallOperations.RequiredBytes();
            if (available < required)
            {
                MessageBox.Show(
                    $"Espace insuffisant.{Environment.NewLine}Disponible : {available / 1024 / 1024} Mo{Environment.NewLine}Nécessaire : {required / 1024 / 1024} Mo",
                    InstallOperations.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return Task.CompletedTask;
            }
        }
        else if (page == "location" && string.IsNullOrWhiteSpace(_path.Text))
        {
            MessageBox.Show("Choisissez un dossier d'installation.", InstallOperations.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return Task.CompletedTask;
        }

        ShowStep(1);
        return Task.CompletedTask;
    }

    private async Task ContinueAfterProgressAsync()
    {
        await RunWorkAsync();
        ShowStep(1);
    }

    private async Task RunWorkAsync()
    {
        _next.Enabled = false;
        _back.Enabled = false;
        _cancel.Enabled = false;
        var progress = new Progress<string>(value => _progressText.Text = value);
        try
        {
            if (_choice == "uninstall")
            {
                InstallOperations.UninstallConfirmed(_deleteData.Checked);
            }
            else if (_choice == "repair")
            {
                InstallOperations.RepairFiles(progress);
            }
            else
            {
                if (_choice == "update")
                {
                    InstallOperations.EnsureNewerThanInstalled();
                }

                string dir = string.IsNullOrWhiteSpace(_path.Text) ? InstallOperations.DefaultDirectory() : _path.Text.Trim();
                InstallOperations.InstallTo(dir, _desktop.Checked, progress);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, InstallOperations.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            _choice = "failed";
        }
        finally
        {
            _cancel.Enabled = true;
        }

        await Task.CompletedTask;
    }

    private void ShowStep(int delta)
    {
        int next = _index + delta;
        if (next < 0)
        {
            return;
        }

        if (next >= _pages.Count)
        {
            Close();
            return;
        }

        _index = next;
        ShowPage();
    }

    private void ShowPage()
    {
        _body.Controls.Clear();
        string page = _pages[_index];
        _back.Enabled = _index > 0 && page is not "progress" and not "finish";
        _next.Enabled = true;
        _next.Text = _index == _pages.Count - 1 ? "Fermer" : page == "progress" ? "Continuer" : "Suivant";
        _cancel.Enabled = page != "finish";

        switch (page)
        {
            case "welcome":
                _title.Text = "Bienvenue";
                _text.Text = _mode == WizardMode.Update
                    ? $"Cette mise à jour installe NAS Connector {Program.PackageVersion}. La version déjà présente est {InstallOperations.InstalledVersionText() ?? "inconnue"}. Vos profils restent sur ce PC."
                    : $"Cet assistant installe NAS Connector {Program.PackageVersion}, une application Windows pour connecter vos partages réseau. Aucun serveur n'est prérempli.";
                break;
            case "maintenance":
                _title.Text = "Modifier, réparer ou désinstaller";
                _text.Text = $"NAS Connector {InstallOperations.InstalledVersionText() ?? Program.PackageVersion} est déjà inscrit dans les applications Windows. Choisissez une action. Rien n'est effacé tant que vous ne confirmez pas la désinstallation.";
                var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
                stack.Controls.Add(_modify);
                stack.Controls.Add(_repair);
                stack.Controls.Add(_remove);
                _body.Controls.Add(stack);
                break;
            case "disk":
                _title.Text = "Espace disque";
                long required = InstallOperations.RequiredBytes();
                string target = _choice is "repair" or "update" ? InstallOperations.DefaultDirectory() : (_path.Text.Length == 0 ? InstallOperations.DefaultDirectory() : _path.Text);
                InstallOperations.TryGetFreeSpace(target, out long available);
                _text.Text = $"Emplacement vérifié : {target}{Environment.NewLine}Espace disponible : {available / 1024 / 1024} Mo{Environment.NewLine}Espace nécessaire : {required / 1024 / 1024} Mo";
                break;
            case "location":
                _title.Text = "Emplacement";
                _text.Text = "Le programme est installé dans votre dossier personnel. Les profils NAS sont enregistrés à part, dans les données de l'application.";
                if (_path.Text.Length == 0)
                {
                    _path.Text = InstallOperations.DefaultDirectory();
                }

                var location = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
                location.Controls.Add(_path);
                var browse = new Button { Text = "Parcourir…", Width = 110 };
                browse.Click += (_, _) =>
                {
                    using var dialog = new FolderBrowserDialog { SelectedPath = _path.Text };
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        _path.Text = dialog.SelectedPath;
                    }
                };
                location.Controls.Add(browse);
                _body.Controls.Add(location);
                break;
            case "options":
                _title.Text = "Raccourcis";
                _text.Text = "Un raccourci est toujours créé dans le menu Démarrer, afin que la recherche Windows trouve NAS Connector. Le raccourci du Bureau est facultatif.";
                _body.Controls.Add(_desktop);
                break;
            case "uninstall":
                _title.Text = "Désinstallation";
                _text.Text = "Le programme et ses raccourcis vont être retirés. Cochez la case seulement si vous voulez aussi effacer les profils et les réglages enregistrés sur ce PC.";
                _deleteData.Checked = false;
                _body.Controls.Add(_deleteData);
                _next.Text = "Désinstaller";
                break;
            case "progress":
                _title.Text = "Installation";
                _text.Text = "Patientez pendant la copie des fichiers. NAS Connector n'est pas lancé et aucun serveur n'est contacté.";
                var progress = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
                progress.Controls.Add(_progress);
                progress.Controls.Add(_progressText);
                _body.Controls.Add(progress);
                _next.Enabled = false;
                _back.Enabled = false;
                BeginInvoke(new MethodInvoker(() => { _ = ContinueAfterProgressAsync(); }));
                break;
            default:
                _title.Text = _choice == "failed" ? "Installation interrompue" : "Terminé";
                _text.Text = _choice switch
                {
                    "failed" => "L'opération n'a pas abouti. Aucun profil n'a été envoyé ailleurs.",
                    "uninstall" => _deleteData.Checked
                        ? "NAS Connector a été désinstallé et les profils locaux ont été supprimés."
                        : "NAS Connector a été désinstallé. Vos profils et réglages locaux ont été conservés.",
                    "repair" => "Les fichiers du programme ont été restaurés. Vos profils n'ont pas été modifiés.",
                    _ => $"NAS Connector {Program.PackageVersion} est prêt. Ouvrez-le depuis le menu Démarrer. Le premier lancement ne contient aucun profil."
                };
                _next.Text = "Fermer";
                _cancel.Enabled = false;
                break;
        }
    }
}
