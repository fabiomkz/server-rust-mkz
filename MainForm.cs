namespace ServerRustMKZ;

public class PageBase : UserControl
{
    protected ServerManager S => ServerManager.I;
    protected readonly FlowLayoutPanel Body;

    public PageBase(string title, string subtitle = null, bool scrollBody = true)
    {
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(10f);
        Dock = DockStyle.Fill;
        Padding = new Padding(26, 18, 26, 12);

        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, 6)
        };
        header.Controls.Add(Theme.Lbl(title, 18f, FontStyle.Bold));
        if (!string.IsNullOrEmpty(subtitle))
            header.Controls.Add(Theme.Lbl(subtitle, 9.5f, FontStyle.Regular, Theme.Muted));

        if (scrollBody)
        {
            Body = Theme.Column();
            Controls.Add(Body);
        }
        Controls.Add(header);
        Body?.BringToFront();
    }

    /// <summary>Chamado sempre que a aba é aberta.</summary>
    public virtual void OnPageShown() { }

    protected static void Post(Action a) => UiThread.Post(a);
}

public class MainForm : Form
{
    readonly ServerManager S = ServerManager.I;
    readonly Panel content;
    readonly FlowLayoutPanel nav;
    readonly Label statusDot, statusText;
    readonly Panel progPanel;
    readonly Label progLabel;
    readonly ProgressBar progBar;
    readonly Dictionary<Button, PageBase> pages = new();
    Button activeBtn;
    bool closingConfirmed;

    public MainForm()
    {
        Text = "SERVER RUST MKZ";
        Size = new Size(1220, 780);
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(10f);
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }

