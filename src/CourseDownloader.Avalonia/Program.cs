using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using Avalonia.Media;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;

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
        if(args.Contains("--verify-package",StringComparer.Ordinal))
        {
            try
            {
                if(!string.IsNullOrEmpty(typeof(Program).Assembly.Location))throw new InvalidDataException("Esperado executável single-file.");
                CourseDownloader.Desktop.LicenseNotices.Verify();
                if(Path.GetFileName(Environment.ProcessPath)=="CourseDownloaderStudio-linux-x64-single" && CourseDownloader.Core.ReleaseUpdater.CurrentAsset()!="CourseDownloaderStudio-linux-x64-single")throw new InvalidDataException("Atualizador não reconheceu o formato single-file.");
                Console.WriteLine("PASS: single-file Linux and embedded license notices");return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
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
        var theme=new FluentTheme();
        theme.Palettes[ThemeVariant.Dark]=new ColorPaletteResources
        {
            Accent=Color.Parse("#38BDF8"),RegionColor=Color.Parse("#111827"),
            AltHigh=Color.Parse("#111827"),BaseHigh=Color.Parse("#F1F5F9"),
            ChromeLow=Color.Parse("#1E293B"),ChromeMediumLow=Color.Parse("#202A39"),
            ChromeMedium=Color.Parse("#283548"),ChromeHigh=Color.Parse("#475569"),
            ListLow=Color.Parse("#253246"),ListMedium=Color.Parse("#35465D")
        };
        theme.Palettes[ThemeVariant.Light]=new ColorPaletteResources
        {
            Accent=Color.Parse("#2563EB"),RegionColor=Color.Parse("#F8FAFC"),
            AltHigh=Colors.White,BaseHigh=Color.Parse("#172033"),
            ChromeLow=Color.Parse("#EEF2F7"),ChromeMediumLow=Color.Parse("#E2E8F0"),
            ChromeMedium=Color.Parse("#D6DFEA"),ChromeHigh=Color.Parse("#94A3B8"),
            ListLow=Color.Parse("#E2E8F0"),ListMedium=Color.Parse("#CBD5E1")
        };
        Styles.Add(theme);
        Resources.ThemeDictionaries[ThemeVariant.Dark]=new ResourceDictionary
        {
            ["StudioBackground"]=new SolidColorBrush(Color.Parse("#111827")),
            ["StudioSurface"]=new SolidColorBrush(Color.Parse("#1E293B")),
            ["StudioForeground"]=new SolidColorBrush(Color.Parse("#F1F5F9")),
            ["StudioBorder"]=new SolidColorBrush(Color.Parse("#334155"))
        };
        Resources.ThemeDictionaries[ThemeVariant.Light]=new ResourceDictionary
        {
            ["StudioBackground"]=new SolidColorBrush(Color.Parse("#F8FAFC")),
            ["StudioSurface"]=new SolidColorBrush(Colors.White),
            ["StudioForeground"]=new SolidColorBrush(Color.Parse("#172033")),
            ["StudioBorder"]=new SolidColorBrush(Color.Parse("#CBD5E1"))
        };
        Styles.Add(new Style(s=>s.OfType<Window>()){Setters={new Setter(Window.BackgroundProperty,new DynamicResourceExtension("StudioBackground")),new Setter(Window.ForegroundProperty,new DynamicResourceExtension("StudioForeground"))}});
        Styles.Add(new Style(s=>s.OfType<DataGrid>()){Setters={new Setter(DataGrid.BackgroundProperty,new DynamicResourceExtension("StudioSurface")),new Setter(DataGrid.BorderBrushProperty,new DynamicResourceExtension("StudioBorder")),new Setter(DataGrid.BorderThicknessProperty,new Thickness(1))}});
        Styles.Add(new StyleInclude(new Uri("avares://CourseDownloaderStudio.Avalonia/"))
        {Source=new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")});
        Styles.Add(new Style(s=>s.OfType<Expander>()) {Setters={new Setter(Expander.HorizontalAlignmentProperty,HorizontalAlignment.Stretch),new Setter(Expander.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch)}});
        Styles.Add(new Style(s=>s.OfType<Button>()) {Setters={new Setter(Button.MinHeightProperty,34d),new Setter(Button.PaddingProperty,new Thickness(10,6)),new Setter(Button.MarginProperty,new Thickness(0,0,8,6))}});
        Styles.Add(new Style(s=>s.OfType<ComboBox>()) {Setters={new Setter(ComboBox.MinHeightProperty,34d)}});
        Styles.Add(new Style(s=>s.OfType<TextBox>()) {Setters={new Setter(TextBox.MinHeightProperty,34d)}});
        Styles.Add(new Style(s=>s.OfType<TabItem>()){Setters={new Setter(TabItem.PaddingProperty,new Thickness(14,8)),new Setter(TabItem.MarginProperty,new Thickness(0,0,6,0))}});
        Styles.Add(new Style(s=>s.OfType<TabItem>().Class(":selected")){Setters={new Setter(TabItem.BackgroundProperty,new SolidColorBrush(Color.Parse("#1D4ED8"))),new Setter(TabItem.ForegroundProperty,Brushes.White)}});
        foreach(var (name,color) in new[]{("blue","#1D4ED8"),("green","#047857"),("red","#B91C1C"),("purple","#6D28D9"),("amber","#92400E")})
        {
            Styles.Add(new Style(s=>s.OfType<Button>().Class(name)){Setters={new Setter(Button.BackgroundProperty,new SolidColorBrush(Color.Parse(color))),new Setter(Button.ForegroundProperty,Brushes.White)}});
        }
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
