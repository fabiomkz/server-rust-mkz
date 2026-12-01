namespace ServerRustMKZ;

public class PluginsPage : PageBase
{
    readonly Label oxideLbl;
    readonly Button bOxide, bOxideRemove;
    readonly DataGridView grid;

    string G => S.GameDir;

    public PluginsPage() : base("Plugins", "Oxide (uMod) e seus plugins .cs — arraste arquivos .cs para a lista", false)
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // ---------- Oxide
        var ox = Theme.Card("Oxide (uMod)", 900);
        oxideLbl = Theme.Lbl("", 11f, FontStyle.Bold);
        ox.Controls.Add(oxideLbl);
        ox.Controls.Add(Theme.Wrap("O Oxide é o que faz os plugins funcionarem. Quando o servidor do Rust é atualizado, o programa reinstala o Oxide sozinho.", 860));
        var orow = Theme.Row();
        bOxide = Theme.Btn("Instalar Oxide", Theme.Accent, Color.White);
        bOxide.Click += async (s, e) =>
        {
            if (S.IsProcessAlive) { Dialogs.Warn(FindForm(), "Desligue o servidor antes."); return; }
            (FindForm() as MainForm)?.ShowPageByName("Console");
            await S.InstallOxideAsync();
            (FindForm() as MainForm)?.ShowPageByName("Plugins");
        };
        bOxideRemove = Theme.Btn("Remover Oxide");
        bOxideRemove.Click += async (s, e) =>
        {
            if (S.IsProcessAlive) { Dialogs.Warn(FindForm(), "Desligue o servidor antes."); return; }
            if (!Dialogs.Confirm(FindForm(), "Remover o Oxide? O SteamCMD vai restaurar os arquivos originais do Rust. Seus plugins .cs ficam guardados na pasta.")) return;
            (FindForm() as MainForm)?.ShowPageByName("Console");
            await S.RemoveOxideAsync();
            (FindForm() as MainForm)?.ShowPageByName("Plugins");
        };
        var bUmod = Theme.Btn("Procurar plugins no uMod");
        bUmod.Click += (s, e) => Dialogs.OpenUrl("https://umod.org/plugins?page=1&sort=title&sortdir=asc&categories=rust");
        orow.Controls.AddRange(new Control[] { bOxide, bOxideRemove, bUmod });
        ox.Controls.Add(orow);
        table.Controls.Add(ox, 0, 0);

