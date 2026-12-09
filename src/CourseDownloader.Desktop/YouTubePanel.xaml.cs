using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using Google.Apis.Upload;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using Microsoft.Win32;

namespace CourseDownloader.Desktop;

public sealed class UploadRow(int order, string title, string module, string path) : INotifyPropertyChanged
{
    public int Ordem { get; } = order;
    public string Title { get; set; } = title;
    public string Module { get; set; } = module;
    public string Path { get; } = path;
    public bool Selected { get; set; } = true;
    public string? VideoId { get; set; }
    private string status = "Aguardando";
    public string Status { get => status; set { status = value; PropertyChanged?.Invoke(this, new(nameof(Status))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class YouTubePanel : UserControl
{
    private readonly ObservableCollection<UploadRow> rows = new();
    private readonly Dictionary<string,string> uploaded = new(StringComparer.OrdinalIgnoreCase);
    private YouTubeService? service;
    private CancellationTokenSource? operation;
    private string channelId = "";
    internal Func<IEnumerable<UploadRow>>? Library { get; set; }
    internal Func<string>? Course { get; set; }
    internal bool IsBusy => operation != null;
    public YouTubePanel() { InitializeComponent(); Queue.ItemsSource = rows; }
    private void Busy(bool value) { Options.IsEnabled = Queue.IsEnabled = Authorized.IsEnabled = Upload.IsEnabled = !value; Cancel.IsEnabled = value; }
    private async void ConnectClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var dialog = new OpenFileDialog { Filter = "Credenciais OAuth desktop|*.json" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        operation = new CancellationTokenSource(TimeSpan.FromMinutes(5)); Busy(true);
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(dialog.FileName));
            var installed = json.RootElement.GetProperty("installed");
            var secrets = new ClientSecrets { ClientId = installed.GetProperty("client_id").GetString(), ClientSecret = installed.GetProperty("client_secret").GetString() };
            var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                new GoogleAuthorizationCodeFlow.Initializer { ClientSecrets = secrets },
                [YouTubeService.Scope.YoutubeForceSsl], "current-session", true, operation.Token, new NullDataStore());
            var candidate = new YouTubeService(new BaseClientService.Initializer { HttpClientInitializer = credential, ApplicationName = "Course Downloader Studio" });
            try
            {
                var request = candidate.Channels.List("snippet"); request.Mine = true;
                var response = await request.ExecuteAsync(operation.Token);
                var channel = response.Items?.SingleOrDefault() ?? throw new InvalidOperationException("Canal não identificado.");
                service?.Dispose(); service = candidate; channelId = channel.Id;
                Channel.Text = $"{channel.Snippet.Title} ({channel.Id})"; Status.Text = "Conta conectada nesta sessão.";
            }
            catch { candidate.Dispose(); throw; }
        }
        catch (OperationCanceledException) { Status.Text = "Conexão cancelada."; }
        catch { Status.Text = "Não foi possível conectar. Confira credenciais desktop, API, permissões e existência do canal."; }
        finally { operation.Dispose(); operation = null; Busy(false); }
    }
    private void DisconnectClick(object sender, RoutedEventArgs e) { service?.Dispose(); service = null; channelId = ""; Channel.Text = "Nenhuma conta conectada"; Status.Text = "Sessão local encerrada. Revogue o acesso na conta Google se desejar."; }
    private void Add(UploadRow row)
    {
        if (!rows.Any(x => string.Equals(x.Path,row.Path,StringComparison.OrdinalIgnoreCase))) rows.Add(row);
    }
    private void LoadClick(object sender, RoutedEventArgs e)
    {
        try { foreach (var row in Library?.Invoke() ?? []) Add(row); Status.Text = $"{rows.Count} MP4 na fila."; }
        catch { Status.Text = "Confira a biblioteca e a pasta de destino."; }
    }
    private void FilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Vídeos MP4|*.mp4", Multiselect = true };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            foreach (var path in dialog.FileNames) Add(new(rows.Count + 1, System.IO.Path.GetFileNameWithoutExtension(path), "", path));
    }
    private async void UploadClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        Queue.CommitEdit(DataGridEditingUnit.Cell,true); Queue.CommitEdit(DataGridEditingUnit.Row,true);
        if (service == null || Authorized.IsChecked != true || Audience.SelectedIndex < 1) { Status.Text = "Conecte a conta, confirme os direitos e selecione o público infantil."; return; }
        var selected = rows.Where(r => r.Selected && r.VideoId == null).OrderBy(r => r.Ordem).ToList();
        if (selected.Count == 0) { Status.Text = "Nenhum vídeo novo selecionado."; return; }
        if (selected.Any(r => !File.Exists(r.Path) || new FileInfo(r.Path).Length == 0 || string.IsNullOrWhiteSpace(r.Title) || r.Title.Length > 100)) { Status.Text = "Confira arquivos e títulos (máximo 100 caracteres)."; return; }
        var privacy = ((ComboBoxItem)Privacy.SelectedItem).Tag.ToString()!;
        var mode = PlaylistMode.SelectedIndex; var name = PlaylistName.Text.Trim(); var kids = Audience.SelectedIndex == 1;
        if (mode == 3 && string.IsNullOrWhiteSpace(name)) { Status.Text = "Informe o ID da playlist."; return; }
        if (MessageBox.Show(Window.GetWindow(this), $"Enviar {selected.Count} vídeos para {Channel.Text}? Visibilidade: {privacy}. A operação poderá criar playlists.", "Confirmar publicação", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        operation = new(); Busy(true);
        var token = operation.Token;
        var playlists = new Dictionary<string,string>();
        try
        {
            if (mode == 3)
            {
                var check = service.Playlists.List("snippet"); check.Id = name;
                var result = await check.ExecuteAsync(token);
                if (result.Items?.SingleOrDefault()?.Snippet.ChannelId != channelId) throw new InvalidOperationException("Playlist não pertence ao canal conectado.");
            }
            foreach (var row in selected)
            {
                token.ThrowIfCancellationRequested();
                var info = new FileInfo(row.Path);
                var key = $"{channelId}|{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
                if (uploaded.TryGetValue(key,out var previous)) { row.VideoId = previous; row.Status = "Já enviado nesta sessão"; continue; }
                row.Status = "Enviando...";
                var video = new Video { Snippet = new VideoSnippet { Title = row.Title, CategoryId = "27" }, Status = new VideoStatus { PrivacyStatus = privacy, SelfDeclaredMadeForKids = kids } };
                using var stream = File.OpenRead(row.Path);
                var request = service.Videos.Insert(video,"snippet,status",stream,"video/mp4");
                var progress = new Progress<IUploadProgress>(p => { if (row.VideoId == null && p.Status == UploadStatus.Uploading) row.Status = $"{100d*p.BytesSent/info.Length:0}%"; });
                request.ProgressChanged += p => ((IProgress<IUploadProgress>)progress).Report(p);
                var result = await request.UploadAsync(token);
                if (result.Status != UploadStatus.Completed || string.IsNullOrEmpty(request.ResponseBody?.Id)) { row.Status = "Envio não confirmado"; throw new IOException("Upload não confirmado. Confira o YouTube antes de repetir."); }
                row.VideoId = request.ResponseBody.Id; uploaded[key] = row.VideoId; row.Status = "Enviado: " + row.VideoId;
                if (mode > 0)
                {
                    var course = string.IsNullOrWhiteSpace(name) ? Course?.Invoke() ?? "Curso" : name;
                    var group = mode == 2 ? $"{course} - {(string.IsNullOrWhiteSpace(row.Module) ? "Sem módulo" : row.Module)}" : course;
                    try
                    {
                        string playlistId;
                        if (mode == 3) playlistId = name;
                        else if (!playlists.TryGetValue(group, out playlistId!))
                        {
                            var created = await service.Playlists.Insert(new Playlist { Snippet = new PlaylistSnippet { Title = group }, Status = new PlaylistStatus { PrivacyStatus = privacy } }, "snippet,status").ExecuteAsync(token);
                            playlists[group] = playlistId = created.Id;
                        }
                        await service.PlaylistItems.Insert(new PlaylistItem { Snippet = new PlaylistItemSnippet { PlaylistId = playlistId, ResourceId = new ResourceId { Kind = "youtube#video", VideoId = row.VideoId } } }, "snippet").ExecuteAsync(token);
                    }
                    catch { row.Status = "Enviado; playlist pendente"; throw; }
                }
            }
            Status.Text = "Fila enviada. O processamento dos vídeos ocorre no YouTube.";
        }
        catch (OperationCanceledException) { Status.Text = "Operação cancelada. Confira os vídeos no YouTube antes de repetir."; }
        catch { Status.Text = "Fila interrompida. Confira a conta, cota, playlist e vídeos já enviados antes de tentar novamente."; }
        finally { operation.Dispose(); operation = null; Busy(false); }
    }
    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();
}