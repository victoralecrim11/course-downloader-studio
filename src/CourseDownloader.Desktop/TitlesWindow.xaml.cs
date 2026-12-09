using System.Windows;
using System.Windows.Controls;
using CourseDownloader.Core;

namespace CourseDownloader.Desktop;

public partial class TitlesWindow : Window
{
    private readonly List<Lesson> lessons;
    public List<Lesson>? Result { get; private set; }
    public bool RenameFiles => RenameExisting.IsChecked == true;
    public TitlesWindow(List<Lesson> lessons)
    {
        this.lessons = lessons;
        InitializeComponent();
        CountLabel.Text = $"Esperados: {lessons.Count} títulos.";
    }
    private void TitlesChanged(object sender, TextChangedEventArgs e)
    {
        if (Preview == null || ApplyButton == null || CountLabel == null) return;
        try
        {
            Result = CourseManifest.ApplyTitles(lessons, Titles.Text);
            Preview.ItemsSource = Result;
            CountLabel.Text = $"{Result.Count} de {lessons.Count} títulos associados. Confira a ordem.";
            ApplyButton.IsEnabled = true;
        }
        catch (FormatException ex)
        {
            Result = null; Preview.ItemsSource = null; CountLabel.Text = ex.Message; ApplyButton.IsEnabled = false;
        }
    }
    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (Result != null) DialogResult = true;
    }
}