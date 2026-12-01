namespace ServerRustMKZ;

public class DashboardPage : PageBase
{
    readonly Label stateLbl, hintLbl;
    readonly Button btnStart, btnStop, btnRestart, btnKill, btnUpdate;
    readonly FlowLayoutPanel installCard, connCard, connList;
    readonly Label vPlayers, vFps, vRam, vEnt, vUptime, vMap;
    string publicIp;

    public DashboardPage() : base("Painel", "Controle do servidor de testes")
    {
        // ---------- status + botões
        var top = Theme.Card(null, 900);
        stateLbl = Theme.Lbl("Desligado", 16f, FontStyle.Bold, Theme.Red);
        top.Controls.Add(stateLbl);
        hintLbl = Theme.Wrap("", 860);
        top.Controls.Add(hintLbl);

        var row = Theme.Row();
        btnStart = Theme.Btn("Ligar", Theme.Green, Color.White);
        btnStop = Theme.Btn("Parar", Theme.Red, Color.White);
        btnRestart = Theme.Btn("Reiniciar", Theme.Yellow, Color.Black);
        btnKill = Theme.Btn("Forçar parada");
        btnUpdate = Theme.Btn("Atualizar servidor", Theme.Blue, Color.Black);
        btnStart.Click += async (s, e) => await S.StartAsync();
        btnStop.Click += async (s, e) => await S.StopAsync();
        btnRestart.Click += async (s, e) => await S.RestartAsync();
        btnKill.Click += (s, e) =>
        {
            if (Dialogs.Confirm(FindForm(), "Forçar a parada fecha o servidor SEM salvar. Continuar?"))
                S.ForceKill();
        };
        btnUpdate.Click += async (s, e) =>
        {
            (FindForm() as MainForm)?.ShowPageByName("Console");
            await S.InstallOrUpdateAsync();
        };
        row.Controls.AddRange(new Control[] { btnStart, btnStop, btnRestart, btnKill, btnUpdate });
        top.Controls.Add(row);
        Body.Controls.Add(top);

        // ---------- aviso de instalação
        installCard = Theme.Card("Servidor não instalado", 900);
        installCard.Controls.Add(Theme.Wrap(
            "Clique abaixo para baixar o SteamCMD e o servidor do Rust (cerca de 10 GB). " +
            "Tudo vai para a pasta configurada em Configurações.", 860, Theme.Text));
        var bInstall = Theme.Btn("Instalar servidor agora", Theme.Accent, Color.White);
        bInstall.Click += async (s, e) =>
        {
            (FindForm() as MainForm)?.ShowPageByName("Console");
            await S.InstallOrUpdateAsync();
        };
        installCard.Controls.Add(bInstall);
        Body.Controls.Add(installCard);

        // ---------- números
        var stats = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = true,
            MaximumSize = new Size(920, 0),
            Margin = new Padding(0, 4, 0, 4)
        };
        stats.Controls.Add(StatCard("Jogadores", out vPlayers));
        stats.Controls.Add(StatCard("FPS do servidor", out vFps));
        stats.Controls.Add(StatCard("Memória (RAM)", out vRam));
        stats.Controls.Add(StatCard("Entidades", out vEnt));
        stats.Controls.Add(StatCard("Tempo ligado", out vUptime));
        stats.Controls.Add(StatCard("Mapa", out vMap));
        Body.Controls.Add(stats);

        // ---------- conexão
        connCard = Theme.Card("Como entrar no servidor", 900);
        connCard.Controls.Add(Theme.Wrap("No Rust, aperte F1 e digite o comando. Use o botão Copiar.", 860));
        connList = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        connCard.Controls.Add(connList);
        var ipRow = Theme.Row();
        var bPub = Theme.Btn("Descobrir meu IP de internet");
        bPub.Click += async (s, e) =>
        {
            bPub.Enabled = false;
            publicIp = await NetInfo.PublicIpAsync();
            bPub.Enabled = true;
            if (publicIp == null) Dialogs.Warn(FindForm(), "Não consegui descobrir o IP de internet agora.");
            BuildConnections();
        };
        var bRefresh = Theme.Btn("Atualizar IPs");
        bRefresh.Click += (s, e) => BuildConnections();
        ipRow.Controls.Add(bPub);
        ipRow.Controls.Add(bRefresh);
        connCard.Controls.Add(ipRow);
        connCard.Controls.Add(Theme.Wrap(
            "Amigos de outra casa: o jeito garantido é abrir a porta " + S.Config.Port +
            " UDP no roteador e eles entrarem pelo seu IP de internet. Por VPN (Radmin/ZeroTier) a Steam pode recusar com \"Steam Auth Failed\".",
            860, Theme.Muted, 9f));
        Body.Controls.Add(connCard);

