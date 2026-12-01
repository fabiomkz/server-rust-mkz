using System.Diagnostics;

namespace ServerRustMKZ;

/// <summary>Tela de instalação (aparece quando o .exe é aberto fora da pasta de instalação).</summary>
public class SetupForm : Form
{
    readonly TextBox dirBox;
    readonly CheckBox chkDesktop, chkStart, chkOpen;
    readonly Label spaceLbl;
    readonly Button installBtn;

    public SetupForm()
    {
        Text = "SERVER RUST MKZ — Instalação";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(10f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(22);
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }

        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        // Cabeçalho com ícone
        var head = Theme.Row();
        head.WrapContents = false;
        var pic = new PictureBox { Size = new Size(72, 72), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 14, 0) };
        try { pic.Image = Icon.ExtractAssociatedIcon(Environment.ProcessPath)?.ToBitmap(); } catch { }
        head.Controls.Add(pic);
        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        titles.Controls.Add(Theme.Lbl("SERVER RUST MKZ", 20f, FontStyle.Bold, Theme.Accent));
        titles.Controls.Add(Theme.Lbl("Instalador — versão " + Installer.Version, 10f, FontStyle.Regular, Theme.Muted));
        head.Controls.Add(titles);
        col.Controls.Add(head);

        var cfg = AppConfig.Load();
        bool already = Installer.IsInstalled;

        col.Controls.Add(Theme.Wrap(
            "Este assistente instala o programa no seu computador e cria os atalhos. " +
            "Depois de aberto, o painel baixa o SteamCMD e o servidor do Rust (cerca de 10 GB) com um clique." +
            (already ? "\n\nO programa já está instalado. Instalar de novo atualiza o programa e mantém suas configurações." : ""),
            520, Theme.Text, 10f));

        col.Controls.Add(Theme.Lbl("Pasta onde o servidor vai ficar:", 10f, FontStyle.Bold));
        var dirRow = Theme.Row();
        dirRow.WrapContents = false;
        dirBox = Theme.Txt(400);
        dirBox.Text = cfg.ServerDir;
        dirBox.TextChanged += (s, e) => UpdateSpace();
        var browse = Theme.Btn("Procurar...");
        browse.Click += (s, e) =>
        {
            using var fb = new FolderBrowserDialog { Description = "Escolha a pasta do servidor", UseDescriptionForTitle = true };
            if (fb.ShowDialog(this) == DialogResult.OK)
                dirBox.Text = Path.Combine(fb.SelectedPath, "RustServerMKZ");
        };
        dirRow.Controls.Add(dirBox);
        dirRow.Controls.Add(browse);
        col.Controls.Add(dirRow);

        spaceLbl = Theme.Wrap("", 520);
        col.Controls.Add(spaceLbl);

        chkDesktop = Theme.Chk("Criar atalho na Área de Trabalho");
        chkStart = Theme.Chk("Criar atalho no Menu Iniciar");
        chkOpen = Theme.Chk("Abrir o SERVER RUST MKZ ao terminar");
        chkDesktop.Checked = chkStart.Checked = chkOpen.Checked = true;
        col.Controls.Add(chkDesktop);
        col.Controls.Add(chkStart);
        col.Controls.Add(chkOpen);

        var btnRow = Theme.Row();
        btnRow.Margin = new Padding(0, 14, 0, 0);
        installBtn = Theme.Btn(already ? "Atualizar / Reinstalar" : "Instalar", Theme.Accent, Color.White);
        installBtn.Click += (s, e) => DoInstall();
        var cancel = Theme.Btn("Cancelar");
        cancel.Click += (s, e) => Close();
        btnRow.Controls.Add(installBtn);
        btnRow.Controls.Add(cancel);
        col.Controls.Add(btnRow);

        Controls.Add(col);
        AcceptButton = installBtn;
        UpdateSpace();
    }

    void UpdateSpace()
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(dirBox.Text));
            var drive = new DriveInfo(root);
            double freeGb = drive.AvailableFreeSpace / 1024.0 / 1024 / 1024;
            spaceLbl.Text = $"Espaço livre em {root}  {freeGb:0} GB   (recomendado: 30 GB livres)";
            spaceLbl.ForeColor = freeGb < 30 ? Theme.Yellow : Theme.Muted;
        }
        catch
        {
            spaceLbl.Text = "Digite uma pasta válida, por exemplo C:\\RustServerMKZ";
            spaceLbl.ForeColor = Theme.Yellow;
        }
    }

    void DoInstall()
    {
        var dir = dirBox.Text.Trim();
        if (dir.Length < 4 || !Path.IsPathRooted(dir))
        {
            Dialogs.Warn(this, "Escolha uma pasta válida, por exemplo C:\\RustServerMKZ");
            return;
        }
        if (Installer.AppIsOpen())
        {
            Dialogs.Warn(this, "O SERVER RUST MKZ está aberto. Feche o programa e clique em Instalar de novo.");
            return;
        }
        try
        {
            installBtn.Enabled = false;
            Cursor = Cursors.WaitCursor;
            Installer.Install(dir, chkDesktop.Checked, chkStart.Checked);
            Cursor = Cursors.Default;
            Dialogs.Info(this, "SERVER RUST MKZ instalado com sucesso!" +
                (chkDesktop.Checked ? "\n\nO atalho está na sua Área de Trabalho." : ""));
            if (chkOpen.Checked)
                Process.Start(new ProcessStartInfo(Installer.InstalledExe) { UseShellExecute = true, WorkingDirectory = Installer.InstallDir });
            Close();
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            installBtn.Enabled = true;
            Dialogs.Warn(this, "Não consegui instalar:\n" + ex.Message);
        }
    }
}
