using System.Diagnostics;
using CourseDownloader.Core;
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
    private bool selected = true;
    public bool Selected { get => selected; set { selected = value; Changed(); } }
    public string? VideoId { get; set; }
    public string? ChannelId { get; set; }
    public string? PlaylistId { get; set; }
    public bool PlaylistPending { get; set; }
    public string PlaylistIssue { get; set; } = "";
    public UploadState State { get; private set; } = UploadState.Waiting;
    public string Status => State switch {
        UploadState.Sending => "Enviando ao YouTube",
        UploadState.Received => "Recebido / processando",
        UploadState.Processed => "Processado",
        UploadState.Failed => "Falhou",
        UploadState.Rejected => "Rejeitado",
        UploadState.Unconfirmed => "Envio não confirmado",
        UploadState.Cancelled => "Cancelado",
        _ => "Aguardando"
    };
    public string Detail { get; private set; } = "";
    public long Sent { get; private set; }
    public long Total { get; private set; }
    public double Percent => VideoId != null ? 100 : Total > 0 ? Math.Clamp(100d * Sent / Total,0,100) : 0;
    public string PercentText => $"{Percent:0}%";
    public string Speed { get; private set; } = "—";
    public string Remaining { get; private set; } = "—";
    public void SetState(UploadState state, string detail = "")
    {
        State=state; Detail=detail;
        if(state != UploadState.Sending) { Speed="—"; Remaining="—"; }
        Changed();
    }
    public void SetProgress(long sent,long total,double elapsed)
    {
        Sent=Math.Clamp(sent,0,total);Total=total;
        double speed=elapsed>0?Sent/elapsed:0;
        Speed=speed>0?$"{speed/1048576:0.00} MB/s":"—";
        var seconds=speed>0?(total-Sent)/speed:double.PositiveInfinity;
        Remaining=seconds>=0&&seconds<864000?TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss"):"—";
        Changed();
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed() => PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(null));
}

