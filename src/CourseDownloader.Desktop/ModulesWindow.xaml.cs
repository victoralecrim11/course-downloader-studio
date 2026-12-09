using System.Windows;
using System.Windows.Controls;
using CourseDownloader.Core;

namespace CourseDownloader.Desktop;

public partial class ModulesWindow : Window
{
    private readonly List<Lesson> lessons;
    public List<Lesson>? Result { get; private set; }
    public bool MoveFiles => MoveExisting.IsChecked == true;
    public ModulesWindow(List<Lesson> lessons)
    {
        this.lessons = lessons;
        InitializeComponent();
        Refresh();
    }
    private void InputsChanged(object sender, TextChangedEventArgs e) => Refresh();
    private void Refresh()
    {
        if (Prefix == null || Start == null || PerModule == null || Preview == null || Message == null || ApplyButton == null) return;
        try
        {
            if (!int.TryParse(Start.Text, out var start) || !int.TryParse(PerModule.Text, out var per))
                throw new FormatException("Informe números inteiros positivos.");
            Result = CourseManifest.ApplyModules(lessons, Prefix.Text, start, per);
            Preview.ItemsSource = Result;
            Message.Text = $"{Result.Count} aulas em {Result.Select(a => a.Modulo).Distinct().Count()} módulos. Arquivos existentes não serão movidos automaticamente.";
            ApplyButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            Result = null; Preview.ItemsSource = null; Message.Text = ex.Message; ApplyButton.IsEnabled = false;
        }
    }
    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (Result != null) DialogResult = true;
    }
}