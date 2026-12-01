using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace ServerRustMKZ;

static class Http
{
    public static readonly HttpClient Client = Create();

    static HttpClient Create()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("ServerRustMKZ/1.0");
        return c;
    }
}

static class SteamCmd
{
    const string Url = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip";
    public const string RustAppId = "258550";

    public static async Task EnsureAsync(string dir, Action<string> log)
    {
        var exe = Path.Combine(dir, "steamcmd.exe");
        if (File.Exists(exe)) return;
        Directory.CreateDirectory(dir);
        log("[MKZ] Baixando o SteamCMD (site da Valve)...");
        var zip = Path.Combine(dir, "steamcmd.zip");
        var bytes = await Http.Client.GetByteArrayAsync(Url);
        await File.WriteAllBytesAsync(zip, bytes);
        ZipFile.ExtractToDirectory(zip, dir, true);
        File.Delete(zip);
        log("[MKZ] SteamCMD pronto.");
    }

    public static async Task<bool> InstallServerAsync(string steamDir, string gameDir,
        Action<string> log, Action<string, double> progress)
    {
        Directory.CreateDirectory(gameDir);
        var rx = new Regex(@"progress:\s*([\d\.]+)", RegexOptions.IgnoreCase);

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            bool success = false;
            var psi = new ProcessStartInfo(Path.Combine(steamDir, "steamcmd.exe"),
                $"+force_install_dir \"{gameDir}\" +login anonymous +app_update {RustAppId} validate +quit")
            {
                WorkingDirectory = steamDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = new Process { StartInfo = psi };
            DataReceivedEventHandler handler = (s, e) =>
            {
                if (e.Data == null) return;
                var line = e.Data.Trim();
                if (line.Length == 0) return;
                log("[SteamCMD] " + line);
                var m = rx.Match(line);
                if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var pct))
                {
                    var what = line.Contains("verifying", StringComparison.OrdinalIgnoreCase)
                        ? "Verificando arquivos do servidor..." : "Baixando o servidor do Rust...";
                    progress(what, Math.Min(100, pct));
                }
                if (line.Contains($"Success! App '{RustAppId}'")) success = true;
            };
            p.OutputDataReceived += handler;
            p.ErrorDataReceived += handler;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            await p.WaitForExitAsync();

            if (success && File.Exists(Path.Combine(gameDir, "RustDedicated.exe"))) return true;
            if (attempt < 3) log($"[MKZ] O SteamCMD não terminou (tentativa {attempt}/3). Tentando de novo...");
        }
        return false;
    }
}

static class Oxide
{
    const string Url = "https://github.com/OxideMod/Oxide.Rust/releases/latest/download/Oxide.Rust.zip";

    public static string PluginsDir(string gameDir) => Path.Combine(gameDir, "oxide", "plugins");
    public static string DisabledDir(string gameDir) => Path.Combine(gameDir, "oxide", "plugins_desativados");
    public static string ConfigDir(string gameDir) => Path.Combine(gameDir, "oxide", "config");
    public static string DataDir(string gameDir) => Path.Combine(gameDir, "oxide", "data");
    public static string LogsDir(string gameDir) => Path.Combine(gameDir, "oxide", "logs");

    public static bool IsInstalled(string gameDir) =>
        File.Exists(Path.Combine(gameDir, "RustDedicated_Data", "Managed", "Oxide.Rust.dll"));

    public static async Task InstallAsync(string gameDir, Action<string> log)
    {
        log("[MKZ] Baixando o Oxide (uMod)...");
        var tmp = Path.Combine(Path.GetTempPath(), "Oxide.Rust.zip");
        var data = await Http.Client.GetByteArrayAsync(Url);
        await File.WriteAllBytesAsync(tmp, data);
        ZipFile.ExtractToDirectory(tmp, gameDir, true);
        File.Delete(tmp);
        Directory.CreateDirectory(PluginsDir(gameDir));
        Directory.CreateDirectory(DisabledDir(gameDir));
        log("[MKZ] Oxide instalado.");
    }
}

static class NetInfo
{
    public record Ip(string Kind, string Address, string Adapter);

    public static List<Ip> LocalIps()
    {
        var list = new List<Ip>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var desc = ni.Description ?? "";
                string kind =
                    desc.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase) ? "ZeroTier" :
                    desc.Contains("Radmin", StringComparison.OrdinalIgnoreCase) ? "Radmin VPN" :
                    desc.Contains("Hamachi", StringComparison.OrdinalIgnoreCase) ? "Hamachi" :
                    desc.Contains("Tailscale", StringComparison.OrdinalIgnoreCase) ? "Tailscale" :
                    desc.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VMware", StringComparison.OrdinalIgnoreCase) ? null :
                    "Rede local";
                if (kind == null) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var s = ua.Address.ToString();
                    if (s.StartsWith("169.254.")) continue;
                    list.Add(new Ip(kind, s, desc));
                }
            }
        }
        catch { }
        return list;
    }

    public static async Task<string> PublicIpAsync()
    {
        try
        {
            var s = (await Http.Client.GetStringAsync("https://api.ipify.org")).Trim();
            return IPAddress.TryParse(s, out _) ? s : null;
        }
        catch { return null; }
    }
}