        // ---------- lista
        grid = Theme.Grid();
        grid.Columns.Add("name", "Plugin");
        grid.Columns.Add("status", "Situação");
        grid.Columns.Add("size", "Tamanho");
        grid.Columns.Add("date", "Modificado");
        grid.Columns["name"].FillWeight = 200;
        grid.Columns["status"].FillWeight = 80;
        grid.Columns["size"].FillWeight = 60;
        grid.Columns["date"].FillWeight = 90;
        grid.Margin = new Padding(0, 4, 0, 8);
        grid.AllowDrop = true;
        grid.DragEnter += (s, e) =>
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        };
        grid.DragDrop += (s, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) AddFiles(files);
        };
        table.Controls.Add(grid, 0, 1);

        // ---------- ações
        var act = Theme.Row();
        var bAdd = Theme.Btn("Adicionar plugin (.cs)", Theme.Green, Color.White);
        bAdd.Click += (s, e) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Plugins Oxide (*.cs)|*.cs", Multiselect = true, Title = "Escolha os plugins" };
            if (ofd.ShowDialog(FindForm()) == DialogResult.OK) AddFiles(ofd.FileNames);
        };
        var bToggle = Theme.Btn("Ativar / Desativar");
        bToggle.Click += (s, e) => Toggle();
        var bReload = Theme.Btn("Recarregar");
        bReload.Click += async (s, e) => await Reload();
        var bConfig = Theme.Btn("Editar config");
        bConfig.Click += (s, e) => EditConfig();
        var bDel = Theme.Btn("Excluir", Theme.Red, Color.White);
        bDel.Click += (s, e) => Delete();
        var bFolder = Theme.Btn("Pasta plugins");
        bFolder.Click += (s, e) => Dialogs.OpenPath(Oxide.PluginsDir(G));
        var bCfgFolder = Theme.Btn("Pasta config");
        bCfgFolder.Click += (s, e) => Dialogs.OpenPath(Oxide.ConfigDir(G));
        var bData = Theme.Btn("Pasta data");
        bData.Click += (s, e) => Dialogs.OpenPath(Oxide.DataDir(G));
        var bRefresh = Theme.Btn("Atualizar lista");
        bRefresh.Click += (s, e) => Refresh2();
        act.Controls.AddRange(new Control[] { bAdd, bToggle, bReload, bConfig, bDel, bFolder, bCfgFolder, bData, bRefresh });
        table.Controls.Add(act, 0, 2);

        Controls.Add(table);
        table.BringToFront();

        S.StateChanged += () => Post(UpdateOxide);
    }

    public override void OnPageShown() => Refresh2();

    void UpdateOxide()
    {
        bool inst = S.IsInstalled && Oxide.IsInstalled(G);
        oxideLbl.Text = !S.IsInstalled ? "Instale o servidor primeiro (aba Painel)."
            : inst ? "Oxide instalado ✓" : "Oxide não instalado";
        oxideLbl.ForeColor = inst ? Theme.Green : Theme.Yellow;
        bOxide.Text = inst ? "Atualizar Oxide" : "Instalar Oxide";
        bOxide.Enabled = S.IsInstalled && S.State == ServerState.Stopped;
        bOxideRemove.Enabled = inst && S.State == ServerState.Stopped;
    }

    void Refresh2()
    {
        UpdateOxide();
        grid.Rows.Clear();
        AddRows(Oxide.PluginsDir(G), "Ativo");
        AddRows(Oxide.DisabledDir(G), "Desativado");
        grid.ClearSelection();
    }

    void AddRows(string dir, string status)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.GetFiles(dir, "*.cs").OrderBy(x => x))
        {
            var fi = new FileInfo(f);
            int i = grid.Rows.Add(Path.GetFileNameWithoutExtension(f), status,
                $"{fi.Length / 1024.0:0.0} KB", fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
            grid.Rows[i].Cells["status"].Style.ForeColor = status == "Ativo" ? Theme.Green : Theme.Muted;
        }
    }

    (string name, bool active)? Selected()
    {
        if (grid.SelectedRows.Count == 0) return null;
        var r = grid.SelectedRows[0];
        return (r.Cells["name"].Value?.ToString() ?? "", (r.Cells["status"].Value?.ToString() ?? "") == "Ativo");
    }

    void AddFiles(IEnumerable<string> files)
    {
        if (!Oxide.IsInstalled(G) &&
            !Dialogs.Confirm(FindForm(), "O Oxide ainda não está instalado, então os plugins não vão rodar. Copiar mesmo assim?"))
            return;
        var dir = Oxide.PluginsDir(G);
        Directory.CreateDirectory(dir);
        int n = 0;
        foreach (var f in files.Where(x => x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            var dis = Path.Combine(Oxide.DisabledDir(G), Path.GetFileName(f));
            if (File.Exists(dis)) File.Delete(dis);
            n++;
        }
        Refresh2();
        if (n > 0)
            S.Log($"[MKZ] {n} plugin(s) copiado(s). Com o servidor ligado, o Oxide carrega sozinho em alguns segundos.");
    }

    void Toggle()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um plugin."); return; }
        var file = p.Value.name + ".cs";
        var from = Path.Combine(p.Value.active ? Oxide.PluginsDir(G) : Oxide.DisabledDir(G), file);
        var toDir = p.Value.active ? Oxide.DisabledDir(G) : Oxide.PluginsDir(G);
        Directory.CreateDirectory(toDir);
        var to = Path.Combine(toDir, file);
        if (File.Exists(to)) File.Delete(to);
        File.Move(from, to);
        S.Log(p.Value.active ? $"[MKZ] Plugin {p.Value.name} desativado." : $"[MKZ] Plugin {p.Value.name} ativado.");
        Refresh2();
    }

    async Task Reload()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um plugin."); return; }
        if (!S.RconReady) { Dialogs.Warn(FindForm(), "O servidor precisa estar Online."); return; }
        await S.Command($"oxide.reload {p.Value.name}");
        S.Log($"[MKZ] Pedido para recarregar {p.Value.name} enviado. Veja o resultado no Console.");
    }

    void EditConfig()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um plugin."); return; }
        var cfg = Path.Combine(Oxide.ConfigDir(G), p.Value.name + ".json");
        if (!File.Exists(cfg))
        {
            Dialogs.Info(FindForm(), "Esse plugin ainda não tem arquivo de config.\nEle é criado quando o plugin carrega pela primeira vez com o servidor ligado.");
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", $"\"{cfg}\"") { UseShellExecute = true });
            Dialogs.Info(FindForm(), "Depois de salvar a config no Bloco de Notas, clique em Recarregar para aplicar.");
        }
        catch { Dialogs.OpenPath(Oxide.ConfigDir(G)); }
    }

    void Delete()
    {
        var p = Selected();
        if (p == null) { Dialogs.Warn(FindForm(), "Selecione um plugin."); return; }
        if (!Dialogs.Confirm(FindForm(), $"Excluir o plugin {p.Value.name}? (a config e os dados dele continuam nas pastas config/data)")) return;
        var file = Path.Combine(p.Value.active ? Oxide.PluginsDir(G) : Oxide.DisabledDir(G), p.Value.name + ".cs");
        try { File.Delete(file); } catch (Exception ex) { Dialogs.Warn(FindForm(), ex.Message); }
        Refresh2();
    }
}
