using System.IO;
using System.Windows;

namespace CourseDownloader.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("--verify-package", StringComparer.Ordinal))
        {
            // Headless packaging check: no downloads or UI interaction.
            try
            {
                var paths = EnginePaths.Resolve(requireEmbedded: true);
                EnginePaths.VerifyExecutable(paths.Downloader, "--version");
                EnginePaths.VerifyExecutable(paths.FFmpeg, "-version");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine(ex);
                Shutdown(1);
            }
            return;
        }
        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}