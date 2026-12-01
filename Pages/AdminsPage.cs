namespace ServerRustMKZ;

public class AdminsPage : PageBase
{
    readonly DataGridView grid;
    readonly TextBox nameBox, idBox;

    public AdminsPage() : base("Admins", "Quem tem admin (owner) no servidor", false)
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var add = Theme.Card("Adicionar admin", 900);
        var row = Theme.Row();
        row.Controls.Add(Theme.Lbl("Nome:"));
        nameBox = Theme.Txt(200);
        row.Controls.Add(nameBox);
        row.Controls.Add(Theme.Lbl("SteamID64:"));
        idBox = Theme.Txt(220);
        idBox.Font = Theme.Mono;
        row.Controls.Add(idBox);
        var bAdd = Theme.Btn("Adicionar", Theme.Green, Color.White);
        bAdd.Click += async (s, e) => await Add();
        row.Controls.Add(bAdd);
        add.Controls.Add(row);
        add.Controls.Add(Theme.Wrap(
            "O SteamID64 tem 17 números e começa com 7656. A pessoa acha na Steam em: clicar no nome (canto superior direito) → Detalhes da conta. " +
            "Ou aparece no Console quando ela entra no servidor. Depois de virar admin, ela precisa sair e entrar de novo.", 860));
        table.Controls.Add(add, 0, 0);

        grid = Theme.Grid();
        grid.Columns.Add("name", "Nome");
        grid.Columns.Add("id", "SteamID64");
        grid.Margin = new Padding(0, 4, 0, 8);
        table.Controls.Add(grid, 0, 1);

        var act = Theme.Row();
        var bDel = Theme.Btn("Remover selecionado", Theme.Red, Color.White);
        bDel.Click += async (s, e) => await Remove();
        var bCopy = Theme.Btn("Copiar SteamID");
        bCopy.Click += (s, e) =>
        {
            if (grid.SelectedRows.Count > 0)
                try { Clipboard.SetText(grid.SelectedRows[0].Cells["id"].Value?.ToString() ?? ""); } catch { }
        };
        act.Controls.Add(bDel);
        act.Controls.Add(bCopy);
        table.Controls.Add(act, 0, 2);

        Controls.Add(table);
        table.BringToFront();
    }

    public override void OnPageShown()
    {
        // importa admins colocados pelo console (ownerid + server.writecfg)
        if (!S.IsProcessAlive && S.IsInstalled) S.RewriteUsersCfg(true);
        Fill();
    }

    void Fill()
    {
        grid.Rows.Clear();
        foreach (var a in S.Config.Admins) grid.Rows.Add(a.Name, a.SteamId);
        grid.ClearSelection();
    }

    async Task Add()
    {
        var id = idBox.Text.Trim();
        var name = nameBox.Text.Trim();
        if (!AppConfig.ValidSteamId(id))
        {
            Dialogs.Warn(FindForm(), "SteamID64 inválido. Ele tem 17 números e começa com 7656.");
            return;
        }
        if (name.Length == 0) name = "Admin";
        await S.AddAdminAsync(name, id);
        nameBox.Clear();
        idBox.Clear();
        Fill();
    }

    async Task Remove()
    {
        if (grid.SelectedRows.Count == 0) { Dialogs.Warn(FindForm(), "Selecione um admin na lista."); return; }
        var id = grid.SelectedRows[0].Cells["id"].Value?.ToString();
        var name = grid.SelectedRows[0].Cells["name"].Value?.ToString();
        if (!Dialogs.Confirm(FindForm(), $"Tirar o admin de {name}?")) return;
        await S.RemoveAdminAsync(id);
        Fill();
    }
}
