using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;

namespace CourseDownloader.AvaloniaDesktop;
internal static class Program
{
    internal static bool VerifyUi;
    [STAThread]
    public static int Main(string[] args)
    {
        if(NativeInbox.IsInvocation(args))
        {
            NativeInbox.Run(Console.OpenStandardInput(),Console.OpenStandardOutput());return 0;
        }
        VerifyUi = args.Contains("--verify-ui");
        using var single=new Mutex(true,"CourseDownloaderStudio.Avalonia.UI",out var first);
        if(!first&&!VerifyUi){Console.Error.WriteLine("Studio já está aberto.");return 1;}
        return AppBuilder.Configure<StudioApp>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
public sealed class StudioApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new StudioWindow();
            desktop.MainWindow = window;
            if (Program.VerifyUi)
                window.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    try { window.VerifyUi(); desktop.Shutdown(0); }
                    catch (Exception ex) { Console.Error.WriteLine(ex.Message); desktop.Shutdown(1); }
                }, DispatcherPriority.Background);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
