namespace ServerRustMKZ;

public class PlayersPage : PageBase
{
    readonly DataGridView grid;
    readonly Label info;

    public PlayersPage() : base("Jogadores", "Quem está online agora (atualiza sozinho a cada 6 segundos)", false)
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var actions = Theme.Row();
        actions.Dock = DockStyle.Fill;
        var bKick = Theme.Btn("Expulsar");
        var bBan = Theme.Btn("Banir", Theme.Red, Color.White);
        var bAdmin = Theme.Btn("Dar admin", Theme.Accent, Color.White);
        var bCopy = Theme.Btn("Copiar SteamID");
        var bUnban = Theme.Btn("Desbanir SteamID...");
        bKick.Click += async (s, e) => await Kick();
        bBan.Click += async (s, e) => await Ban();
        bAdmin.Click += async (s, e) => await MakeAdmin();
        bCopy.Click += (s, e) =>
        {
            var p = Selected();
            if (p != null) try { Clipboard.SetText(p.Value.id); } catch { }
        };
        bUnban.Click += async (s, e) =>
        {
            var id = Dialogs.Input(FindForm(), "Desbanir", "SteamID64 do jogador para desbanir:");
            if (string.IsNullOrWhiteSpace(id)) return;
            if (!await Need()) return;
            await S.Command($"unban {id.Trim()}");
            await S.Command("server.writecfg");
            Dialogs.Info(FindForm(), "Pronto, desbanido.");
        };
        actions.Controls.AddRange(new Control[] { bKick, bBan, bAdmin, bCopy, bUnban });
        table.Controls.Add(actions, 0, 0);

        grid = Theme.Grid();
        grid.Columns.Add("name", "Nome");
        grid.Columns.Add("id", "SteamID64");
        grid.Columns.Add("ping", "Ping");
        grid.Columns.Add("time", "Tempo online");
        grid.Columns.Add("ip", "Endereço");
        grid.Columns["name"].FillWeight = 160;
        grid.Columns["id"].FillWeight = 140;
        grid.Columns["ping"].FillWeight = 50;
        grid.Columns["time"].FillWeight = 70;
        grid.Columns["ip"].FillWeight = 110;
        grid.Margin = new Padding(0, 8, 0, 8);
        table.Controls.Add(grid, 0, 1);

        info = Theme.Lbl("Servidor desligado.", 9.5f, FontStyle.Regular, Theme.Muted);
        table.Controls.Add(info, 0, 2);

        Controls.Add(table);
        table.BringToFront();

        S.PlayersUpdated += list => Post(() => Fill(list));
    }

    void Fill(List<PlayerInfo> list)
    {
        var sel = Selected()?.id;
        grid.Rows.Clear();
        foreach (var p in list)
        {
            var t = TimeSpan.FromSeconds(p.ConnectedSeconds);
            int i = grid.Rows.Add(p.Name, p.SteamId, p.Ping,
                t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{t.Minutes}m {t.Seconds:00}s",
                p.Address);
            if (p.SteamId == sel) grid.Rows[i].Selected = true;
        }
        if (sel == null) grid.ClearSelection();
        info.Text = !S.IsProcessAlive ? "Servidor desligado."
            : list.Count == 0 ? "Nenhum jogador online." : $"{list.Count} jogador(es) online.";
    }

    (string name, string id)? Selected()
    {
        if (grid.SelectedRows.Count == 0) return null;
        var r = grid.SelectedRows[0];
        return (r.Cells["name"].Value?.ToString() ?? "", r.Cells["id"].Value?.ToString() ?? "");
    }

    async Task<bool> Need()
    {
        if (S.RconReady) return true;
        Dialogs.Warn(FindForm(), "O servidor precisa estar Online.");
        await Task.CompletedTask;
        return false;
    }

    async Task Kick()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um jogador na lista."); return; }
        if (!await Need()) return;
        var motivo = Dialogs.Input(FindForm(), "Expulsar", $"Motivo para expulsar {p.Value.name}:", "Expulso pelo admin");
        if (motivo == null) return;
        await S.Command($"kick {p.Value.id} \"{motivo.Replace("\"", "'")}\"");
    }

    async Task Ban()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um jogador na lista."); return; }
        if (!await Need()) return;
        var motivo = Dialogs.Input(FindForm(), "Banir", $"Motivo do ban de {p.Value.name}:", "Banido pelo admin");
        if (motivo == null) return;
        motivo = motivo.Replace("\"", "'");
        await S.Command($"banid {p.Value.id} \"{p.Value.name.Replace("\"", "")}\" \"{motivo}\"");
        await S.Command($"kick {p.Value.id} \"{motivo}\"");
        await S.Command("server.writecfg");
    }

    async Task MakeAdmin()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um jogador na lista."); return; }
        if (!await Need()) return;
        await S.AddAdminAsync(p.Value.name, p.Value.id);
        Dialogs.Info(FindForm(), $"{p.Value.name} agora é admin. Ele precisa sair e entrar de novo no servidor.");
    }
}
