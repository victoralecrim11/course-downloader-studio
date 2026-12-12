using System.Windows;
using Microsoft.Win32;
using System.IO;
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
    internal void ImportTitlesFile(string path)
    {
        // Validate before touching the editor or returning any result.
        var text=StudioHelp.ReadTextList(path);
        var validated=CourseManifest.ApplyTitles(lessons,text);
        Titles.Text=text;
        Result=validated;
    }
    private void ImportTitlesClick(object sender,RoutedEventArgs e)
    {
        var picker=new OpenFileDialog{Filter="Arquivo de texto (*.txt)|*.txt",Multiselect=false};
        if(picker.ShowDialog(this)!=true)return;
        try{ImportTitlesFile(picker.FileName);DialogResult=true;}
        catch(Exception ex) when(ex is FormatException or IOException or UnauthorizedAccessException)
        {CountLabel.Text=ex.Message;}
    }
    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (Result != null) DialogResult = true;
    }
}