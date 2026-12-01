using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ServerRustMKZ;

public enum ServerState { NotInstalled, Stopped, Starting, Running, Stopping, Updating }

public class ServerStats
{
    public int Players, MaxPlayers, Queued, Joining, Entities, Uptime;
    public double Fps;
    public long MemoryMb;
    public string GameTime = "", Map = "";
    public bool FromRcon;
}

public class PlayerInfo
{
    public string SteamId = "", Name = "", Address = "";
    public int Ping, ConnectedSeconds;
}

/// <summary>Cérebro do programa: instala, liga, desliga, lê o console e conversa via RCON.</summary>
public class ServerManager
{
    public static ServerManager I { get; } = new();

    public AppConfig Config { get; } = AppConfig.Load();
    public ServerState State { get; private set; } = ServerState.Stopped;
    public DateTime? StartedAt { get; private set; }

    public event Action StateChanged;
    public event Action<string> LogLine;
    public event Action<ServerStats> StatsUpdated;
    public event Action<List<PlayerInfo>> PlayersUpdated;
    /// <summary>texto, porcentagem (-1 = sem porcentagem). texto null = esconder.</summary>
    public event Action<string, double> Progress;

    Process proc;
    RconClient rcon;
    bool manualStop;
    bool loopsStarted;
    long tailPos;
    string tailCarry = "";
    readonly List<DateTime> crashes = new();

    public string GameDir => Path.Combine(Config.ServerDir, "rust");
    public string SteamCmdDir => Path.Combine(Config.ServerDir, "steamcmd");
    public string ServerExe => Path.Combine(GameDir, "RustDedicated.exe");
    public string IdentityDir => Path.Combine(GameDir, "server", Config.Identity);
    public string LogDir => Path.Combine(Config.ServerDir, "logs");
    public string LogFile => Path.Combine(LogDir, "console.log");
    public bool IsInstalled => File.Exists(ServerExe);
    public bool IsProcessAlive => proc != null && !SafeHasExited(proc);
    public bool RconReady => rcon != null && rcon.Connected;

    static bool SafeHasExited(Process p)
    {
        try { return p.HasExited; } catch { return true; }
    }

    // ---------------------------------------------------------------- início

    public void Init()
    {
        SetState(IsInstalled ? ServerState.Stopped : ServerState.NotInstalled);
        TryAttachExisting();
        if (loopsStarted) return;
        loopsStarted = true;
        _ = Task.Run(TailLoop);
        _ = Task.Run(RconLoop);
        _ = Task.Run(StatsLoop);
    }

    /// <summary>Atualiza o estado depois de trocar a pasta do servidor.</summary>
    public void RefreshInstalled()
    {
        if (IsProcessAlive || State == ServerState.Updating) return;
        SetState(IsInstalled ? ServerState.Stopped : ServerState.NotInstalled);
    }

    void SetState(ServerState s)
    {
        State = s;
        StateChanged?.Invoke();
    }

    public void Log(string line) => LogLine?.Invoke(line);

    void ReportProgress(string text, double pct) => Progress?.Invoke(text, pct);

