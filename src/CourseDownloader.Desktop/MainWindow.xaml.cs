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
    private double? percent;
    private double? speed;
    private TimeSpan? eta;
    public double PercentValue => percent ?? 0;
    public string PercentText => percent.HasValue ? $"{percent:0.#}%" : "—";
    public string SpeedText => FormatSpeed(speed);
    public string EtaText => eta.HasValue ? eta.Value.ToString(@"hh\:mm\:ss") : "—";
    public double? BytesPerSecond => speed;
    public TimeSpan? Eta => eta;
    public bool Indeterminate => Status == "Baixando..." && !percent.HasValue;
    public static string FormatSpeed(double? value) => value is not { } b ? "—" :
        b >= 1048576 ? $"{b / 1048576:0.##} MB/s" : $"{b / 1024:0.##} KB/s";
    public void UpdateTelemetry(DownloadTelemetry sample)
    {
        if (sample.Percent.HasValue) percent = sample.Percent;
        if (sample.BytesPerSecond.HasValue) speed = sample.BytesPerSecond;
        if (sample.Eta.HasValue) eta = sample.Eta;
        NotifyTelemetry();
    }
    public void ResetTelemetry(bool completed = false)
    {
        percent = completed ? 100 : null; speed = null; eta = null; NotifyTelemetry();
    }
    private void NotifyTelemetry()
    {
        foreach (var name in new[] { nameof(PercentValue), nameof(PercentText), nameof(SpeedText), nameof(EtaText), nameof(Indeterminate) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
    private string status = "Na fila";
    public string Status { get => status; set { status = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status))); NotifyTelemetry(); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public Lesson ToLesson() => new(Ordem, Titulo, Url, Duracao);
}
public partial class MainWindow : Window
{
    private readonly ObservableCollection<LessonRow> rows = [];
    private CancellationTokenSource? cancellation;
    private bool themeReady;
    private readonly Dictionary<int, DownloadJobGate> gates = new();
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
        Metrics.Text = "Ativos: 0 | Velocidade: - | Restante: -";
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
        Try(() =>
        {
            var dialog = new OpenFileDialog { Filter = "Listas de aulas|*.txt;*.csv;*.json" };
            if (dialog.ShowDialog(this) == true) ImportFile(dialog.FileName);
        });
    }
    private void ImportFile(string path) => LoadManifest(CourseManifest.Import(path, CourseName.Text, ModuleName.Text));

    // Real WPF rendering regression: a valid import must instantiate the progress cells.
    internal void VerifyImportRendering(string path)
    {
        ImportFile(path);
        if (rows.Count != 2) throw new InvalidOperationException("Expected two imported lessons.");
        LessonGrid.ScrollIntoView(rows[0], LessonGrid.Columns[4]);
        UpdateLayout();
        Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => { }));
        var cell = LessonGrid.Columns[4].GetCellContent(rows[0])
            ?? throw new InvalidOperationException("Progress cell was not rendered.");
        var bar = FindProgressBar(cell) ?? throw new InvalidOperationException("ProgressBar missing.");
        rows[0].UpdateTelemetry(new DownloadTelemetry(42, 1048576, TimeSpan.FromSeconds(10)));
        Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => { }));
        if (Math.Abs(bar.Value - 42) > 0.01)
            throw new InvalidOperationException("Progress binding did not update.");
    }
    private static System.Windows.Controls.ProgressBar? FindProgressBar(DependencyObject element)
    {
        if (element is System.Windows.Controls.ProgressBar bar) return bar;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(element); i++)
            if (FindProgressBar(System.Windows.Media.VisualTreeHelper.GetChild(element, i)) is { } found)
                return found;
        return null;
    }

    private void PasteClick(object sender, RoutedEventArgs e)
    {
        Try(() =>
        {
            if (!Clipboard.ContainsText()) throw new FormatException("Copie a lista de aulas antes.");
            LoadManifest(CourseManifest.PreserveMetadata(CourseManifest.FromText(Clipboard.GetText(), string.IsNullOrWhiteSpace(CourseName.Text) ? "Curso" : CourseName.Text), CourseName.Text, ModuleName.Text));
        });
    }
    private void TitlesClick(object sender, RoutedEventArgs e)
    {
        Try(() =>
        {
            var manifest = Current();
            var dialog = new TitlesWindow(manifest.Aulas) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.Result == null) return;
            var renamed = dialog.Result.ToDictionary(a => a.Ordem);
            int moved = 0;
            string? directory = null;
            if (dialog.RenameFiles)
            {
                if (string.IsNullOrWhiteSpace(Destination.Text)) throw new FormatException("Informe a pasta de destino.");
                directory = manifest.Destination(Path.GetFullPath(Destination.Text));
                if (MessageBox.Show(this, "Confirme a ordem e a pasta dos arquivos:\n" + directory +
                    "\n\nOs MP4 que correspondem aos nomes antigos serão renomeados sem sobrescrever arquivos. Continuar?",
                    "Renomear arquivos existentes", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                moved = LessonFileRenamer.Rename(directory, manifest.Aulas, dialog.Result);
            }
            foreach (var row in rows)
            {
                if (row.Titulo == renamed[row.Ordem].Titulo) continue;
                row.Titulo = renamed[row.Ordem].Titulo;
                var exists = directory != null && File.Exists(Path.Combine(directory, CourseManifest.FileStem(row.ToLesson()) + ".mp4"));
                row.Status = exists ? "Já existe (ignorado)" : "Na fila";
                row.ResetTelemetry(completed: exists);
            }
            LessonGrid.Items.Refresh();
            RefreshMetrics();
            Summary.Text = $"{rows.Count} títulos associados por ordem. " +
                (dialog.RenameFiles ? $"{moved} arquivos renomeados." : "Arquivos já baixados não foram renomeados.");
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
            var paths = EnginePaths.Resolve();
            var engine = new DownloadEngine(paths.Downloader, paths.FFmpeg);
            var selected = rows.ToDictionary(r => r.Ordem);
            var text = Concurrency.Text.Trim();
            int? limit = null;
            if (!text.Equals("Ilimitado", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(text, out int value) || value < 1) throw new FormatException("Informe um número positivo ou Ilimitado.");
                limit = value;
            }
            if ((!limit.HasValue || limit > 8) && MessageBox.Show(
                "Muitos downloads simultâneos podem sobrecarregar a máquina, a rede e o servidor. Continue somente com permissão e respeite os limites do serviço. Deseja prosseguir?",
                "Concorrência alta", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            string? maxSpeed = null;
            if (!string.IsNullOrWhiteSpace(SpeedLimit.Text))
            {
                if (!int.TryParse(SpeedLimit.Text, out int mbps) || mbps <= 0) throw new FormatException("Informe um limite inteiro positivo em Mbps.");
                maxSpeed = mbps.ToString(System.Globalization.CultureInfo.InvariantCulture) + "M";
            }
            int retries = Math.Max(0, RetryCount.SelectedIndex);
            cancellation = new();
            var token = cancellation.Token;
            foreach (var lesson in manifest.Aulas) gates.Add(lesson.Ordem, new());
            SetBusy(true);
            Progress.Maximum = manifest.Aulas.Count;
            Progress.Value = 0;
            foreach (var row in rows) { row.Status = "Na fila"; row.ResetTelemetry(); }
            RefreshMetrics();
            await DownloadQueue.RunAsync(manifest.Aulas, limit.HasValue ? Math.Min(limit.Value, manifest.Aulas.Count) : null, async (lesson, slots, global) =>
            {
                var row = selected[lesson.Ordem];
                var gate = gates[lesson.Ordem];
                int failures = 0;
                int generation = 0;
                try
                {
                    while (true)
                    {
                        global.ThrowIfCancellationRequested();
                        await gate.WaitAsync(global);
                        row.Status = "Na fila"; RefreshMetrics();
                        var acquired = false;
                        try
                        {
                            if (slots != null) { await slots.WaitAsync(global); acquired = true; }
                            if (gate.IsPaused) continue;
                            var attempt = gate.Begin(global);
                            var currentGeneration = ++generation;
                            row.ResetTelemetry();
                            row.Status = "Baixando..."; RefreshMetrics();
                            var progress = new Progress<DownloadTelemetry>(sample =>
                            {
                                if (currentGeneration == generation && !attempt.IsCancellationRequested && row.Status == "Baixando...")
                                { row.UpdateTelemetry(sample); RefreshMetrics(); }
                            });
                            row.Status = await engine.DownloadAsync(lesson, path, attempt, progress, maxSpeed);
                            row.ResetTelemetry(completed: true);
                            break;
                        }
                        catch (OperationCanceledException) when (!global.IsCancellationRequested)
                        {
                            row.Status = gate.IsPaused ? "Pausado" : "Na fila"; row.ResetTelemetry();
                        }
                        catch (IOException) when (!global.IsCancellationRequested && !gate.IsPaused && failures < retries)
                        {
                            failures++;
                            row.Status = $"Nova tentativa {failures}/{retries}"; row.ResetTelemetry();
                        }
                        finally
                        {
                            generation++;
                            gate.End();
                            if (acquired) slots!.Release();
                            RefreshMetrics();
                        }
                        if (row.Status.StartsWith("Nova tentativa")) await Task.Delay(TimeSpan.FromSeconds(3 * failures), global);
                    }
                }
                catch (OperationCanceledException) { row.Status = "Cancelado"; row.ResetTelemetry(); }
                catch (Exception) { row.Status = "Falhou - tente novamente"; row.ResetTelemetry(); }
                finally { RefreshMetrics(); }
            }, token);
            RefreshMetrics();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Course Downloader Studio", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally
        {
            foreach (var gate in gates.Values) gate.Dispose();
            gates.Clear(); cancellation?.Dispose(); cancellation = null; SetBusy(false);
        }
    }
    private void RefreshMetrics()
    {
        int done = rows.Count(r => r.Status == "Concluído");
        int skipped = rows.Count(r => r.Status.StartsWith("Já existe"));
        int failed = rows.Count(r => r.Status.StartsWith("Falhou"));
        int canceled = rows.Count(r => r.Status == "Cancelado");
        int paused = rows.Count(r => r.Status == "Pausado");
        var active = rows.Where(r => r.Status == "Baixando...").ToArray();
        double? speed = active.Any(r => r.BytesPerSecond.HasValue) ? active.Sum(r => r.BytesPerSecond ?? 0) : null;
        var eta = active.Length > 0 && active.All(r => r.Eta.HasValue) ? active.Max(r => r.Eta) : null;
        Progress.Value = done + skipped + failed + canceled;
        Metrics.Text = $"Ativos: {active.Length} | Velocidade medida: {LessonRow.FormatSpeed(speed)} | Restante dos ativos: {(eta.HasValue ? eta.Value.ToString(@"hh\:mm\:ss") : "—")}";
        Summary.Text = $"Concluídas: {done} | Existentes: {skipped} | Falhas: {failed} | Pausadas: {paused} | Canceladas: {canceled}";
    }
    private void PauseClick(object sender, RoutedEventArgs e)
    {
        if (LessonGrid.SelectedItem is LessonRow row && gates.TryGetValue(row.Ordem, out var gate) &&
            (row.Status == "Baixando..." || row.Status == "Na fila" || row.Status.StartsWith("Nova tentativa")))
        { gate.Pause(); row.Status = "Pausado"; row.ResetTelemetry(); RefreshMetrics(); }
    }
    private void ResumeClick(object sender, RoutedEventArgs e)
    {
        if (LessonGrid.SelectedItem is LessonRow row && gates.TryGetValue(row.Ordem, out var gate) && gate.IsPaused)
        { gate.Resume(); row.Status = "Na fila"; RefreshMetrics(); }
    }
    private void SetBusy(bool busy)
    {
        Options.IsEnabled = !busy; ImportActions.IsEnabled = !busy; LessonGrid.IsReadOnly = busy;
        Authorized.IsEnabled = !busy; StartButton.IsEnabled = !busy; CancelButton.IsEnabled = busy; PauseButton.IsEnabled = busy; ResumeButton.IsEnabled = busy;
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