using System.Text.Json;

namespace ServerRustMKZ;

public class AdminEntry
{
    public string Name { get; set; } = "";
    public string SteamId { get; set; } = "";
}

public class MapFavorite
{
    public string Name { get; set; } = "";
    public int Size { get; set; } = 3500;
    public string Seed { get; set; } = "";
    public bool Custom { get; set; }
    public string CustomUrl { get; set; } = "";
}

public class AppConfig
{
    public static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ServerRustMKZ");
    public static string ConfigFile => Path.Combine(DataDir, "config.json");

    public string ServerDir { get; set; } = @"C:\RustServerMKZ";
    public string Hostname { get; set; } = "Servidor de Teste MKZ";
    public string Description { get; set; } = "Servidor local de testes";
    public int MaxPlayers { get; set; } = 5;
    public string Identity { get; set; } = "mkz";
    public int Port { get; set; } = 28015;
    public int QueryPort { get; set; } = 28017;
    public int RconPort { get; set; } = 28016;
    public string RconPassword { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 12);
    public int WorldSize { get; set; } = 3500;
    public string Seed { get; set; } = "1602067570";
    public bool UseCustomMap { get; set; }
    public string CustomMapUrl { get; set; } = "";
    public int SaveInterval { get; set; } = 600;
    public bool DisableRustPlus { get; set; } = true;
    public bool Pve { get; set; }
    public bool AutoRestartOnCrash { get; set; } = true;
    public bool OxideInstalled { get; set; }
    public string ExtraArgs { get; set; } = "";
    public List<AdminEntry> Admins { get; set; } = new();
    public List<MapFavorite> Favorites { get; set; } = new();

    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFile))
            {
                var c = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigFile));
                if (c != null)
                {
                    c.Admins ??= new();
                    c.Favorites ??= new();
                    return c;
                }
            }
        }
        catch { }
        return new AppConfig();
    }

    public void Save()
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(ConfigFile, JsonSerializer.Serialize(this, Opts));
    }

    public static string CleanIdentity(string s)
    {
        var chars = (s ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-').ToArray();
        var r = new string(chars);
        return r.Length == 0 ? "mkz" : r.ToLowerInvariant();
    }

    public static bool ValidSeed(string s) =>
        long.TryParse(s, out var v) && v >= 0 && v <= int.MaxValue;

    public static bool ValidSteamId(string s) =>
        s != null && s.Length == 17 && s.StartsWith("7656") && s.All(char.IsDigit);
}
