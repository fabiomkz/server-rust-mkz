namespace ServerRustMKZ;

public class SystemPage : PageBase
{
    readonly FlowLayoutPanel pathsCard;

    public SystemPage() : base("Sistema", "Pastas, arquivos de reserva e desinstalação")
    {
        pathsCard = Theme.Card("Pastas", 900);
        Body.Controls.Add(pathsCard);

        var tools = Theme.Card("Ferramentas", 900);
        var r = Theme.Row();
        var bValidate = Theme.Btn("Verificar/consertar arquivos do servidor");
        bValidate.Click += async (s, e) =>
        {
            if (S.IsProcessAlive) { Dialogs.Warn(FindForm(), "Desligue o servidor antes."); return; }
            (FindForm() as MainForm)?.ShowPageByName("Console");
            await S.InstallOrUpdateAsync();
        };
        var bBat = Theme.Btn("Gerar de novo atualizar.bat / iniciar.bat");
        bBat.Click += (s, e) =>
        {
            S.GenerateBatFiles();
            Dialogs.Info(FindForm(), "Arquivos .bat de reserva gerados na pasta do servidor.\nEles servem para ligar/atualizar sem o painel, se precisar.");
        };
        r.Controls.Add(bValidate);
        r.Controls.Add(bBat);
        tools.Controls.Add(r);
        Body.Controls.Add(tools);

        var about = Theme.Card("Sobre", 900);
        about.Controls.Add(Theme.Lbl("SERVER RUST MKZ  v" + Installer.Version, 12f, FontStyle.Bold));
        about.Controls.Add(Theme.Wrap(
            "Ferramenta para criar e controlar um servidor de Rust local, para testar mapas e plugins no próprio PC. " +
            "Usa o SteamCMD (Valve) e, se você quiser, o Oxide (uMod). Não é afiliado à Facepunch Studios.", 860));
        Body.Controls.Add(about);

        var danger = Theme.Card("Desinstalar", 900);
        danger.Controls.Add(Theme.Wrap("Remove o programa, os atalhos e as configurações. Você escolhe se apaga também a pasta do servidor.", 860));
        var bUn = Theme.Btn("Desinstalar SERVER RUST MKZ", Theme.Red, Color.White);
        bUn.Click += async (s, e) => await Uninstall();
        danger.Controls.Add(bUn);
        Body.Controls.Add(danger);
    }

    public override void OnPageShown()
    {
        while (pathsCard.Controls.Count > 1) pathsCard.Controls.RemoveAt(1);
        AddPath("Pasta do servidor", S.Config.ServerDir);
        AddPath("Arquivos do Rust", S.GameDir);
        AddPath("Save do mapa (identity)", S.IdentityDir);
        AddPath("Logs do console", S.LogDir);
        AddPath("Programa instalado", Installer.InstallDir);
        AddPath("Configurações do painel", AppConfig.DataDir);
    }

    void AddPath(string label, string path)
    {
        var row = Theme.Row();
        row.WrapContents = false;
        var l = Theme.Lbl(label, 10f, FontStyle.Bold, Theme.Muted);
        l.AutoSize = false;
        l.Size = new Size(220, 26);
        l.TextAlign = ContentAlignment.MiddleLeft;
        var tb = Theme.Txt(470);
        tb.ReadOnly = true;
        tb.Text = path;
        var b = Theme.Btn("Abrir");
        b.Click += (s, e) => Dialogs.OpenPath(path);
        row.Controls.Add(l);
        row.Controls.Add(tb);
        row.Controls.Add(b);
        pathsCard.Controls.Add(row);
    }

    async Task Uninstall()
    {
        if (!Dialogs.Confirm(FindForm(), "Desinstalar o SERVER RUST MKZ?")) return;
        bool delServer = Installer.AskDeleteServer(S.Config.ServerDir);
        if (S.IsProcessAlive) await S.StopAsync();
        Installer.KillServerIn(S.Config.ServerDir);
        Installer.Uninstall(delServer, S.Config.ServerDir);
        Dialogs.Info(FindForm(), "Desinstalado. O programa vai fechar agora.");
        Environment.Exit(0);
    }
}