    void TryAttachExisting()
    {
        if (!IsInstalled) return;
        foreach (var p in Process.GetProcessesByName("RustDedicated"))
        {
            try
            {
                var file = p.MainModule?.FileName;
                if (!string.Equals(file, ServerExe, StringComparison.OrdinalIgnoreCase)) continue;
                proc = p;
                proc.EnableRaisingEvents = true;
                proc.Exited += OnExited;
                StartedAt = p.StartTime;
                tailPos = File.Exists(LogFile) ? Math.Max(0, new FileInfo(LogFile).Length - 60000) : 0;
                tailCarry = "";
                SetState(ServerState.Starting);
                Log("[MKZ] O servidor já estava ligado. Painel reconectado.");
                return;
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- linha de comando

    public string BuildArgs(bool withLogFile)
    {
        var c = Config;
        var sb = new StringBuilder();
        sb.Append("-batchmode -nographics");
        if (withLogFile) sb.Append($" -logFile \"{LogFile}\"");
        sb.Append($" +server.port {c.Port} +server.queryport {c.QueryPort}");
        sb.Append($" +rcon.port {c.RconPort} +rcon.password \"{Q(c.RconPassword)}\" +rcon.web 1");
        sb.Append($" +server.hostname \"{Q(c.Hostname)}\" +server.description \"{Q(c.Description)}\"");
        sb.Append($" +server.identity \"{Q(c.Identity)}\" +server.maxplayers {c.MaxPlayers}");
        sb.Append($" +server.saveinterval {c.SaveInterval}");
        if (c.UseCustomMap && !string.IsNullOrWhiteSpace(c.CustomMapUrl))
            sb.Append($" +server.levelurl \"{Q(c.CustomMapUrl.Trim())}\"");
        else
            sb.Append($" +server.worldsize {c.WorldSize} +server.seed {c.Seed}");
        if (c.DisableRustPlus) sb.Append(" +app.port -1");
        if (c.Pve) sb.Append(" +server.pve true");
        if (!string.IsNullOrWhiteSpace(c.ExtraArgs)) sb.Append(' ').Append(c.ExtraArgs.Trim());
        return sb.ToString();
    }

    static string Q(string s) => (s ?? "").Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");

    public void GenerateBatFiles()
    {
        try
        {
            Directory.CreateDirectory(Config.ServerDir);
            File.WriteAllText(Path.Combine(Config.ServerDir, "atualizar.bat"),
                "@echo off\r\n" +
                $"\"{Path.Combine(SteamCmdDir, "steamcmd.exe")}\" +force_install_dir \"{GameDir}\" +login anonymous +app_update {SteamCmd.RustAppId} validate +quit\r\n" +
                "pause\r\n");
            File.WriteAllText(Path.Combine(Config.ServerDir, "iniciar.bat"),
                "@echo off\r\n" +
                "rem Reserva: liga o servidor sem o painel do SERVER RUST MKZ\r\n" +
                $"cd /d \"{GameDir}\"\r\n" +
                $"RustDedicated.exe {BuildArgs(false)}\r\n" +
                "pause\r\n");
        }
        catch { }
    }

    // ---------------------------------------------------------------- ligar / desligar

    public Task StartAsync()
    {
        if (State is ServerState.Starting or ServerState.Running or ServerState.Stopping or ServerState.Updating)
            return Task.CompletedTask;
        if (!IsInstalled)
        {
            Log("[MKZ] O servidor ainda não está instalado. Use o botão Instalar no Painel.");
            return Task.CompletedTask;
        }

        Config.Save();
        RewriteUsersCfg(true);
        GenerateBatFiles();
        Directory.CreateDirectory(LogDir);
        try { if (File.Exists(LogFile)) File.Delete(LogFile); } catch { }
        tailPos = 0;
        tailCarry = "";
        manualStop = false;

        var psi = new ProcessStartInfo(ServerExe, BuildArgs(true))
        {
            WorkingDirectory = GameDir,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex)
        {
            Log("[MKZ] Não consegui ligar o servidor: " + ex.Message);
            return Task.CompletedTask;
        }
        proc.EnableRaisingEvents = true;
        proc.Exited += OnExited;
        StartedAt = DateTime.Now;
        SetState(ServerState.Starting);
        Log(Config.UseCustomMap
            ? "[MKZ] Ligando o servidor (mapa personalizado)..."
            : $"[MKZ] Ligando o servidor — mapa {Config.WorldSize} / seed {Config.Seed}. Na primeira vez o mapa é gerado e pode levar alguns minutos.");
        return Task.CompletedTask;
    }

    void OnExited(object sender, EventArgs e)
    {
        if (sender != proc) return;
        try { rcon?.Dispose(); } catch { }
        rcon = null;
        proc = null;
        StartedAt = null;
        bool wasManual = manualStop;
        SetState(IsInstalled ? ServerState.Stopped : ServerState.NotInstalled);
        PlayersUpdated?.Invoke(new List<PlayerInfo>());

        if (wasManual)
        {
            Log("[MKZ] Servidor desligado.");
            return;
        }

        Log("[MKZ] O servidor fechou sozinho (queda).");
        if (!Config.AutoRestartOnCrash) return;

        crashes.Add(DateTime.Now);
        crashes.RemoveAll(t => (DateTime.Now - t).TotalMinutes > 10);
        if (crashes.Count > 3)
        {
            Log("[MKZ] Caiu mais de 3 vezes em 10 minutos. Reinício automático pausado — veja o console.");
            return;
        }
        Log("[MKZ] Reiniciando sozinho em 10 segundos...");
        _ = Task.Run(async () =>
        {
            await Task.Delay(10000);
            if (State == ServerState.Stopped) UiThread.Post(() => _ = StartAsync());
        });
    }

    public async Task StopAsync()
    {
        var p = proc;
        if (p == null || SafeHasExited(p))
        {
            SetState(IsInstalled ? ServerState.Stopped : ServerState.NotInstalled);
            return;
        }
        manualStop = true;
        SetState(ServerState.Stopping);
        Log("[MKZ] Salvando e desligando o servidor...");

        bool sent = false;
        var r = rcon;
        if (r != null && r.Connected)
        {
            await r.SendAsync("server.save", 15000);
            await r.SendAsync("quit", 1500);
            sent = true;
        }
        else
        {
            Log("[MKZ] O painel ainda não estava conectado ao servidor; forçando o desligamento.");
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(sent ? 90 : 1));
        try { await p.WaitForExitAsync(cts.Token); } catch { }
        if (!SafeHasExited(p))
        {
            try { p.Kill(true); } catch { }
        }
    }

    public void ForceKill()
    {
        var p = proc;
        if (p == null) return;
        manualStop = true;
        Log("[MKZ] Forçando a parada (sem salvar)...");
        try { p.Kill(true); } catch { }
    }

    public async Task RestartAsync()
    {
        await StopAsync();
        for (int i = 0; i < 40 && proc != null; i++) await Task.Delay(250);
        await StartAsync();
    }

    // ---------------------------------------------------------------- instalar / atualizar

    public async Task<bool> InstallOrUpdateAsync()
    {
        if (IsProcessAlive)
        {
            Log("[MKZ] Desligue o servidor antes de atualizar.");
            return false;
        }
        SetState(ServerState.Updating);
        bool ok = false;
        try
        {
            ReportProgress("Preparando o SteamCMD...", -1);
            await SteamCmd.EnsureAsync(SteamCmdDir, Log);
            ReportProgress("Baixando o servidor do Rust...", -1);
            ok = await SteamCmd.InstallServerAsync(SteamCmdDir, GameDir, Log, ReportProgress);
            if (ok && Config.OxideInstalled)
            {
                ReportProgress("Reinstalando o Oxide (a atualização do Rust apaga ele)...", -1);
                await Oxide.InstallAsync(GameDir, Log);
            }
            GenerateBatFiles();
            Log(ok ? "[MKZ] Servidor instalado/atualizado com sucesso." : "[MKZ] Não foi possível concluir. Veja as mensagens do SteamCMD acima.");
        }
        catch (Exception ex)
        {
            Log("[MKZ] Erro ao instalar/atualizar: " + ex.Message);
        }
        finally
        {
            ReportProgress(null, 0);
            SetState(IsInstalled ? ServerState.Stopped : ServerState.NotInstalled);
        }
        return ok;
    }

    public async Task<bool> InstallOxideAsync()
    {
        if (IsProcessAlive) { Log("[MKZ] Desligue o servidor antes de instalar o Oxide."); return false; }
        if (!IsInstalled) { Log("[MKZ] Instale o servidor primeiro."); return false; }
        SetState(ServerState.Updating);
        try
        {
            ReportProgress("Instalando o Oxide...", -1);
            await Oxide.InstallAsync(GameDir, Log);
            Config.OxideInstalled = true;
            Config.Save();
            return true;
        }
        catch (Exception ex)
        {
            Log("[MKZ] Erro ao instalar o Oxide: " + ex.Message);
            return false;
        }
        finally
        {
            ReportProgress(null, 0);
            SetState(ServerState.Stopped);
        }
    }

    public async Task<bool> RemoveOxideAsync()
    {
        Config.OxideInstalled = false;
        Config.Save();
        Log("[MKZ] Removendo o Oxide (restaurando os arquivos originais do Rust)...");
        return await InstallOrUpdateAsync();
    }

    // ---------------------------------------------------------------- admins (users.cfg)

    string UsersCfgPath => Path.Combine(IdentityDir, "cfg", "users.cfg");
    static readonly Regex OwnerRx = new("^\\s*ownerid\\s+\"?(\\d{17})\"?\\s*(?:\"([^\"]*)\")?", RegexOptions.IgnoreCase);

    /// <summary>Escreve os admins no users.cfg. mergeFromFile = importa admins adicionados pelo console.</summary>
    public void RewriteUsersCfg(bool mergeFromFile, string removeId = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(UsersCfgPath));
            var keep = new List<string>();
            if (File.Exists(UsersCfgPath))
            {
                foreach (var line in File.ReadAllLines(UsersCfgPath))
                {
                    var m = OwnerRx.Match(line);
                    if (m.Success)
                    {
                        var id = m.Groups[1].Value;
                        if (mergeFromFile && id != removeId && !Config.Admins.Any(a => a.SteamId == id))
                            Config.Admins.Add(new AdminEntry { SteamId = id, Name = m.Groups[2].Value });
                    }
                    else if (line.Trim().Length > 0) keep.Add(line);
                }
            }
            var lines = Config.Admins
                .Where(a => AppConfig.ValidSteamId(a.SteamId))
                .Select(a => $"ownerid {a.SteamId} \"{(a.Name ?? "").Replace("\"", "")}\" \"MKZ\"")
                .Concat(keep);
            File.WriteAllLines(UsersCfgPath, lines);
            Config.Save();
        }
        catch (Exception ex)
        {
            Log("[MKZ] Não consegui gravar os admins: " + ex.Message);
        }
    }

    public async Task AddAdminAsync(string name, string steamId)
    {
        name = (name ?? "").Trim();
        if (Config.Admins.Any(a => a.SteamId == steamId))
            Config.Admins.First(a => a.SteamId == steamId).Name = name;
        else
            Config.Admins.Add(new AdminEntry { Name = name, SteamId = steamId });
        Config.Save();
        if (RconReady)
        {
            await Command($"ownerid {steamId} \"{name.Replace("\"", "")}\" \"MKZ\"");
            await Command("server.writecfg");
            Log($"[MKZ] {name} agora é admin. Ele precisa sair e entrar de novo no servidor.");
        }
        else RewriteUsersCfg(false);
    }

    public async Task RemoveAdminAsync(string steamId)
    {
        Config.Admins.RemoveAll(a => a.SteamId == steamId);
        Config.Save();
        if (RconReady)
        {
            await Command($"removeowner {steamId}");
            await Command("server.writecfg");
        }
        RewriteUsersCfg(false, steamId);
    }

    // ---------------------------------------------------------------- wipe

    /// <summary>Apaga o save do mapa atual (e, se full, blueprints e dados dos jogadores).</summary>
    public int Wipe(bool full)
    {
        if (IsProcessAlive) throw new InvalidOperationException("Desligue o servidor antes do wipe.");
        if (!Directory.Exists(IdentityDir)) return 0;
        int n = 0;
        foreach (var f in Directory.GetFiles(IdentityDir))
        {
            var name = Path.GetFileName(f).ToLowerInvariant();
            bool isMap = name.Contains(".sav") || name.EndsWith(".map");
            bool isPlayer = name.StartsWith("player.") || name.StartsWith("sv.files");
            if (isMap || (full && isPlayer))
            {
                try { File.Delete(f); n++; } catch { }
            }
        }
        Log(full ? $"[MKZ] Wipe completo feito ({n} arquivos apagados)." : $"[MKZ] Mapa apagado ({n} arquivos). O próximo início gera do zero.");
        return n;
    }

    // ---------------------------------------------------------------- comandos

    public async Task<string> Command(string cmd, int timeoutMs = 8000)
    {
        var r = rcon;
        if (r == null || !r.Connected) return null;
        return await r.SendAsync(cmd, timeoutMs);
    }

    // ---------------------------------------------------------------- laços em segundo plano

    async Task TailLoop()
    {
        while (true)
        {
            try { ReadNewLogText(); } catch { }
            await Task.Delay(300);
        }
    }

    void ReadNewLogText()
    {
        if (!File.Exists(LogFile)) return;
        using var fs = new FileStream(LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long len = fs.Length;
        if (len < tailPos) { tailPos = 0; tailCarry = ""; }
        if (len == tailPos) return;
        if (len - tailPos > 2_000_000) tailPos = len - 200_000;
        fs.Seek(tailPos, SeekOrigin.Begin);
        var buf = new byte[len - tailPos];
        int read = 0;
        while (read < buf.Length)
        {
            int n = fs.Read(buf, read, buf.Length - read);
            if (n <= 0) break;
            read += n;
        }
        tailPos += read;
        var text = tailCarry + Encoding.UTF8.GetString(buf, 0, read);
        var parts = text.Replace("\r\n", "\n").Split('\n');
        tailCarry = parts[^1];
        for (int i = 0; i < parts.Length - 1; i++) HandleLogLine(parts[i]);
    }

    void HandleLogLine(string raw)
    {
        var line = raw.TrimEnd('\r');
        if (line.Trim().Length == 0) return;
        if (line.StartsWith("(Filename:")) return;
        LogLine?.Invoke(line);
        if (line.Contains("Server startup complete")) SetRunning();
    }

    void SetRunning()
    {
        if (State != ServerState.Starting) return;
        SetState(ServerState.Running);
        Log("[MKZ] Servidor ONLINE! Entre pelo F1: client.connect 127.0.0.1:" + Config.Port);
    }

    async Task RconLoop()
    {
        while (true)
        {
            try
            {
                if (IsProcessAlive && State != ServerState.Stopping && !RconReady)
                {
                    var c = new RconClient();
                    if (await c.ConnectAsync("127.0.0.1", Config.RconPort, Config.RconPassword))
                    {
                        var old = rcon;
                        rcon = c;
                        try { old?.Dispose(); } catch { }
                    }
                    else c.Dispose();
                }
            }
            catch { }
            await Task.Delay(3000);
        }
    }

    async Task StatsLoop()
    {
        int tick = 0;
        while (true)
        {
            try
            {
                var p = proc;
                if (p != null && !SafeHasExited(p))
                {
                    var st = new ServerStats();
                    try
                    {
                        p.Refresh();
                        st.MemoryMb = p.WorkingSet64 / (1024 * 1024);
                    }
                    catch { }

                    if (RconReady)
                    {
                        var json = await Command("serverinfo", 5000);
                        if (!string.IsNullOrWhiteSpace(json) && json.TrimStart().StartsWith("{"))
                        {
                            ParseServerInfo(json, st);
                            st.FromRcon = true;
                            SetRunning();
                        }
                        if (tick % 2 == 0)
                        {
                            var pl = await Command("playerlist", 5000);
                            if (pl != null) PlayersUpdated?.Invoke(ParsePlayers(pl));
                        }
                    }
                    StatsUpdated?.Invoke(st);
                }
            }
            catch { }
            tick++;
            await Task.Delay(3000);
        }
    }

    static void ParseServerInfo(string json, ServerStats st)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        st.Players = GetInt(r, "Players");
        st.MaxPlayers = GetInt(r, "MaxPlayers");
        st.Queued = GetInt(r, "Queued");
        st.Joining = GetInt(r, "Joining");
        st.Entities = GetInt(r, "EntityCount");
        st.Uptime = GetInt(r, "Uptime");
        st.Fps = GetDouble(r, "Framerate");
        st.GameTime = GetString(r, "GameTime");
        st.Map = GetString(r, "Map");
    }

    static List<PlayerInfo> ParsePlayers(string json)
    {
        var list = new List<PlayerInfo>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                list.Add(new PlayerInfo
                {
                    SteamId = GetString(e, "SteamID"),
                    Name = GetString(e, "DisplayName"),
                    Address = GetString(e, "Address"),
                    Ping = GetInt(e, "Ping"),
                    ConnectedSeconds = GetInt(e, "ConnectedSeconds")
                });
            }
        }
        catch { }
        return list;
    }

    static int GetInt(JsonElement e, string name) => (int)Math.Round(GetDouble(e, name));

    static double GetDouble(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)) return d;
        if (v.ValueKind == JsonValueKind.String &&
            double.TryParse(v.GetString(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var d2)) return d2;
        return 0;
    }

    static string GetString(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return "";
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.GetRawText(),
            _ => ""
        };
    }
}
