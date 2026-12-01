namespace ServerRustMKZ;

static class Theme
{
    public static readonly Color Bg = Color.FromArgb(20, 22, 26);
    public static readonly Color Panel = Color.FromArgb(30, 33, 39);
    public static readonly Color Panel2 = Color.FromArgb(44, 48, 56);
    public static readonly Color Side = Color.FromArgb(14, 16, 19);
    public static readonly Color ConsoleBg = Color.FromArgb(11, 12, 15);
    public static readonly Color Accent = Color.FromArgb(206, 90, 38);
    public static readonly Color AccentDark = Color.FromArgb(150, 62, 24);
    public static readonly Color Text = Color.FromArgb(232, 232, 232);
    public static readonly Color Muted = Color.FromArgb(150, 156, 164);
    public static readonly Color Green = Color.FromArgb(63, 185, 80);
    public static readonly Color Red = Color.FromArgb(229, 83, 75);
    public static readonly Color Yellow = Color.FromArgb(218, 165, 40);
    public static readonly Color Blue = Color.FromArgb(88, 166, 255);

    public static Font F(float size = 10f, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);
    public static readonly Font Mono = new("Consolas", 10f);

    public static Button Btn(string text, Color? back = null, Color? fore = null)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = back ?? Panel2,
            ForeColor = fore ?? Text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 5, 12, 5),
            Margin = new Padding(0, 4, 8, 4),
            Cursor = Cursors.Hand,
            Font = F(10f, FontStyle.Bold),
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(b.BackColor, 0.15f);
        return b;
    }

    public static Label Lbl(string text, float size = 10f, FontStyle style = FontStyle.Regular, Color? color = null)
        => new()
        {
            Text = text,
            AutoSize = true,
            Font = F(size, style),
            ForeColor = color ?? Text,
            Margin = new Padding(0, 6, 8, 4)
        };

    public static Label Wrap(string text, int width, Color? color = null, float size = 9.5f)
        => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            Font = F(size),
            ForeColor = color ?? Muted,
            Margin = new Padding(0, 4, 8, 6)
        };

    public static TextBox Txt(int width = 280)
        => new()
        {
            Width = width,
            BackColor = Panel2,
            ForeColor = Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = F(10.5f),
            Margin = new Padding(0, 4, 8, 4)
        };

    public static NumericUpDown Num(int min, int max, int value, int inc = 1, int width = 120)
        => new()
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Max(min, Math.Min(max, value)),
            Increment = inc,
            Width = width,
            BackColor = Panel2,
            ForeColor = Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = F(10.5f),
            Margin = new Padding(0, 4, 8, 4)
        };

    public static CheckBox Chk(string text)
        => new()
        {
            Text = text,
            AutoSize = true,
            ForeColor = Text,
            Font = F(10f),
            Margin = new Padding(0, 6, 12, 4)
        };

    public static FlowLayoutPanel Row()
        => new()
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 2, 0, 2),
            BackColor = Color.Transparent
        };

    public static FlowLayoutPanel Column()
        => new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent
        };

    /// <summary>Bloco com fundo escuro, título e conteúdo empilhado.</summary>
    public static FlowLayoutPanel Card(string title, int width)
    {
        var p = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Panel,
            Padding = new Padding(16, 12, 16, 14),
            Margin = new Padding(0, 8, 0, 8),
            MinimumSize = new Size(width, 0),
            MaximumSize = new Size(width, 0)
        };
        if (!string.IsNullOrEmpty(title))
            p.Controls.Add(Lbl(title, 11.5f, FontStyle.Bold, Accent));
        return p;
    }

    public static DataGridView Grid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Panel,
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            GridColor = Panel2,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 34
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Panel2;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Text;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Panel2;
        g.ColumnHeadersDefaultCellStyle.Font = F(10f, FontStyle.Bold);
        g.DefaultCellStyle.BackColor = Panel;
        g.DefaultCellStyle.ForeColor = Text;
        g.DefaultCellStyle.SelectionBackColor = AccentDark;
        g.DefaultCellStyle.SelectionForeColor = Color.White;
        g.DefaultCellStyle.Font = F(10f);
        g.RowTemplate.Height = 30;
        return g;
    }
}

/// <summary>Leva chamadas de threads de fundo para a thread da janela.</summary>
static class UiThread
{
    public static SynchronizationContext Ctx;

    public static void Post(Action a)
    {
        var c = Ctx;
        if (c == null) return;
        c.Post(_ => { try { a(); } catch { } }, null);
    }
}

static class Dialogs
{
    public static string Input(IWin32Window owner, string title, string prompt, string value = "")
    {
        using var f = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            Font = Theme.F(10f),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(14)
        };
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false
        };
        col.Controls.Add(Theme.Wrap(prompt, 420, Theme.Text, 10f));
        var tb = Theme.Txt(420);
        tb.Text = value ?? "";
        col.Controls.Add(tb);
        var row = Theme.Row();
        var ok = Theme.Btn("OK", Theme.Accent);
        ok.DialogResult = DialogResult.OK;
        var cancel = Theme.Btn("Cancelar");
        cancel.DialogResult = DialogResult.Cancel;
        row.Controls.Add(ok);
        row.Controls.Add(cancel);
        col.Controls.Add(row);
        f.Controls.Add(col);
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
    }

    public static bool Confirm(IWin32Window owner, string text, string title = "Confirmar")
        => MessageBox.Show(owner, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    public static void Info(IWin32Window owner, string text, string title = "SERVER RUST MKZ")
        => MessageBox.Show(owner, text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static void Warn(IWin32Window owner, string text, string title = "SERVER RUST MKZ")
        => MessageBox.Show(owner, text, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void OpenPath(string path)
    {
        try
        {
            if (!File.Exists(path)) Directory.CreateDirectory(path);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Não consegui abrir: " + path + "\n" + ex.Message);
        }
    }

    public static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }
}
