using System.Collections.Concurrent;

namespace ServerRustMKZ;

public class ConsolePage : PageBase
{
    readonly RichTextBox box;
    readonly TextBox input;
    readonly CheckBox autoScroll;
    readonly ConcurrentQueue<(string text, Color color)> queue = new();
    readonly System.Windows.Forms.Timer flushTimer;
    readonly List<string> history = new();
    int historyPos = -1;

    public ConsolePage() : base("Console", "Tudo o que o servidor mostra aparece aqui. Digite comandos embaixo.", false)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg
        };
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        box = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.Text,
            Font = Theme.Mono,
            BorderStyle = BorderStyle.None,
            DetectUrls = false,
            WordWrap = true,
            HideSelection = false,
            Margin = new Padding(0, 0, 0, 8)
        };
        grid.Controls.Add(box, 0, 0);

        var bottom = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        var inRow = Theme.Row();
        inRow.WrapContents = false;
        var prompt = Theme.Lbl(">", 12f, FontStyle.Bold, Theme.Accent);
        input = Theme.Txt(640);
        input.Font = Theme.Mono;
        input.KeyDown += OnInputKey;
        var send = Theme.Btn("Enviar", Theme.Accent, Color.White);
        send.Click += async (s, e) => await SendCurrent();
        inRow.Controls.Add(prompt);
        inRow.Controls.Add(input);
        inRow.Controls.Add(send);
        bottom.Controls.Add(inRow);

        var quick = Theme.Row();
        quick.Controls.Add(Theme.Lbl("Rápidos:", 9.5f, FontStyle.Regular, Theme.Muted));
        AddQuick(quick, "Salvar mundo", "server.save");
        AddQuick(quick, "Status", "status");
        AddQuick(quick, "Info", "serverinfo");
        AddQuick(quick, "Plugins", "oxide.plugins");
        AddQuick(quick, "Dia (12h)", "env.time 12");
        var say = Theme.Btn("Mensagem p/ todos");
        say.Click += async (s, e) =>
        {
            var msg = Dialogs.Input(FindForm(), "Mensagem", "Texto que aparece no chat para todos:");
            if (!string.IsNullOrWhiteSpace(msg)) await Run($"say \"{msg.Replace("\"", "'")}\"");
        };
        quick.Controls.Add(say);
        var clear = Theme.Btn("Limpar tela");
        clear.Click += (s, e) => box.Clear();
        quick.Controls.Add(clear);
        var openLog = Theme.Btn("Abrir pasta de logs");
        openLog.Click += (s, e) => Dialogs.OpenPath(S.LogDir);
        quick.Controls.Add(openLog);
        autoScroll = Theme.Chk("Rolar automaticamente");
        autoScroll.Checked = true;
        quick.Controls.Add(autoScroll);
        bottom.Controls.Add(quick);

        grid.Controls.Add(bottom, 0, 1);
        Controls.Add(grid);
        grid.BringToFront();

        flushTimer = new System.Windows.Forms.Timer { Interval = 200 };
        flushTimer.Tick += (s, e) => Flush();
        flushTimer.Start();

        S.LogLine += line => queue.Enqueue((line, ColorFor(line)));
    }

    void AddQuick(FlowLayoutPanel row, string text, string cmd)
    {
        var b = Theme.Btn(text);
        b.Font = Theme.F(9f, FontStyle.Bold);
        b.Click += async (s, e) => await Run(cmd);
        row.Controls.Add(b);
    }

    static Color ColorFor(string line)
    {
        if (line.StartsWith("[MKZ]")) return Theme.Accent;
        if (line.StartsWith("[SteamCMD]")) return Theme.Muted;
        var l = line.ToLowerInvariant();
        if (l.Contains("exception") || l.Contains("error") || l.Contains("failed")) return Theme.Red;
        if (l.Contains("warning")) return Theme.Yellow;
        if (l.Contains("[chat]")) return Theme.Blue;
        if (l.Contains(" joined [") || l.Contains("has spawned") || l.Contains("loaded plugin")) return Theme.Green;
        if (l.Contains("disconnecting") || l.Contains("kicked")) return Color.FromArgb(200, 170, 120);
        return Theme.Text;
    }

    public void Append(string text, Color color) => queue.Enqueue((text, color));

    void Flush()
    {
        if (queue.IsEmpty) return;
        int n = 0;
        box.SuspendLayout();
        while (n < 400 && queue.TryDequeue(out var item))
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionColor = item.color;
            box.AppendText(item.text + "\n");
            n++;
        }
        if (box.Lines.Length > 6000)
        {
            int cut = box.GetFirstCharIndexFromLine(1500);
            if (cut > 0)
            {
                box.ReadOnly = false;
                box.Select(0, cut);
                box.SelectedText = "";
                box.ReadOnly = true;
            }
        }
        box.ResumeLayout();
        if (autoScroll.Checked)
        {
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }
    }

    void OnInputKey(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            _ = SendCurrent();
        }
        else if (e.KeyCode == Keys.Up && history.Count > 0)
        {
            e.SuppressKeyPress = true;
            historyPos = historyPos <= 0 ? history.Count - 1 : historyPos - 1;
            input.Text = history[historyPos];
            input.SelectionStart = input.TextLength;
        }
        else if (e.KeyCode == Keys.Down && history.Count > 0)
        {
            e.SuppressKeyPress = true;
            historyPos = historyPos >= history.Count - 1 ? 0 : historyPos + 1;
            input.Text = history[historyPos];
            input.SelectionStart = input.TextLength;
        }
    }

    async Task SendCurrent()
    {
        var cmd = input.Text.Trim();
        if (cmd.Length == 0) return;
        history.Remove(cmd);
        history.Add(cmd);
        historyPos = -1;
        input.Clear();
        await Run(cmd);
    }

    async Task Run(string cmd)
    {
        if (!S.RconReady)
        {
            Append("[MKZ] O servidor ainda não está pronto para receber comandos (espere ficar Online).", Theme.Yellow);
            return;
        }
        Append("> " + cmd, Theme.Accent);
        var resp = await S.Command(cmd);
        if (!string.IsNullOrWhiteSpace(resp))
            foreach (var l in resp.Replace("\r\n", "\n").Split('\n'))
                if (l.Trim().Length > 0) Append(l, Theme.Blue);
    }

    public override void OnPageShown()
    {
        input.Focus();
        if (autoScroll.Checked)
        {
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }
    }
}
