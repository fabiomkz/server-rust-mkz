namespace ServerRustMKZ;

public class SettingsPage : PageBase
{
    readonly TextBox hostBox, descBox, identityBox, rconPassBox, extraBox;
    readonly NumericUpDown maxNum, portNum, queryNum, rconNum, saveNum;
    readonly CheckBox chkPve, chkRustPlus, chkAuto, chkShowPass;
    readonly Label dirLbl;

    public SettingsPage() : base("Configurações", "Valem na próxima vez que o servidor ligar")
    {
        var card = Theme.Card("Servidor", 900);
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        hostBox = Theme.Txt(520);
        descBox = Theme.Txt(520);
        maxNum = Theme.Num(1, 500, 5);
        identityBox = Theme.Txt(200);
        portNum = Theme.Num(1024, 65535, 28015, 1, 110);
        queryNum = Theme.Num(1024, 65535, 28017, 1, 110);
        rconNum = Theme.Num(1024, 65535, 28016, 1, 110);
        rconPassBox = Theme.Txt(220);
        rconPassBox.UseSystemPasswordChar = true;
        chkShowPass = Theme.Chk("Mostrar");
        chkShowPass.CheckedChanged += (s, e) => rconPassBox.UseSystemPasswordChar = !chkShowPass.Checked;
        saveNum = Theme.Num(60, 3600, 600, 60, 110);
        extraBox = Theme.Txt(520);

        AddRow(t, "Nome do servidor", hostBox);
        AddRow(t, "Descrição", descBox);
        AddRow(t, "Máximo de jogadores", maxNum);
        AddRow(t, "Identity (nome da pasta do save)", identityBox);
        AddRow(t, "Porta do jogo (UDP)", portNum);
        AddRow(t, "Porta de consulta (query)", queryNum);
        AddRow(t, "Porta do RCON", rconNum);
        var passRow = Theme.Row();
        passRow.WrapContents = false;
        passRow.Controls.Add(rconPassBox);
        passRow.Controls.Add(chkShowPass);
        AddRow(t, "Senha do RCON", passRow);
        AddRow(t, "Salvar o mundo a cada (segundos)", saveNum);
        AddRow(t, "Parâmetros extras (avançado)", extraBox);
        card.Controls.Add(t);
        Body.Controls.Add(card);

        var opt = Theme.Card("Opções", 900);
        chkPve = Theme.Chk("Modo PVE (jogadores não tomam dano de outros jogadores)");
        chkRustPlus = Theme.Chk("Desligar o Rust+ (evita o erro vermelho \"Rust+ companion server connectivity test failed\")");
        chkAuto = Theme.Chk("Reiniciar sozinho se o servidor cair");
        opt.Controls.Add(chkPve);
        opt.Controls.Add(chkRustPlus);
        opt.Controls.Add(chkAuto);
        Body.Controls.Add(opt);

        var dirCard = Theme.Card("Pasta do servidor", 900);
        dirLbl = Theme.Lbl("", 10f, FontStyle.Bold);
        dirCard.Controls.Add(dirLbl);
        dirCard.Controls.Add(Theme.Wrap("Trocar a pasta não move os arquivos: se já tiver baixado o servidor, mova a pasta inteira manualmente antes, ou baixe de novo.", 860));
        var bDir = Theme.Btn("Alterar pasta...");
        bDir.Click += (s, e) => ChangeDir();
        dirCard.Controls.Add(bDir);
        Body.Controls.Add(dirCard);

        var save = Theme.Btn("Salvar configurações", Theme.Green, Color.White);
        save.Margin = new Padding(0, 10, 0, 20);
        save.Click += async (s, e) => await Save();
        Body.Controls.Add(save);
    }

