using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using CourseDownloader.Core;

namespace CourseDownloader.AvaloniaDesktop;
internal sealed class LessonRow(Lesson lesson, string? path = null) : INotifyPropertyChanged
{
    public Lesson Lesson { get; private set; } = lesson;
    public string? LocalPath { get; set; } = path;
    public string State { get; private set; } = path == null ? "Aguardando" : "Local";
    public double Percent { get; private set; } = path == null ? 0 : 100;
    public string Display => $"{Lesson.Ordem:D3}  ·  {Lesson.Titulo}" +
        (string.IsNullOrWhiteSpace(Lesson.Modulo) ? "" : $"  |  {Lesson.Modulo}") + $"  —  {State}";
    public void Edit(Lesson value) { Lesson = value; Notify(); }
    public void Update(string state, double? percent = null)
    {
        State = state; if (percent.HasValue) Percent = Math.Clamp(percent.Value, 0, 100); Notify();
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

public sealed class StudioWindow : Window
{
    private readonly ObservableCollection<LessonRow> rows = [];
    private readonly TextBox course = new() { Watermark = "Nome do curso" };
    private readonly TextBox module = new() { Watermark = "Módulo padrão (opcional)" };
    private readonly TextBox root = new() { Watermark = "Pasta de destino (absoluta)" };
    private readonly TextBox downloader = new() { Watermark = "Caminho absoluto de N_m3u8DL-RE (ou PATH)" };
    private readonly TextBox ffmpeg = new() { Watermark = "Caminho absoluto de ffmpeg (ou PATH)" };
    private readonly TextBlock motorStatus = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBox paste = new() { AcceptsReturn = true, Height = 85, Watermark = "Título | URL .m3u8, uma aula por linha" };
    private readonly TextBox editTitle = new() { Watermark = "Novo título da aula selecionada" };
    private readonly TextBox editModule = new() { Watermark = "Módulo da aula selecionada" };
    private readonly CheckBox direct = new() { Content = "Pasta escolhida já é a pasta do curso" };
    private readonly CheckBox authorized = new() { Content = "Tenho autorização para baixar este conteúdo, sem contornar proteção." };
    private readonly ComboBox concurrency = new() { ItemsSource = new[] { "1", "2", "4", "8" }, SelectedIndex = 1 };
    private readonly ComboBox compilation = new() { ItemsSource = new[] { "Aulas separadas", "Por módulo", "Curso completo" }, SelectedIndex = 0 };
    private readonly TextBlock status = new() { Text = "Importe uma lista autorizada ou carregue seus MP4 locais.", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock counters = new();
    private readonly ProgressBar totalProgress = new() { Minimum = 0, Maximum = 100, Height = 8 };
    private readonly ListBox list = new();
    private readonly DownloadHistory history=new();
    private readonly Dictionary<LessonRow,DownloadJobGate> gates=new();
    private readonly Button pause=new(){Content="Pausar aula",IsEnabled=false};
    private readonly Button resume=new(){Content="Retomar aula",IsEnabled=false};
    private readonly List<Control> locked = [];
    private readonly Button cancel = new() { Content = "Cancelar operação", IsEnabled = false };
    private CancellationTokenSource? operation;
    private readonly YouTubePanel youtube = new();
    private TabControl? mainTabs;
    private readonly ComboBox inbox = new(){MinWidth=300};
    private readonly TextBlock inboxStatus = new(){TextWrapping=Avalonia.Media.TextWrapping.Wrap};
    private readonly TextBox batchTitles = new(){AcceptsReturn=true,Height=95,Watermark="Um título por linha"};
    private readonly TextBox groupPrefix = new(){Text="Módulo"};
    private readonly NumericUpDown groupStart = new(){Minimum=1,Maximum=9999,Value=1};
    private readonly NumericUpDown groupSize = new(){Minimum=1,Maximum=9999,Value=7};
    private readonly CheckBox selectedOnly=new(){Content="Aplicar apenas às aulas selecionadas"};
    private readonly CheckBox renameLocal = new(){Content="Renomear/mover MP4 locais (sem sobrescrever)"};

    public StudioWindow()
    {
        Title = "Course Downloader Studio — Avalonia (prévia)";
        Width = 1280; Height = 850; MinWidth = 760; MinHeight = 560;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        root.Text = Path.Combine(home, "Videos");
        list.ItemsSource = rows;list.SelectionMode=SelectionMode.Multiple;
        list.ItemTemplate = new FuncDataTemplate<LessonRow>((_, _) =>
        {
            var text = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            text.Bind(TextBlock.TextProperty, new Binding(nameof(LessonRow.Display)));
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 6 };
            bar.Bind(ProgressBar.ValueProperty, new Binding(nameof(LessonRow.Percent)));
            return new StackPanel { Spacing = 4, Children = { text, bar } };
        });
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is LessonRow row) { editTitle.Text = row.Lesson.Titulo; editModule.Text = row.Lesson.Modulo; }
        };
        cancel.Click += (_, _) => operation?.Cancel();
        pause.Click+=(_,_)=>{if(list.SelectedItem is LessonRow row&&gates.TryGetValue(row,out var gate)){gate.Pause();row.Update("Pausado");Refresh();}};
        resume.Click+=(_,_)=>{if(list.SelectedItem is LessonRow row&&gates.TryGetValue(row,out var gate)){gate.Resume();row.Update("Aguardando",0);Refresh();}};
        Closing += (_, e) => { if (operation != null) { e.Cancel = true; operation.Cancel(); status.Text = "Cancelando. Feche após a conclusão."; } else if(!Program.VerifyUi&&!youtube.SaveForClose())e.Cancel=true; };
        youtube.Library=()=>rows.Where(r=>r.LocalPath!=null&&ExistingVideos.IsUsable(r.LocalPath)).Select(r=>new UploadRow(r.Lesson.Ordem,r.Lesson.Titulo,r.Lesson.Modulo??"",r.LocalPath!));
        youtube.Course=CourseName;youtube.Ffmpeg=()=>ffmpeg.Text;
        if(!Program.VerifyUi)Opened+=(_,_)=>youtube.InitializePersistence();
        var config = new StackPanel { Spacing = 6, Children = {
            Pair(course,module), Pair(root, ActionButton("Procurar pasta", PickFolder)),
            direct, Pair(Labeled("Motor N_m3u8DL-RE",downloader),Labeled("FFmpeg",ffmpeg)),
            ActionButton("Verificar motores",()=>RunSync(CheckMotors)),motorStatus,
            Pair(Labeled("Downloads simultâneos",concurrency),Labeled("Saída",compilation))
        }};
        var tools = new WrapPanel { Children = {
            ActionButton("Importar TXT / CSV / JSON", ImportFile), ActionButton("Carregar MP4 da pasta", () => RunSync(LoadLocal)),
            ActionButton("Importar texto", () => RunSync(ImportPaste)), ActionButton("Editar aula selecionada", () => RunSync(EditLesson)),
            ActionButton("Exportar JSON", ExportFile)
        }};
        var top = new StackPanel { Spacing = 6, Children = {
            new Expander { Header = "Configurações do curso e motores", IsExpanded = true, Content = config },
            tools, new Expander { Header = "Colar links e títulos", Content = paste },
            Pair(editTitle,editModule), new Expander{Header="Edição em lote",Content=new StackPanel{Spacing=5,Children={batchTitles,selectedOnly,renameLocal,ActionButton("Aplicar títulos",()=>RunSync(BatchTitles)),Pair(groupPrefix,Labeled("Número inicial",groupStart)),Pair(Labeled("Aulas por módulo",groupSize),ActionButton("Distribuir módulos",()=>RunSync(BatchModules)))}}}
        }};
        var bottom = new StackPanel { Spacing = 5, Children = {
            authorized,totalProgress,counters,status,
            new WrapPanel { Children = { ActionButton("Baixar", StartDownloads), ActionButton("Unir vídeos existentes", CompileLocal),pause,resume,cancel } }
        }};
        locked.AddRange([course,module,root,downloader,ffmpeg,direct,paste,editTitle,editModule,authorized,concurrency,compilation,batchTitles,groupPrefix,groupStart,groupSize,renameLocal,selectedOnly]);
        var library = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(14) };
        library.Children.Add(top); Grid.SetRow(list,1); library.Children.Add(list);
        Grid.SetRow(bottom,2); library.Children.Add(bottom);
        var tabs = new TabControl { ItemsSource = new[] {
            new TabItem { Header = "Biblioteca e Downloads", Content = library },
            new TabItem { Header = "Extensão", Content = new StackPanel { Margin = new Thickness(18), Spacing = 12, Children = {
                new TextBlock { Text = "Caixa de entrada protegida da extensão. Registre o host para seu navegador e desbloqueie o Secret Service.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                ActionButton("Atualizar caixa de entrada",()=>RunSync(RefreshInbox)),inbox,inboxStatus,
                ActionButton("Importar mensagem selecionada",()=>RunSync(ImportInbox)),ActionButton("Importar TXT/JSON manualmente", ImportFile)
            }}},
            new TabItem { Header = "YouTube Studio", Content = youtube }
        }};
        mainTabs=tabs;
        var header = new DockPanel { Margin = new Thickness(14), LastChildFill = true };
        var theme = new Button { Content = "Alternar tema" };
        theme.Click += (_, _) => { if (Application.Current is { } app) {app.RequestedThemeVariant = app.RequestedThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark; if(!Program.VerifyUi)SaveTheme(app.RequestedThemeVariant);} };
        DockPanel.SetDock(theme,Dock.Right); header.Children.Add(theme);
        header.Children.Add(new TextBlock { Text = "COURSE DOWNLOADER STUDIO  ·  Prévia multiplataforma", FontSize = 19, FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center });
        var layout = new DockPanel(); DockPanel.SetDock(header,Dock.Top); layout.Children.Add(header); layout.Children.Add(tabs);
        Content = layout; Refresh();
        if(!Program.VerifyUi)CheckMotors();
        if(!Program.VerifyUi&&OperatingSystem.IsLinux())try{var f=Path.Combine(LinuxSecrets.StateDirectory,"theme.txt");if(File.Exists(f)&&Application.Current is { } app)app.RequestedThemeVariant=File.ReadAllText(f)=="light"?ThemeVariant.Light:ThemeVariant.Dark;}catch{}
    }
    private void CheckMotors()
    {
        string Describe(TextBox field,string name)
        {
            try{return name+": "+ToolPaths.Resolve(field.Text,name);}
            catch(IOException ex){return ex.Message;}
        }
        motorStatus.Text=Describe(downloader,"N_m3u8DL-RE")+"\n"+Describe(ffmpeg,"ffmpeg");
    }
    private void SaveTheme(ThemeVariant variant)
    {
        if(!OperatingSystem.IsLinux())return;
        try{LinuxSecrets.PrivateDirectory(LinuxSecrets.StateDirectory);File.WriteAllText(Path.Combine(LinuxSecrets.StateDirectory,"theme.txt"),variant==ThemeVariant.Light?"light":"dark");}catch{status.Text="Não foi possível salvar a preferência de tema." ;}
    }
    private static Grid Pair(Control a, Control b)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        a.Margin = new Thickness(0,0,6,0); Grid.SetColumn(b,1); g.Children.Add(a); g.Children.Add(b); return g;
    }
    private static StackPanel Labeled(string label, Control c) => new() { Children = { new TextBlock { Text = label }, c } };
    private Button ActionButton(string label, Func<Task> action)
    {
        var b = new Button { Content = label, Margin = new Thickness(0,0,6,4) };
        b.Click += async (_, _) =>
        {
            if (operation != null) return;
            try { await action(); }
            catch (OperationCanceledException) { status.Text = "Operação cancelada."; }
            catch (Exception ex) { status.Text = "Não foi possível concluir: " + (ex is FormatException || ex is IOException && ex.Message.StartsWith("Motor não encontrado",StringComparison.Ordinal) ? ex.Message : "confira arquivos, caminhos e permissões."); }
        };
        locked.Add(b); return b;
    }
    private static Task RunSync(Action action) { action(); return Task.CompletedTask; }
    private void Refresh()
    {
        counters.Text = $"Aulas: {rows.Count} | Concluídas/locais: {rows.Count(r => r.Percent == 100)} | Falhas: {rows.Count(r => r.State == "Falhou")}";
        totalProgress.Value = rows.Count == 0 ? 0 : rows.Average(r => r.Percent);
    }
    private string Root() => ExistingVideos.NormalizeRoot(root.Text ?? "");
    private string CourseName() => string.IsNullOrWhiteSpace(course.Text) ? "Curso" : course.Text.Trim();
    private CourseManifest Snapshot(bool organize = false) => CourseManifest.Validate(new(CourseName(),module.Text,rows.Select(r=>r.Lesson).ToList()),organizeOnly:organize);
    private void SetManifest(CourseManifest manifest)
    {
        course.Text=manifest.Curso;module.Text=manifest.Modulo;rows.Clear();
        foreach(var lesson in manifest.Aulas)rows.Add(new(lesson));
        Refresh();status.Text=$"{rows.Count} aulas importadas.";
    }
    private async Task PickFolder()
    {
        var selected=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title="Escolher destino", AllowMultiple=false });
        if(selected.FirstOrDefault()?.TryGetLocalPath() is string path)root.Text=path;
    }
    private async Task ImportFile()
    {
        var selected=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
            Title="Importar lista de aulas", AllowMultiple=false,
            FileTypeFilter=[new FilePickerFileType("Listas"){Patterns=["*.txt","*.csv","*.json"]}]
        });
        if(selected.FirstOrDefault()?.TryGetLocalPath() is string path)
            SetManifest(CourseManifest.Import(path,course.Text,module.Text));
    }
    private void ImportPaste() => SetManifest(CourseManifest.FromText(paste.Text??"",CourseName()) with {Modulo=module.Text});
    private async Task ExportFile()
    {
        var manifest=Snapshot();
        var file=await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title="Exportar manifesto", SuggestedFileName="curso.json", DefaultExtension="json", FileTypeChoices=[new FilePickerFileType("JSON"){Patterns=["*.json"]}] });
        if(file==null)return;
        await using var stream=await file.OpenWriteAsync();stream.SetLength(0);
        await JsonSerializer.SerializeAsync(stream,manifest,new JsonSerializerOptions{WriteIndented=true});
        status.Text="JSON exportado. Pode conter URLs privadas; guarde com cuidado.";
    }
    private void LoadLocal()
    {
        var folder=direct.IsChecked==true?Root():Path.Combine(Root(),CourseManifest.SafeName(CourseName()));
        var found=LocalLibrary.Read(folder,true);
        if(found.Count==0){status.Text="Nenhum MP4 encontrado na pasta do curso.";return;}
        rows.Clear();foreach(var item in found)rows.Add(new(item.Lesson with {Url=history.Read(item.Path)??""},item.Path));Refresh();
        status.Text="Biblioteca local carregada. Links anteriores só são recuperados quando constam no histórico protegido.";
    }
    private void RefreshInbox()
    {
        if(!OperatingSystem.IsLinux()){inboxStatus.Text="Disponível no Linux.";return;}
        try{LinuxSecrets.Protect([]);inbox.ItemsSource=NativeInbox.Read();inboxStatus.Text="Selecione uma mensagem. O original ficará na caixa até ser removido manualmente.";}
        catch{inboxStatus.Text="Cofre indisponível. Desbloqueie KWallet/Secret Service e tente novamente.";}
    }
    private void ImportInbox()
    {
        if(inbox.SelectedItem is not InboxItem item){inboxStatus.Text="Selecione uma mensagem.";return;}
        SetManifest(item.Manifest);inboxStatus.Text="Mensagem importada na biblioteca.";
    }
    private void BatchTitles()
    {
        var manifest=BatchSnapshot();
        ApplyBatch(manifest,CourseManifest.ApplyTitles(manifest.Aulas,batchTitles.Text??""),true);
    }
    private void BatchModules()
    {
        var manifest=BatchSnapshot();
        ApplyBatch(manifest,CourseManifest.ApplyModules(manifest.Aulas,groupPrefix.Text??"",decimal.ToInt32(groupStart.Value??1),decimal.ToInt32(groupSize.Value??1)),false);
    }
    private CourseManifest BatchSnapshot()
    {
        var manifest=Snapshot(true);
        if(selectedOnly.IsChecked!=true)return manifest;
        var orders=list.SelectedItems!.OfType<LessonRow>().Select(r=>r.Lesson.Ordem).ToHashSet();
        if(orders.Count==0)throw new FormatException("Selecione as aulas antes de aplicar.");
        return manifest with {Aulas=manifest.Aulas.Where(a=>orders.Contains(a.Ordem)).ToList()};
    }
    private void ApplyBatch(CourseManifest manifest,List<Lesson> edited,bool keepFolder)
    {
        var affected=rows.Where(r=>edited.Any(a=>a.Ordem==r.Lesson.Ordem)).ToList();
        var sources=affected.Where(r=>r.LocalPath!=null).ToDictionary(r=>r.Lesson.Ordem,r=>r.LocalPath!);
        if(renameLocal.IsChecked==true&&sources.Count>0)
        {
            if(sources.Count!=affected.Count)throw new FormatException("Selecione somente vídeos locais para renomear/mover.");
            LessonFileRenamer.Organize(Root(),manifest,edited,sources,direct.IsChecked==true,keepFolder);
        }
        foreach(var row in affected)
        {
            var next=edited.Single(a=>a.Ordem==row.Lesson.Ordem);
            if(renameLocal.IsChecked==true&&row.LocalPath!=null)
            {
                var target=Path.Combine(keepFolder?Path.GetDirectoryName(row.LocalPath)!:manifest.Destination(Root(),next,direct.IsChecked==true),CourseManifest.FileStem(next)+".mp4");
                if(File.Exists(target)){var old=row.LocalPath;row.LocalPath=target;if(!File.Exists(old)&&!string.IsNullOrWhiteSpace(row.Lesson.Url)&&history.Save(target,row.Lesson.Url))history.Forget(old);}
            }
            row.Edit(next);
        }
        status.Text="Edição em lote concluída.";
    }
    private void EditLesson()
    {
        if(list.SelectedItem is not LessonRow row||string.IsNullOrWhiteSpace(editTitle.Text))return;
        row.Edit(row.Lesson with {Titulo=editTitle.Text.Trim(),Modulo=editModule.Text});status.Text="Metadados alterados na lista; arquivo local preservado.";
    }
    private void Busy(bool value)
    {
        foreach(var control in locked)control.IsEnabled=!value;
        cancel.IsEnabled=value;pause.IsEnabled=value&&gates.Count>0;resume.IsEnabled=value&&gates.Count>0;
    }
    private async Task StartDownloads()
    {
        if(authorized.IsChecked!=true){status.Text="Confirme a autorização antes de baixar.";return;}
        if(rows.Any(r=>string.IsNullOrWhiteSpace(r.Lesson.Url))){status.Text="Use uma lista de links para baixar; MP4 locais podem ser compilados separadamente.";return;}
        var manifest=Snapshot();var destination=Root();var isDirect=direct.IsChecked==true;
        var engine=new DownloadEngine(ToolPaths.Resolve(downloader.Text,"N_m3u8DL-RE"),ToolPaths.Resolve(ffmpeg.Text,"ffmpeg"));
        var mode=(CompilationMode)compilation.SelectedIndex;
        using var slots=new SemaphoreSlim(int.Parse((string)concurrency.SelectedItem!));
        foreach(var row in rows)gates[row]=new DownloadJobGate();
        int historyFailures=0;
        operation=new();Busy(true);var token=operation.Token;
        try
        {
            async Task Work(LessonRow row)
            {
                var gate=gates[row];
                try
                {
                    while(true)
                    {
                        await gate.WaitAsync(token);
                        await slots.WaitAsync(token);
                        try
                        {
                            if(gate.IsPaused)continue;
                            var attempt=gate.Begin(token);
                            row.LocalPath=null;row.Update("Baixando",0);Refresh();
                            var progress=new Progress<DownloadTelemetry>(p=>{
                                if(!row.State.StartsWith("Baixando",StringComparison.Ordinal))return;
                                var speed=p.BytesPerSecond is double b?$" · {b/1048576:0.00} MiB/s":"";
                                var eta=p.Eta is TimeSpan t?" · restante "+t.ToString(@"hh\:mm\:ss"):"";
                                row.Update("Baixando"+speed+eta,p.Percent);Refresh();
                            });
                            var folder=manifest.Destination(destination,row.Lesson,isDirect);
                            var result=await engine.DownloadAsync(row.Lesson,folder,attempt,progress);
                            row.LocalPath=Path.Combine(folder,CourseManifest.FileStem(row.Lesson)+".mp4");row.Update(result,100);
                            if(result=="Concluído"&&!history.Save(row.LocalPath,row.Lesson.Url))historyFailures++;
                            break;
                        }
                        catch(OperationCanceledException) when(!token.IsCancellationRequested){row.Update(gate.IsPaused?"Pausado":"Aguardando");}
                        finally{gate.End();slots.Release();Refresh();}
                    }
                }
                catch(OperationCanceledException){row.Update("Cancelado");}
                catch(Exception){row.Update("Falhou");}
                finally{gates.Remove(row);gate.Dispose();Refresh();}
            }
            await Task.WhenAll(rows.Select(Work));
            if(!token.IsCancellationRequested&&mode!=CompilationMode.Separate&&rows.All(r=>r.LocalPath!=null))
                await Compile(manifest,destination,isDirect,mode,token);
            status.Text=token.IsCancellationRequested?"Operação cancelada.":"Fila concluída; confira os estados individuais.";
            if(historyFailures>0)status.Text+=$" Histórico protegido indisponível para {historyFailures} aula(s).";
        }
        finally{foreach(var gate in gates.Values)gate.Dispose();gates.Clear();operation.Dispose();operation=null;Busy(false);Refresh();}
    }
    private async Task CompileLocal()
    {
        if(rows.Count==0||rows.Any(r=>r.LocalPath==null)){status.Text="Carregue os MP4 locais antes de unir.";return;}
        var mode=(CompilationMode)compilation.SelectedIndex;
        if(mode==CompilationMode.Separate){status.Text="Selecione Por módulo ou Curso completo.";return;}
        var manifest=Snapshot(true);var destination=Root();
        operation=new();Busy(true);
        try{await Compile(manifest,destination,direct.IsChecked==true,mode,operation.Token);status.Text="Compilação concluída em .compilados.";}
        finally{operation.Dispose();operation=null;Busy(false);}
    }
    private async Task Compile(CourseManifest manifest,string destination,bool isDirect,CompilationMode mode,CancellationToken token)
    {
        var executable=ToolPaths.Resolve(ffmpeg.Text,"ffmpeg");
        var jobs=VideoCompiler.Plan(manifest,destination,isDirect,mode,rows.Select(r=>new CompilationInput(r.Lesson,r.LocalPath!)).ToList());
        foreach(var job in jobs)await VideoCompiler.CompileAsync(executable,job,720,token,new Progress<string>(s=>status.Text=s));
    }
    internal void VerifyUi()
    {
        ToolPaths.Verify();
        SetManifest(CourseManifest.FromText("Aula A | https://example.com/a.m3u8\nAula B | https://example.com/b.m3u8","Synthetic"));
        if(rows.Count!=2||Snapshot().Aulas[1].Ordem!=2)throw new InvalidOperationException("Importação da interface falhou.");
        rows[0].Update("Concluído",100);Refresh();
        if(totalProgress.Value!=50)throw new InvalidOperationException("Progresso geral incorreto.");
        if(Application.Current is { } app)app.RequestedThemeVariant=ThemeVariant.Light;
        var folder=Path.Combine(Path.GetTempPath(),"studio-native-"+Guid.NewGuid());
        try{using var input=new MemoryStream();using var output=new MemoryStream();var bytes=JsonSerializer.SerializeToUtf8Bytes(new{type="import",manifest=Snapshot()});input.Write(BitConverter.GetBytes(bytes.Length));input.Write(bytes);input.Position=0;NativeInbox.Run(input,output,folder);if(NativeInbox.Read(folder).Count!=1)throw new InvalidOperationException("Native inbox failed.");}finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
        var histDir=Path.Combine(Path.GetTempPath(),"studio-history-"+Guid.NewGuid());
        try{Directory.CreateDirectory(histDir);var file=Path.Combine(histDir,"test.mp4");File.WriteAllText(file,"synthetic");var h=new DownloadHistory(histDir);if(!h.Save(file,"https://example.com/test.m3u8")||h.Read(file)!="https://example.com/test.m3u8")throw new InvalidOperationException("History failed.");File.AppendAllText(file,"changed");if(h.Read(file)!=null)throw new InvalidOperationException("Stale history.");}finally{if(Directory.Exists(histDir))Directory.Delete(histDir,true);}
        if(mainTabs!=null){mainTabs.SelectedIndex=2;UpdateLayout();}
        youtube.VerifyPersistence();youtube.VerifyPlaylistUi();youtube.VerifyUploadUi();
        Console.WriteLine("PASS: Avalonia UI import, progress, theme, encrypted persistence and upload states");
    }
}