        S.StateChanged += () => Post(UpdateState);
        S.StatsUpdated += st => Post(() => UpdateStats(st));
        UpdateState();
        BuildConnections();
    }

    static FlowLayoutPanel StatCard(string title, out Label value)
    {
        var p = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Size = new Size(286, 82),
            BackColor = Theme.Panel,
            Padding = new Padding(14, 10, 14, 8),
            Margin = new Padding(0, 6, 12, 6)
        };
        p.Controls.Add(Theme.Lbl(title, 9.5f, FontStyle.Regular, Theme.Muted));
        value = Theme.Lbl("—", 16f, FontStyle.Bold);
        p.Controls.Add(value);
        return p;
    }

    public override void OnPageShown()
    {
        UpdateState();
        BuildConnections();
    }

    void UpdateState()
    {
        var st = S.State;
        (string t, Color c, string h) = st switch
        {
            ServerState.NotInstalled => ("Não instalado", Theme.Muted, "Instale o servidor para começar."),
            ServerState.Stopped => ("Desligado", Theme.Red, "Clique em Ligar. Na primeira vez com um mapa novo, ele é gerado e pode levar alguns minutos."),
            ServerState.Starting => ("Ligando...", Theme.Yellow, "Acompanhe na aba Console. Quando aparecer \"Server startup complete\" ele fica Online."),
            ServerState.Running => ("Online", Theme.Green, "Servidor pronto. Entre pelo F1 com o comando abaixo."),
            ServerState.Stopping => ("Desligando...", Theme.Yellow, "Salvando o mundo e fechando."),
            ServerState.Updating => ("Instalando / atualizando...", Theme.Blue, "Acompanhe o progresso na aba Console."),
            _ => ("—", Theme.Muted, "")
        };
        stateLbl.Text = t;
        stateLbl.ForeColor = c;
        hintLbl.Text = h;

        btnStart.Enabled = st == ServerState.Stopped;
        btnStop.Enabled = st is ServerState.Running or ServerState.Starting;
        btnRestart.Enabled = st is ServerState.Running or ServerState.Starting;
        btnKill.Enabled = st is ServerState.Running or ServerState.Starting or ServerState.Stopping;
        btnUpdate.Enabled = st is ServerState.Stopped or ServerState.NotInstalled;
        btnUpdate.Text = st == ServerState.NotInstalled ? "Instalar servidor" : "Atualizar servidor";
        installCard.Visible = st == ServerState.NotInstalled;

        var c2 = S.Config;
        vMap.Text = c2.UseCustomMap ? "Personalizado" : $"{c2.WorldSize} / {c2.Seed}";
        if (!S.IsProcessAlive)
        {
            vPlayers.Text = "—";
            vFps.Text = "—";
            vRam.Text = "—";
            vEnt.Text = "—";
            vUptime.Text = "—";
        }
    }

    void UpdateStats(ServerStats st)
    {
        vRam.Text = st.MemoryMb > 0 ? $"{st.MemoryMb / 1024.0:0.0} GB" : "—";
        if (S.StartedAt != null)
        {
            var span = DateTime.Now - S.StartedAt.Value;
            vUptime.Text = span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes:00}m" : $"{span.Minutes}m {span.Seconds:00}s";
        }
        if (!st.FromRcon) return;
        vPlayers.Text = $"{st.Players} / {st.MaxPlayers}" + (st.Joining > 0 ? $"  (+{st.Joining} entrando)" : "");
        vFps.Text = st.Fps > 0 ? $"{st.Fps:0}" : "—";
        vEnt.Text = st.Entities.ToString("N0");
    }

    void BuildConnections()
    {
        connList.Controls.Clear();
        int port = S.Config.Port;
        AddConn("Você (neste PC)", $"client.connect 127.0.0.1:{port}");
        foreach (var ip in NetInfo.LocalIps())
            AddConn($"{ip.Kind} ({ip.Address})", $"client.connect {ip.Address}:{port}");
        if (publicIp != null)
            AddConn("Internet (precisa da porta aberta)", $"client.connect {publicIp}:{port}");
    }

    void AddConn(string label, string cmd)
    {
        var r = Theme.Row();
        r.WrapContents = false;
        var l = Theme.Lbl(label, 10f, FontStyle.Bold, Theme.Muted);
        l.AutoSize = false;
        l.Size = new Size(270, 26);
        l.TextAlign = ContentAlignment.MiddleLeft;
        var tb = Theme.Txt(400);
        tb.ReadOnly = true;
        tb.Text = cmd;
        tb.Font = Theme.Mono;
        var b = Theme.Btn("Copiar");
        b.Click += (s, e) =>
        {
            try { Clipboard.SetText(cmd); b.Text = "Copiado!"; } catch { }
        };
        r.Controls.Add(l);
        r.Controls.Add(tb);
        r.Controls.Add(b);
        connList.Controls.Add(r);
    }
}
