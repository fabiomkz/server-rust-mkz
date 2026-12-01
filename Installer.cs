using System.Diagnostics;
using Microsoft.Win32;

namespace ServerRustMKZ;

static class Installer
{
    public const string AppName = "SERVER RUST MKZ";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ServerRustMKZ";

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ServerRustMKZ");
    public static string InstalledExe => Path.Combine(InstallDir, AppName + ".exe");
    static string DesktopLnk => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
    static string StartMenuLnk => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");

    public static bool IsInstalled => File.Exists(InstalledExe);

    public static string Version
    {
        get
        {
            var v = typeof(Installer).Assembly.GetName().Version;
            return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static bool IsRunningFromInstallDir()
    {
        var p = Environment.ProcessPath;
        if (string.IsNullOrEmpty(p)) return false;
        return string.Equals(Path.GetFullPath(p), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);
    }

    public static bool AppIsOpen()
    {
        try
        {
            if (Mutex.TryOpenExisting(Program.MutexName, out var m))
            {
                m.Dispose();
                return true;
            }
        }
        catch { }
        return false;
    }

    public static void Install(string serverDir, bool desktop, bool startMenu)
    {
        Directory.CreateDirectory(InstallDir);
        File.Copy(Environment.ProcessPath, InstalledExe, true);

        var cfg = AppConfig.Load();
        cfg.ServerDir = serverDir;
        cfg.Save();
        Directory.CreateDirectory(serverDir);

        if (desktop) CreateShortcut(DesktopLnk);
        if (startMenu) CreateShortcut(StartMenuLnk);
        RegisterUninstall();
    }

    static void CreateShortcut(string lnkPath)
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return;
            dynamic shell = Activator.CreateInstance(t);
            dynamic lnk = shell.CreateShortcut(lnkPath);
            lnk.TargetPath = InstalledExe;
            lnk.WorkingDirectory = InstallDir;
            lnk.IconLocation = InstalledExe + ",0";
            lnk.Description = "Servidor Rust local para testes";
            lnk.Save();
        }
        catch { }
    }

    static void RegisterUninstall()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayIcon", InstalledExe + ",0");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "MKZ");
            k.SetValue("InstallLocation", InstallDir);
            k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    /// <summary>Chamado pelo "Desinstalar" do Windows (Aplicativos instalados).</summary>
    public static void RunUninstallFromArgs()
    {
        if (AppIsOpen())
        {
            MessageBox.Show("Feche o SERVER RUST MKZ antes de desinstalar.", AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show("Deseja desinstalar o SERVER RUST MKZ?", AppName,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        var cfg = AppConfig.Load();
        bool delServer = AskDeleteServer(cfg.ServerDir);
        KillServerIn(cfg.ServerDir);
        Uninstall(delServer, cfg.ServerDir);
        MessageBox.Show("SERVER RUST MKZ desinstalado.", AppName);
    }

    public static bool AskDeleteServer(string serverDir)
    {
        if (!Directory.Exists(serverDir)) return false;
        return MessageBox.Show(
            $"Apagar também os arquivos do servidor (pasta {serverDir}, cerca de 10 GB, com mapas salvos e plugins)?\n\n" +
            "Sim = apaga tudo\nNão = mantém a pasta do servidor",
            AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    public static void KillServerIn(string serverDir)
    {
        foreach (var p in Process.GetProcessesByName("RustDedicated"))
        {
            try
            {
                var file = p.MainModule?.FileName ?? "";
                if (file.StartsWith(serverDir, StringComparison.OrdinalIgnoreCase)) p.Kill(true);
            }
            catch { }
        }
    }

    public static void Uninstall(bool deleteServer, string serverDir)
    {
        try { if (File.Exists(DesktopLnk)) File.Delete(DesktopLnk); } catch { }
        try { if (File.Exists(StartMenuLnk)) File.Delete(StartMenuLnk); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

        var cmd = $"/c timeout /t 3 /nobreak >nul & rmdir /s /q \"{InstallDir}\" & rmdir /s /q \"{AppConfig.DataDir}\"";
        if (deleteServer && SafeToDelete(serverDir))
            cmd += $" & rmdir /s /q \"{serverDir}\"";
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", cmd)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            });
        }
        catch { }
    }

    static bool SafeToDelete(string dir)
    {
        try
        {
            var full = Path.GetFullPath(dir).TrimEnd('\\');
            if (full.Length <= 3) return false; // nunca apagar "C:\"
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (full.Equals(win, StringComparison.OrdinalIgnoreCase)) return false;
            if (full.Equals(user, StringComparison.OrdinalIgnoreCase)) return false;
            return Directory.Exists(full);
        }
        catch { return false; }
    }
}
