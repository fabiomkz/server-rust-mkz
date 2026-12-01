namespace ServerRustMKZ;

static class Program
{
    public const string MutexName = "ServerRustMKZ_SingleInstance";

    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => ShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

        if (args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            Installer.RunUninstallFromArgs();
            return;
        }

        // Rodando fora da pasta de instalação = modo instalador
        if (!Installer.IsRunningFromInstallDir())
        {
            Application.Run(new SetupForm());
            return;
        }

        using var mutex = new Mutex(true, MutexName, out bool created);
        if (!created)
        {
            MessageBox.Show("O SERVER RUST MKZ já está aberto.", "SERVER RUST MKZ",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Application.Run(new MainForm());
    }

    static void ShowError(Exception ex)
    {
        if (ex == null) return;
        try
        {
            var dir = AppConfig.DataDir;
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "erros.log"), $"[{DateTime.Now}] {ex}\r\n\r\n");
        }
        catch { }
        MessageBox.Show("Ocorreu um erro:\n\n" + ex.Message, "SERVER RUST MKZ",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
