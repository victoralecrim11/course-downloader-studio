using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using CourseDownloader.Core;
using Microsoft.Win32;

namespace CourseDownloader.Desktop;

public sealed class LessonRow(Lesson lesson) : INotifyPropertyChanged
{
    public int Ordem { get; set; } = lesson.Ordem;
    public string Titulo { get; set; } = lesson.Titulo;
    public string Url { get; set; } = lesson.Url;
    public string? Duracao { get; set; } = lesson.Duracao;
    private string status = "Na fila";
    public string Status { get => status; set { status = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public Lesson ToLesson() => new(Ordem, Titulo, Url, Duracao);
}
public partial class MainWindow : Window
{
    private readonly ObservableCollection<LessonRow> rows = [];
    private CancellationTokenSource? cancellation;
    private bool themeReady;
    public MainWindow()
    {
        InitializeComponent();
        Destination.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Cursos");
        LessonGrid.ItemsSource = rows;
        ThemeToggle.IsChecked = ThemePreferences.Load();
        ApplyTheme(ThemeToggle.IsChecked == true);
        themeReady = true;
    }
    private void ThemeChanged(object sender, RoutedEventArgs e)
    {
        if (!themeReady) return;
        var dark = ThemeToggle.IsChecked == true;
        ApplyTheme(dark);
        ThemePreferences.Save(dark);
    }
    private void ApplyTheme(bool dark)
    {
        ThemePreferences.Apply(this, dark);
        var label = dark ? "Tema claro" : "Tema escuro";
        ThemeToggle.Content = label;
        ThemeToggle.ToolTip = dark ? "Mudar para o tema claro" : "Mudar para o tema escuro";
        System.Windows.Automation.AutomationProperties.SetName(ThemeToggle, label);
    }
    private void LoadManifest(CourseManifest manifest)
    {
        rows.Clear();
        CourseName.Text = manifest.Curso;
        ModuleName.Text = manifest.Modulo ?? "";
        foreach (var lesson in manifest.Aulas) rows.Add(new(lesson));
        Summary.Text = $"{rows.Count} aula(s) importada(s). Confira títulos e ordem.";
        Progress.Value = 0;
    }
    private CourseManifest Current()
    {
        if (!LessonGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true) ||
            !LessonGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true))
            throw new FormatException("Corrija a edição da tabela.");
        return CourseManifest.Validate(new(CourseName.Text, ModuleName.Text, rows.Select(r => r.ToLesson()).ToList()));
    }
    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Selecione a pasta de destino" };
        if (dialog.ShowDialog() == true) Destination.Text = dialog.FolderName;
    }
    private void ImportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Listas de aulas|*.txt;*.csv;*.json" };
        if (dialog.ShowDialog() == true) Try(() => LoadManifest(CourseManifest.Import(dialog.FileName)));
    }
    private void PasteClick(object sender, RoutedEventArgs e)
    {
        Try(() =>
        {
            if (!Clipboard.ContainsText()) throw new FormatException("Copie a lista de aulas antes.");
            LoadManifest(CourseManifest.FromText(Clipboard.GetText(), CourseName.Text));
        });
    }
    private void ExportClick(object sender, RoutedEventArgs e)
    {
        Try(() =>
        {
            var manifest = Current();
            var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = "curso.json" };
            if (dialog.ShowDialog() == true)
                File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        });
    }
    private void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (LessonGrid.SelectedItem is LessonRow row) rows.Remove(row);
    }
    private void OpenClick(object sender, RoutedEventArgs e)
    {
        Try(() =>
        {
            var path = Path.GetFullPath(Destination.Text);
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("A pasta ainda não existe.");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        });
    }
    private async void StartClick(object sender, RoutedEventArgs e)
    {
        if (cancellation != null) return;
        try
        {
            if (Authorized.IsChecked != true) throw new InvalidOperationException("Confirme as autorizações antes de iniciar.");
            if (string.IsNullOrWhiteSpace(Destination.Text)) throw new FormatException("Informe a pasta de destino.");
            var manifest = Current();
            var path = manifest.Destination(Path.GetFullPath(Destination.Text));
            var engine = new DownloadEngine(Path.Combine(AppContext.BaseDirectory, "N_m3u8DL-RE.exe"), Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"));
            var selected = rows.ToDictionary(r => r.Ordem);
            cancellation = new();
            var token = cancellation.Token;
            int max = Concurrency.SelectedIndex + 1;
            SetBusy(true);
            Progress.Maximum = manifest.Aulas.Count;
            Progress.Value = 0;
            foreach (var row in rows) row.Status = "Na fila";
            int done = 0, failed = 0, skipped = 0;
            // Batches preserve dispatch order; filenames preserve playback order even in parallel.
            foreach (var batch in manifest.Aulas.Chunk(max))
            {
                if (token.IsCancellationRequested) break;
                await Task.WhenAll(batch.Select(async lesson =>
                {
                    var row = selected[lesson.Ordem];
                    row.Status = "Baixando...";
                    try
                    {
                        row.Status = await engine.DownloadAsync(lesson, path, token);
                        if (row.Status == "Concluído") done++; else skipped++;
                    }
                    catch (OperationCanceledException) { row.Status = "Cancelado"; }
                    catch (Exception) { row.Status = "Falhou — tente novamente"; failed++; }
                    Progress.Value++;
                    Summary.Text = $"Concluídas: {done} | existentes: {skipped} | falhas: {failed}";
                }));
            }
            if (token.IsCancellationRequested)
                foreach (var row in rows.Where(r => r.Status == "Na fila")) row.Status = "Cancelado";
            Summary.Text = $"Concluídas: {done} | existentes: {skipped} | falhas: {failed}" + (token.IsCancellationRequested ? " | Cancelado" : "");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Course Downloader Studio", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { cancellation?.Dispose(); cancellation = null; SetBusy(false); }
    }
    private void SetBusy(bool busy)
    {
        Options.IsEnabled = !busy; ImportActions.IsEnabled = !busy; LessonGrid.IsReadOnly = busy;
        Authorized.IsEnabled = !busy; StartButton.IsEnabled = !busy; CancelButton.IsEnabled = busy;
    }
    private void CancelClick(object sender, RoutedEventArgs e) => cancellation?.Cancel();
    private void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (cancellation != null) { e.Cancel = true; cancellation.Cancel(); Summary.Text = "Cancelando. Feche a janela após o término."; }
    }
    private static void Try(Action action)
    {
        try { action(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Course Downloader Studio", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}