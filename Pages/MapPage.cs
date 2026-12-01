using System.Text.RegularExpressions;

namespace ServerRustMKZ;

public class MapPage : PageBase
{
    readonly TextBox linkBox, seedBox, urlBox;
    readonly NumericUpDown sizeNum;
    readonly RadioButton rProc, rCustom;
    readonly Label currentLbl;
    readonly DataGridView favGrid;

    public MapPage() : base("Mapa", "Troque o mapa colando o link do RustMaps ou digitando tamanho e seed")
    {
        // ---------- atual
        var cur = Theme.Card("Mapa configurado agora", 900);
        currentLbl = Theme.Lbl("", 12f, FontStyle.Bold);
        cur.Controls.Add(currentLbl);
        Body.Controls.Add(cur);

        // ---------- link do rustmaps
        var linkCard = Theme.Card("Colar link do RustMaps", 900);
        linkCard.Controls.Add(Theme.Wrap("Ex.: https://rustmaps.com/map/3500_1423920601  — funciona para mapas procedurais (tamanho_seed).", 860));
        var lrow = Theme.Row();
        lrow.WrapContents = false;
        linkBox = Theme.Txt(560);
        var bRead = Theme.Btn("Ler link", Theme.Accent, Color.White);
        bRead.Click += (s, e) => ReadLink();
        lrow.Controls.Add(linkBox);
        lrow.Controls.Add(bRead);
        linkCard.Controls.Add(lrow);
        Body.Controls.Add(linkCard);

        // ---------- configuração manual
        var mapCard = Theme.Card("Tipo de mapa", 900);
        rProc = new RadioButton { Text = "Procedural (tamanho + seed)", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, 4, 0, 2) };
        rCustom = new RadioButton { Text = "Personalizado (link direto de um arquivo .map)", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, 2, 0, 8) };
        mapCard.Controls.Add(rProc);
        mapCard.Controls.Add(rCustom);

        var prow = Theme.Row();
        prow.Controls.Add(Theme.Lbl("Tamanho:"));
        sizeNum = Theme.Num(1000, 6000, 3500, 50, 110);
        prow.Controls.Add(sizeNum);
        prow.Controls.Add(Theme.Lbl("Seed:"));
        seedBox = Theme.Txt(160);
        prow.Controls.Add(seedBox);
        var bRand = Theme.Btn("Seed aleatória");
        bRand.Click += (s, e) => seedBox.Text = Random.Shared.Next(1, int.MaxValue).ToString();
        var bView = Theme.Btn("Ver no RustMaps");
        bView.Click += (s, e) =>
        {
            if (AppConfig.ValidSeed(seedBox.Text.Trim()))
                Dialogs.OpenUrl($"https://rustmaps.com/map/{(int)sizeNum.Value}_{seedBox.Text.Trim()}");
        };
        prow.Controls.Add(bRand);
        prow.Controls.Add(bView);
        mapCard.Controls.Add(prow);

        var crow = Theme.Row();
        crow.Controls.Add(Theme.Lbl("Link do .map:"));
        urlBox = Theme.Txt(600);
        crow.Controls.Add(urlBox);
        mapCard.Controls.Add(crow);
        mapCard.Controls.Add(Theme.Wrap("Mapas maiores usam mais memória e demoram mais para gerar. Trocar o mapa não apaga o anterior: voltar para a mesma seed carrega o save antigo.", 860));

        var arow = Theme.Row();
        var bApply = Theme.Btn("Aplicar mapa", Theme.Green, Color.White);
        bApply.Click += async (s, e) => await Apply();
        var bFav = Theme.Btn("Salvar como favorito");
        bFav.Click += (s, e) => AddFavorite();
        arow.Controls.Add(bApply);
        arow.Controls.Add(bFav);
        mapCard.Controls.Add(arow);
        Body.Controls.Add(mapCard);

        rProc.CheckedChanged += (s, e) => UpdateEnabled();

        // ---------- favoritos
        var favCard = Theme.Card("Mapas favoritos", 900);
        favGrid = Theme.Grid();
        favGrid.Dock = DockStyle.None;
        favGrid.Size = new Size(866, 170);
        favGrid.Columns.Add("name", "Nome");
        favGrid.Columns.Add("map", "Mapa");
        favCard.Controls.Add(favGrid);
        var frow = Theme.Row();
        var bUse = Theme.Btn("Usar este");
        bUse.Click += (s, e) => UseFavorite();
        var bDel = Theme.Btn("Remover");
        bDel.Click += (s, e) =>
        {
            if (favGrid.SelectedRows.Count == 0) return;
            S.Config.Favorites.RemoveAt(favGrid.SelectedRows[0].Index);
            S.Config.Save();
            FillFavorites();
        };
        frow.Controls.Add(bUse);
        frow.Controls.Add(bDel);
        favCard.Controls.Add(frow);
        Body.Controls.Add(favCard);

        // ---------- wipe
        var wipeCard = Theme.Card("Wipe (recomeçar do zero)", 900);
        wipeCard.Controls.Add(Theme.Wrap("Wipe do mapa apaga construções e itens do mapa atual. Wipe completo apaga também blueprints e dados dos jogadores. Admins e plugins são mantidos.", 860));
        var wrow = Theme.Row();
        var bWipe = Theme.Btn("Wipe do mapa", Theme.Yellow, Color.Black);
        bWipe.Click += async (s, e) => await DoWipe(false);
        var bFull = Theme.Btn("Wipe completo", Theme.Red, Color.White);
        bFull.Click += async (s, e) => await DoWipe(true);
        wrow.Controls.Add(bWipe);
        wrow.Controls.Add(bFull);
        wipeCard.Controls.Add(wrow);
        Body.Controls.Add(wipeCard);
    }

    public override void OnPageShown()
    {
        var c = S.Config;
        rProc.Checked = !c.UseCustomMap;
        rCustom.Checked = c.UseCustomMap;
        sizeNum.Value = Math.Max(sizeNum.Minimum, Math.Min(sizeNum.Maximum, c.WorldSize));
        seedBox.Text = c.Seed;
        urlBox.Text = c.CustomMapUrl;
        UpdateEnabled();
        UpdateCurrent();
        FillFavorites();
    }

    void UpdateEnabled()
    {
        sizeNum.Enabled = seedBox.Enabled = rProc.Checked;
        urlBox.Enabled = rCustom.Checked;
    }

    void UpdateCurrent()
    {
        var c = S.Config;
        currentLbl.Text = c.UseCustomMap
            ? "Personalizado: " + c.CustomMapUrl
            : $"Procedural — tamanho {c.WorldSize}, seed {c.Seed}";
    }

    void ReadLink()
    {
        var m = Regex.Match(linkBox.Text, @"(\d{3,4})_(\d{1,10})");
        if (!m.Success)
        {
            Dialogs.Warn(FindForm(), "Não achei tamanho e seed nesse link.\nO formato esperado é rustmaps.com/map/TAMANHO_SEED.\n\n" +
                "Mapas personalizados do RustMaps (com código em vez de números) precisam do link direto do .map.");
            return;
        }
        int size = int.Parse(m.Groups[1].Value);
        var seed = m.Groups[2].Value;
        if (size < 1000 || size > 6000 || !AppConfig.ValidSeed(seed))
        {
            Dialogs.Warn(FindForm(), "Tamanho ou seed fora do permitido (tamanho de 1000 a 6000).");
            return;
        }
        rProc.Checked = true;
        sizeNum.Value = size;
        seedBox.Text = seed;
        UpdateEnabled();
    }

    async Task Apply()
    {
        var c = S.Config;
        if (rProc.Checked)
        {
            var seed = seedBox.Text.Trim();
            if (!AppConfig.ValidSeed(seed))
            {
                Dialogs.Warn(FindForm(), "Seed inválida. Use só números (até 2147483647).");
                return;
            }
            c.UseCustomMap = false;
            c.WorldSize = (int)sizeNum.Value;
            c.Seed = seed;
        }
        else
        {
            var url = urlBox.Text.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Dialogs.Warn(FindForm(), "Cole um link direto (começando com http:// ou https://) do arquivo .map.");
                return;
            }
            c.UseCustomMap = true;
            c.CustomMapUrl = url;
        }
        c.Save();
        S.GenerateBatFiles();
        UpdateCurrent();

        if (S.IsProcessAlive)
        {
            if (Dialogs.Confirm(FindForm(), "Mapa salvo. O servidor está ligado — reiniciar agora para trocar o mapa?"))
                await S.RestartAsync();
        }
        else Dialogs.Info(FindForm(), "Mapa salvo! Ele vai ser usado na próxima vez que você ligar o servidor.");
    }

    void AddFavorite()
    {
        var name = Dialogs.Input(FindForm(), "Favorito", "Nome para este mapa:", rProc.Checked ? $"Mapa {sizeNum.Value} / {seedBox.Text.Trim()}" : "Mapa personalizado");
        if (string.IsNullOrWhiteSpace(name)) return;
        S.Config.Favorites.Add(new MapFavorite
        {
            Name = name.Trim(),
            Custom = rCustom.Checked,
            Size = (int)sizeNum.Value,
            Seed = seedBox.Text.Trim(),
            CustomUrl = urlBox.Text.Trim()
        });
        S.Config.Save();
        FillFavorites();
    }

    void FillFavorites()
    {
        favGrid.Rows.Clear();
        foreach (var f in S.Config.Favorites)
            favGrid.Rows.Add(f.Name, f.Custom ? f.CustomUrl : $"{f.Size} / {f.Seed}");
        favGrid.ClearSelection();
    }

    void UseFavorite()
    {
        if (favGrid.SelectedRows.Count == 0) { Dialogs.Warn(FindForm(), "Selecione um favorito."); return; }
        var f = S.Config.Favorites[favGrid.SelectedRows[0].Index];
        rProc.Checked = !f.Custom;
        rCustom.Checked = f.Custom;
        sizeNum.Value = Math.Max(sizeNum.Minimum, Math.Min(sizeNum.Maximum, f.Size));
        seedBox.Text = f.Seed;
        urlBox.Text = f.CustomUrl;
        UpdateEnabled();
        Dialogs.Info(FindForm(), "Favorito carregado. Clique em \"Aplicar mapa\" para usar.");
    }

    async Task DoWipe(bool full)
    {
        var what = full ? "WIPE COMPLETO (mapa + blueprints + jogadores)" : "wipe do mapa atual";
        if (!Dialogs.Confirm(FindForm(), $"Fazer {what}? Não dá para desfazer.")) return;
        if (S.IsProcessAlive)
        {
            if (!Dialogs.Confirm(FindForm(), "O servidor precisa ser desligado para o wipe. Desligar agora?")) return;
            await S.StopAsync();
            for (int i = 0; i < 40 && S.IsProcessAlive; i++) await Task.Delay(250);
        }
        try
        {
            int n = S.Wipe(full);
            Dialogs.Info(FindForm(), $"Wipe feito ({n} arquivos apagados). Ligue o servidor para começar do zero.");
        }
        catch (Exception ex)
        {
            Dialogs.Warn(FindForm(), ex.Message);
        }
    }
}