    static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        var l = Theme.Lbl(label, 10f, FontStyle.Regular, Theme.Muted);
        l.Margin = new Padding(0, 9, 10, 4);
        t.Controls.Add(l);
        t.Controls.Add(c);
    }

    public override void OnPageShown()
    {
        var c = S.Config;
        hostBox.Text = c.Hostname;
        descBox.Text = c.Description;
        maxNum.Value = Math.Clamp(c.MaxPlayers, 1, 500);
        identityBox.Text = c.Identity;
        portNum.Value = Math.Clamp(c.Port, 1024, 65535);
        queryNum.Value = Math.Clamp(c.QueryPort, 1024, 65535);
        rconNum.Value = Math.Clamp(c.RconPort, 1024, 65535);
        rconPassBox.Text = c.RconPassword;
        saveNum.Value = Math.Clamp(c.SaveInterval, 60, 3600);
        extraBox.Text = c.ExtraArgs;
        chkPve.Checked = c.Pve;
        chkRustPlus.Checked = c.DisableRustPlus;
        chkAuto.Checked = c.AutoRestartOnCrash;
        dirLbl.Text = c.ServerDir;
    }

    async Task Save()
    {
        var c = S.Config;
        if (string.IsNullOrWhiteSpace(hostBox.Text)) { Dialogs.Warn(FindForm(), "Coloque um nome para o servidor."); return; }
        if (string.IsNullOrWhiteSpace(rconPassBox.Text)) { Dialogs.Warn(FindForm(), "A senha do RCON não pode ficar vazia."); return; }
        var ports = new[] { (int)portNum.Value, (int)queryNum.Value, (int)rconNum.Value };
        if (ports.Distinct().Count() != 3) { Dialogs.Warn(FindForm(), "As três portas precisam ser diferentes."); return; }

        bool alive = S.IsProcessAlive;
        bool rconChanged = c.RconPort != (int)rconNum.Value || c.RconPassword != rconPassBox.Text.Trim();
        var newIdentity = AppConfig.CleanIdentity(identityBox.Text);
        bool identityChanged = newIdentity != c.Identity;

        c.Hostname = hostBox.Text.Trim();
        c.Description = descBox.Text.Trim();
        c.MaxPlayers = (int)maxNum.Value;
        c.Port = ports[0];
        c.QueryPort = ports[1];
        c.SaveInterval = (int)saveNum.Value;
        c.ExtraArgs = extraBox.Text.Trim();
        c.Pve = chkPve.Checked;
        c.DisableRustPlus = chkRustPlus.Checked;
        c.AutoRestartOnCrash = chkAuto.Checked;

        if (alive && (rconChanged || identityChanged))
        {
            // não dá para trocar RCON/identity com o servidor ligado sem perder a conexão do painel
            Dialogs.Warn(FindForm(), "Porta/senha do RCON e Identity só podem ser trocadas com o servidor desligado. O resto foi salvo.");
            rconNum.Value = c.RconPort;
            rconPassBox.Text = c.RconPassword;
            identityBox.Text = c.Identity;
        }
        else
        {
            c.RconPort = (int)rconNum.Value;
            c.RconPassword = rconPassBox.Text.Trim();
            c.Identity = newIdentity;
            identityBox.Text = newIdentity;
        }

        c.Save();
        S.GenerateBatFiles();
        if (identityChanged && !alive) S.RewriteUsersCfg(false);

        if (alive && Dialogs.Confirm(FindForm(), "Configurações salvas. Reiniciar o servidor agora para aplicar?"))
            await S.RestartAsync();
        else if (!alive)
            Dialogs.Info(FindForm(), "Configurações salvas.");
    }

    void ChangeDir()
    {
        if (S.IsProcessAlive) { Dialogs.Warn(FindForm(), "Desligue o servidor antes."); return; }
        using var fb = new FolderBrowserDialog { Description = "Nova pasta do servidor", UseDescriptionForTitle = true, SelectedPath = S.Config.ServerDir };
        if (fb.ShowDialog(FindForm()) != DialogResult.OK) return;
        S.Config.ServerDir = fb.SelectedPath;
        S.Config.Save();
        dirLbl.Text = fb.SelectedPath;
        S.RefreshInstalled();
        Dialogs.Info(FindForm(), S.IsInstalled
            ? "Pasta alterada. O servidor foi encontrado nela."
            : "Pasta alterada. O servidor não está nessa pasta — use Instalar servidor no Painel.");
    }
}