        // ---------- barra lateral
        var side = new Panel { Dock = DockStyle.Left, Width = 230, BackColor = Theme.Side };
        nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 16, 12, 12),
            BackColor = Theme.Side
        };

        var logoRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(4, 0, 0, 14) };
        var pic = new PictureBox { Size = new Size(46, 46), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 10, 0) };
        try { pic.Image = Icon.ExtractAssociatedIcon(Environment.ProcessPath)?.ToBitmap(); } catch { }
        logoRow.Controls.Add(pic);
        var logoText = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        var l1 = Theme.Lbl("SERVER RUST", 12.5f, FontStyle.Bold);
        l1.Margin = new Padding(0, 2, 0, 0);
        var l2 = Theme.Lbl("MKZ", 12.5f, FontStyle.Bold, Theme.Accent);
        l2.Margin = new Padding(0, 0, 0, 0);
        logoText.Controls.Add(l1);
        logoText.Controls.Add(l2);
        logoRow.Controls.Add(logoText);
        nav.Controls.Add(logoRow);

        var statusRow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            BackColor = Theme.Panel,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 16),
            MinimumSize = new Size(204, 0)
        };
        statusDot = Theme.Lbl("●", 12f, FontStyle.Bold, Theme.Muted);
        statusDot.Margin = new Padding(0, 2, 4, 0);
        statusText = Theme.Lbl("Desligado", 10.5f, FontStyle.Bold);
        statusText.Margin = new Padding(0, 4, 0, 0);
        statusRow.Controls.Add(statusDot);
        statusRow.Controls.Add(statusText);
        nav.Controls.Add(statusRow);

        side.Controls.Add(nav);

        // ---------- conteúdo
        content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };

        progPanel = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = Theme.Panel, Visible = false, Padding = new Padding(16, 6, 16, 8) };
        progLabel = new Label { Dock = DockStyle.Top, Height = 20, ForeColor = Theme.Text, Font = Theme.F(9.5f, FontStyle.Bold) };
        progBar = new ProgressBar { Dock = DockStyle.Bottom, Height = 16, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30 };
        progPanel.Controls.Add(progBar);
        progPanel.Controls.Add(progLabel);

        Controls.Add(content);
        Controls.Add(progPanel);
        Controls.Add(side);
        content.BringToFront();

        // ---------- páginas
        AddPage("  Painel", new DashboardPage());
        AddPage("  Console", new ConsolePage());
        AddPage("  Jogadores", new PlayersPage());
        AddPage("  Mapa", new MapPage());
        AddPage("  Plugins", new PluginsPage());
        AddPage("  Admins", new AdminsPage());
        AddPage("  Configurações", new SettingsPage());
        AddPage("  Sistema", new SystemPage());

        S.StateChanged += () => UiThread.Post(UpdateStatus);
        S.Progress += (t, p) => UiThread.Post(() => ShowProgress(t, p));
    }

    void AddPage(string text, PageBase page)
    {
        var b = new Button
        {
            Text = text,
            TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Side,
            ForeColor = Theme.Text,
            Font = Theme.F(10.5f, FontStyle.Bold),
            Size = new Size(204, 40),
            Margin = new Padding(0, 0, 0, 4),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Panel;
        b.Click += (s, e) => ShowPage(b);
        nav.Controls.Add(b);
        page.Visible = false;
        content.Controls.Add(page);
        pages[b] = page;
    }

    void ShowPage(Button b)
    {
        if (activeBtn != null)
        {
            activeBtn.BackColor = Theme.Side;
            activeBtn.ForeColor = Theme.Text;
        }
        activeBtn = b;
        b.BackColor = Theme.AccentDark;
        b.ForeColor = Color.White;
        foreach (var kv in pages) kv.Value.Visible = kv.Key == b;
        pages[b].OnPageShown();
    }

    public void ShowPageByName(string name)
    {
        var b = pages.Keys.FirstOrDefault(k => k.Text.Trim() == name);
        if (b != null) ShowPage(b);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        UiThread.Ctx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        S.Init();
        ShowPage(pages.Keys.First());
        UpdateStatus();

        if (!S.IsInstalled)
        {
            BeginInvoke(new Action(async () =>
            {
                if (Dialogs.Confirm(this,
                        "Bem-vindo ao SERVER RUST MKZ!\n\nO servidor do Rust ainda não foi baixado.\n" +
                        "Quer baixar agora? (cerca de 10 GB — pode levar alguns minutos)", "Primeira vez"))
                {
                    ShowPageByName("Console");
                    await S.InstallOrUpdateAsync();
                    ShowPageByName("Painel");
                }
            }));
        }
    }

    void UpdateStatus()
    {
        (string text, Color color) = S.State switch
        {
            ServerState.NotInstalled => ("Não instalado", Theme.Muted),
            ServerState.Stopped => ("Desligado", Theme.Red),
            ServerState.Starting => ("Ligando...", Theme.Yellow),
            ServerState.Running => ("Online", Theme.Green),
            ServerState.Stopping => ("Desligando...", Theme.Yellow),
            ServerState.Updating => ("Instalando...", Theme.Blue),
            _ => ("—", Theme.Muted)
        };
        statusText.Text = text;
        statusDot.ForeColor = color;
        Text = "SERVER RUST MKZ — " + text;
    }

    void ShowProgress(string text, double pct)
    {
        if (text == null)
        {
            progPanel.Visible = false;
            return;
        }
        progPanel.Visible = true;
        if (pct < 0)
        {
            progBar.Style = ProgressBarStyle.Marquee;
            progLabel.Text = text;
        }
        else
        {
            progBar.Style = ProgressBarStyle.Continuous;
            progBar.Value = (int)Math.Max(0, Math.Min(100, pct));
            progLabel.Text = $"{text}  {pct:0.0}%";
        }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        if (closingConfirmed || !S.IsProcessAlive)
        {
            base.OnFormClosing(e);
            return;
        }
        e.Cancel = true;
        var r = MessageBox.Show(this,
            "O servidor está ligado.\n\nSim = salvar, desligar o servidor e fechar\n" +
            "Não = fechar só o painel (o servidor continua ligado; ao abrir de novo o painel reconecta)\n" +
            "Cancelar = voltar",
            "Fechar o SERVER RUST MKZ", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return;
        if (r == DialogResult.Yes)
        {
            Enabled = false;
            Text = "SERVER RUST MKZ — desligando o servidor...";
            await S.StopAsync();
        }
        closingConfirmed = true;
        Close();
    }
}