public partial class YouTubePanel : UserControl
{
    private readonly ObservableCollection<UploadRow> rows = new();
    private readonly Dictionary<string,string> uploaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> playlists = new(StringComparer.Ordinal);
    private YouTubeService? service;
    private CancellationTokenSource? operation;
    private string channelId = "";
    internal Func<IEnumerable<UploadRow>>? Library { get; set; }
    internal Func<string>? Course { get; set; }
    internal bool IsBusy => operation != null;
    public YouTubePanel() { InitializeComponent(); Queue.ItemsSource = rows; RefreshCounters(); }
    private void Busy(bool value) { Options.IsEnabled = Authorized.IsEnabled = Upload.IsEnabled = !value; Queue.IsReadOnly = value; Cancel.IsEnabled = value; }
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
                if (rows.Any(r => r.ChannelId != null && r.ChannelId != channel.Id)) throw new InvalidOperationException("A fila contém vídeos de outro canal.");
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
        if (!rows.Any(x => string.Equals(x.Path,row.Path,StringComparison.OrdinalIgnoreCase))) { rows.Add(row); row.PropertyChanged += (_,_) => RefreshCounters(); RefreshCounters(); }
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
    private void RefreshCounters()
    {
        var selected=rows.Where(r=>r.Selected).ToList();
        int received=selected.Count(r=>r.VideoId!=null);
        int processed=selected.Count(r=>r.State==UploadState.Processed);
        int pending=selected.Count(r=>r.State==UploadState.Received);
        int failed=selected.Count(r=>r.State is UploadState.Failed or UploadState.Rejected);
        int uncertain=selected.Count(r=>r.State is UploadState.Unconfirmed or UploadState.Cancelled);
        int waiting=selected.Count(r=>r.State==UploadState.Waiting);
        int active=selected.Count(r=>r.State==UploadState.Sending);
        Counters.Text=$"Selecionados: {selected.Count} | Recebidos (total): {received} | Processados: {processed} | Processando: {pending} | Falhas/rejeições: {failed} | Não confirmados/cancelados: {uncertain} | Aguardando: {waiting} | Enviando: {active} | Playlists pendentes: {selected.Count(r=>r.PlaylistPending)}";
        OverallProgress.Value=selected.Count==0?0:selected.Average(r=>r.Percent);
    }
    private static string? Reason(Exception? ex)
    {
        if(ex is Google.GoogleApiException api)
        {
            var reason=api.Error?.Errors?.FirstOrDefault()?.Reason;
            if(reason!=null && System.Text.RegularExpressions.Regex.IsMatch(reason,@"^[a-zA-Z0-9_]{1,80}$"))return reason;
            return "HTTP_"+(int)api.HttpStatusCode;
        }
        return null;
    }
    private static string Describe(Exception? ex) => Reason(ex) is string reason
        ? UploadOutcome.Explain(reason) + " (" + reason + ")"
        : ex is IOException ? "Falha de arquivo ou comunicação; confirme no YouTube antes de repetir."
        : "Resposta não confirmada; confira a conta e o YouTube Studio.";
    private async Task RefreshRemote(CancellationToken token)
    {
        if(service==null)return;
        foreach(var batch in rows.Where(r=>r.VideoId!=null&&r.ChannelId==channelId).Chunk(50))
        {
            var req=service.Videos.List("status,processingDetails");
            req.Id=string.Join(",",batch.Select(r=>r.VideoId));
            var response=await req.ExecuteAsync(token);
            foreach(var row in batch)
            {
                var video=response.Items?.FirstOrDefault(v=>v.Id==row.VideoId);
                if(video==null){row.SetState(UploadState.Unconfirmed,"ID não encontrado; confira o canal. Não reenviar automaticamente.");continue;}
                var state=UploadOutcome.FromRemote(video.Status?.UploadStatus,video.ProcessingDetails?.ProcessingStatus);
                var reason=video.Status?.RejectionReason??video.Status?.FailureReason??video.ProcessingDetails?.ProcessingFailureReason;
                var detail=state is UploadState.Failed or UploadState.Rejected?UploadOutcome.Explain(reason):state==UploadState.Received?"Arquivo recebido; processamento remoto pendente.":"Processamento confirmado pelo YouTube.";
                if(row.PlaylistPending)detail+=" Playlist pendente: "+row.PlaylistIssue;
                row.SetState(state,detail);
            }
        }
    }
    private async void RefreshClick(object sender,RoutedEventArgs e)
    {
        if(IsBusy)return;
        if(service==null){Status.Text="Conecte sua conta primeiro.";return;}
        operation=new();Busy(true);
        try { await RefreshRemote(operation.Token); Status.Text="Situações dos IDs conhecidos atualizadas. Nenhum upload realizado."; }
        catch(OperationCanceledException){Status.Text="Consulta cancelada.";}
        catch(Exception ex){Status.Text="Consulta interrompida: "+Describe(ex);}
        finally{operation.Dispose();operation=null;Busy(false);RefreshCounters();}
    }
    private void VerifyChannelClick(object sender,RoutedEventArgs e)
    {
        try{Process.Start(new ProcessStartInfo("https://www.youtube.com/verify"){UseShellExecute=true});}
        catch{Status.Text="Abra https://www.youtube.com/verify no navegador.";}
    }
    private async void UploadClick(object sender, RoutedEventArgs e)
    {
        if(IsBusy)return;
        Queue.CommitEdit(DataGridEditingUnit.Cell,true);Queue.CommitEdit(DataGridEditingUnit.Row,true);
        if(service==null||Authorized.IsChecked!=true||Audience.SelectedIndex<1){Status.Text="Conecte a conta, confirme os direitos e selecione o público infantil.";return;}
        var selected=rows.Where(r=>r.Selected&&r.VideoId==null&&(r.State==UploadState.Waiting||r.State==UploadState.Failed)).OrderBy(r=>r.Ordem).ToList();
        if(selected.Count==0){Status.Text="Nenhum vídeo elegível. Confira os envios não confirmados no YouTube antes de repetir.";return;}
        var privacy=((ComboBoxItem)Privacy.SelectedItem).Tag.ToString()!;
        var mode=PlaylistMode.SelectedIndex;var name=PlaylistName.Text.Trim();var kids=Audience.SelectedIndex==1;
        if(mode==3&&string.IsNullOrWhiteSpace(name)){Status.Text="Informe o ID da playlist.";return;}
        if(MessageBox.Show(Window.GetWindow(this),$"Enviar {selected.Count} vídeos autorizados para {Channel.Text}? Visibilidade: {privacy}. Confira se já existem no canal.", "Confirmar publicação",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        operation=new();Busy(true);
        var token=operation.Token;
        UploadRow? current=null;
        string? stopped=null;
        try
        {
            if(mode==3)
            {
                var check=service.Playlists.List("snippet");check.Id=name;
                var result=await check.ExecuteAsync(token);
                if(result.Items?.SingleOrDefault()?.Snippet.ChannelId!=channelId)throw new InvalidOperationException("Playlist não pertence ao canal conectado.");
            }
            foreach(var row in selected)
            {
                token.ThrowIfCancellationRequested();
                current=row;
                FileInfo info;
                FileStream stream;
                try
                {
                    info=new FileInfo(row.Path);
                    if(!info.Exists||info.Length==0||string.IsNullOrWhiteSpace(row.Title)||row.Title.Length>100)throw new IOException();
                    stream=File.OpenRead(row.Path);
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
                {row.SetState(UploadState.Failed,"Arquivo ausente, inacessível ou título inválido (1 a 100 caracteres).");current=null;continue;}
                using(stream)
                {
                    var key=$"{channelId}|{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
                    if(uploaded.TryGetValue(key,out var previous)){row.VideoId=previous;row.ChannelId=channelId;row.SetState(UploadState.Received,"Já recebido nesta sessão.");current=null;continue;}
                    var elapsed=Stopwatch.StartNew();
                    row.SetProgress(0,info.Length,0);row.SetState(UploadState.Sending,"Aguardando confirmação do servidor.");
                    Status.Text=$"Enviando {row.Ordem}: {row.Title}";
                    var video=new Video{Snippet=new VideoSnippet{Title=row.Title,CategoryId="27"},Status=new VideoStatus{PrivacyStatus=privacy,SelfDeclaredMadeForKids=kids}};
                    var request=service.Videos.Insert(video,"snippet,status",stream,"video/mp4");
                    var progress=new Progress<IUploadProgress>(p=>{if(row.State==UploadState.Sending&&p.Status==UploadStatus.Uploading)row.SetProgress(p.BytesSent,info.Length,elapsed.Elapsed.TotalSeconds);});
                    request.ProgressChanged+=p=>((IProgress<IUploadProgress>)progress).Report(p);
                    IUploadProgress result;
                    try {result=await request.UploadAsync(token);}
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex)
                    {
                        var reason=Reason(ex);var safe=UploadOutcome.ContinueAfterUploadError(reason);
                        row.SetState(UploadOutcome.IsDefiniteFailure(reason)?UploadState.Failed:UploadState.Unconfirmed,Describe(ex));
                        if(safe){current=null;continue;}stopped=row.Detail;break;
                    }
                    if(result.Status!=UploadStatus.Completed||string.IsNullOrEmpty(request.ResponseBody?.Id))
                    {
                        var reason=Reason(result.Exception);var safe=UploadOutcome.ContinueAfterUploadError(reason);
                        row.SetState(UploadOutcome.IsDefiniteFailure(reason)?UploadState.Failed:UploadState.Unconfirmed,Describe(result.Exception));
                        if(safe){current=null;continue;}stopped=row.Detail;break;
                    }
                    row.VideoId=request.ResponseBody.Id;row.ChannelId=channelId;uploaded[key]=row.VideoId;
                    row.SetProgress(info.Length,info.Length,elapsed.Elapsed.TotalSeconds);
                    row.SetState(UploadState.Received,"Arquivo recebido; processamento remoto pendente.");
                }
                if(mode>0)
                {
                    row.PlaylistPending=true;
                    try
                    {
                        var course=string.IsNullOrWhiteSpace(name)?Course?.Invoke()??"Curso":name;
                        var group=mode==2?$"{course} - {(string.IsNullOrWhiteSpace(row.Module)?"Sem módulo":row.Module)}":course;
                        string playlistId;
                        var playlistKey=channelId+"|"+privacy+"|"+mode+"|"+group;
                        if(mode==3)playlistId=name;
                        else if(!playlists.TryGetValue(playlistKey,out playlistId!))
                        {
                            var created=await service.Playlists.Insert(new Playlist{Snippet=new PlaylistSnippet{Title=group},Status=new PlaylistStatus{PrivacyStatus=privacy}},"snippet,status").ExecuteAsync(token);
                            playlists[playlistKey]=playlistId=created.Id;
                        }
                        row.PlaylistId=playlistId;
                        await service.PlaylistItems.Insert(new PlaylistItem{Snippet=new PlaylistItemSnippet{PlaylistId=playlistId,ResourceId=new ResourceId{Kind="youtube#video",VideoId=row.VideoId}}},"snippet").ExecuteAsync(token);
                        row.PlaylistPending=false;row.SetState(UploadState.Received,"Arquivo recebido e incluído na playlist.");
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){row.PlaylistIssue=Describe(ex);row.SetState(UploadState.Received,"Playlist pendente: "+row.PlaylistIssue);stopped=row.Detail;break;}
                }
                current=null;
            }
            try{await RefreshRemote(token);}
            catch(OperationCanceledException){throw;}
            catch(Exception ex){stopped=(stopped==null?"":stopped+" | ")+"Consulta de processamento indisponível: "+Describe(ex);}
            Status.Text=stopped==null?"Fila finalizada. Atualize a situação para acompanhar o processamento.":"Fila interrompida: "+stopped+" Vídeos restantes não foram enviados.";
        }
        catch(OperationCanceledException)
        {
            if(current!=null&&current.VideoId==null&&current.State==UploadState.Sending)current.SetState(UploadState.Cancelled,"Envio cancelado; confirme no canal antes de repetir.");
            Status.Text="Operação cancelada. Confira os envios não confirmados no YouTube.";
        }
        catch(Exception ex)
        {
            if(current?.State==UploadState.Sending)current.SetState(UploadState.Unconfirmed,Describe(ex));
            Status.Text="Fila interrompida: "+Describe(ex);
        }
        finally{operation.Dispose();operation=null;Busy(false);RefreshCounters();}
    }
    internal void VerifyUploadUi()
    {
        var sample = new UploadRow(1,"Teste sintético","Módulo","");
        Add(sample);
        try
        {
            Busy(true);
            Queue.UpdateLayout();
            if (!Queue.IsEnabled || !Queue.IsReadOnly) throw new InvalidOperationException("Upload grid must remain enabled and read-only during transfer.");
            sample.SetState(UploadState.Sending);
            sample.SetProgress(50,100,2);
            if (sample.Percent != 50 || OverallProgress.Value != 50 || !Counters.Text.Contains("Enviando: 1"))
                throw new InvalidOperationException("Upload progress regression.");
            sample.VideoId="synthetic";sample.SetState(UploadState.Received);
            if (!Counters.Text.Contains("Recebidos (total): 1") || !Counters.Text.Contains("Processando: 1") || sample.Percent != 100)
                throw new InvalidOperationException("Upload receipt regression.");
            sample.SetState(UploadState.Rejected,UploadOutcome.Explain("length"));
            if (!Counters.Text.Contains("Falhas/rejeições: 1") || !Counters.Text.Contains("Processados: 0"))
                throw new InvalidOperationException("Remote rejection counter regression.");
        }
        finally { rows.Remove(sample); Busy(false); RefreshCounters(); }
    }
    private void CancelClick(object sender,RoutedEventArgs e)=>operation?.Cancel();
}