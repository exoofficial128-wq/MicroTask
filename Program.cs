namespace MicroTask;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--selftest")) { SelfTest.Run(); return; }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        try
        {
            var job = ExeCompiler.ReadEmbedded();
            Application.Run(job == null ? new MainWindow() : new PlayerWindow(job));
        }
        catch (Exception e) { MessageBox.Show(e.Message, "MicroTask"); }
    }
}
