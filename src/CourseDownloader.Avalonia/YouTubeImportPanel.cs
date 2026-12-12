using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CourseDownloader.Core;

namespace CourseDownloader.AvaloniaDesktop;

// Read-only metadata search. Downloads use the existing library queue and permission checkbox.
internal sealed class YouTubeImportPanel : Grid
{
    private readonly TextBox url=new(){Watermark="https://www.youtube.com/watch?v=... ou playlist?list=..."};
    private readonly ComboBox mode=new(){ItemsSource=new[]{"Vídeo único","Playlist"},SelectedIndex=0};
    private readonly ListBox results=new(){SelectionMode=SelectionMode.Multiple};
    private readonly TextBlock status=new(){Text="Informe uma URL pública. Selecione os vídeos que tem autorização para baixar.",TextWrapping=TextWrapping.Wrap};
    private readonly Button query=new(){Content="Consultar",MinHeight=36};
    private readonly Button cancel=new(){Content="Cancelar consulta",MinHeight=36,IsEnabled=false};
    private readonly Button add=new(){Content="Adicionar selecionados à biblioteca",MinHeight=36,IsEnabled=false};
    private readonly Button all=new(){Content="Selecionar todos",MinHeight=36,IsEnabled=false};
    private CourseManifest? manifest;
    private CancellationTokenSource? operation;
    public YouTubeImportPanel(Window owner,Func<CourseManifest,Task<bool>> import)
    {
        Margin=new Thickness(14);RowDefinitions=new("Auto,Auto,*,Auto");
        var top=new StackPanel{Spacing=8,Children={new TextBlock{Text="Downloads do YouTube",FontSize=20,FontWeight=FontWeight.SemiBold},
            new TextBlock{Text="Consulte uma playlist pública ou vídeo único. Selecione apenas os vídeos que deseja baixar; eles serão enviados à fila da biblioteca, sem alterar seus arquivos existentes.",TextWrapping=TextWrapping.Wrap},
            url,new WrapPanel{Children={mode,query,cancel}}}};
        foreach(var c in new Control[]{mode,query,cancel,all,add})c.Margin=new Thickness(0,0,10,8);
        Children.Add(top);
        var actions=new WrapPanel{Margin=new Thickness(0,8),Children={all,add}};SetRow(actions,1);Children.Add(actions);
        results.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,Avalonia.Controls.Primitives.ScrollBarVisibility.Visible);
        SetRow(results,2);Children.Add(results);SetRow(status,3);status.Margin=new Thickness(0,8);Children.Add(status);
        results.SelectionChanged+=(_,_)=>add.IsEnabled=operation==null&&results.SelectedItems?.Count>0;
        all.Click+=(_,_)=>{if(manifest!=null)foreach(var lesson in results.Items)if(!results.SelectedItems!.Contains(lesson))results.SelectedItems.Add(lesson);};
        cancel.Click+=(_,_)=>operation?.Cancel();
        owner.Closing+=(_,_)=>operation?.Cancel();
        query.Click+=async(_,_)=>{
            if(operation!=null)return;
            manifest=null;results.ItemsSource=null;all.IsEnabled=add.IsEnabled=false;
            operation=new CancellationTokenSource(TimeSpan.FromMinutes(2));query.IsEnabled=url.IsEnabled=mode.IsEnabled=false;cancel.IsEnabled=true;
            status.Text="Consultando metadados públicos...";
            try{
                manifest=await MediaSources.InspectYouTubeAsync(ToolPaths.Resolve(null,"yt-dlp"),url.Text?.Trim()??"",mode.SelectedIndex==1,operation.Token);
                results.ItemsSource=manifest.Aulas.Select(l=>new Choice(l)).ToArray();
                all.IsEnabled=true;status.Text=$"{manifest.Aulas.Count} vídeo(s) encontrado(s). Selecione os desejados.";
                if(manifest.Aulas.Count==1)results.SelectedIndex=0;
            }catch(OperationCanceledException){status.Text="Consulta cancelada ou tempo excedido.";}
            catch(FormatException ex){status.Text=ex.Message;}
            catch(IOException ex){status.Text=ex.Message;}
            catch(Exception){status.Text="Falha ao consultar. Confira a URL e o motor yt-dlp.";}
            finally{operation.Dispose();operation=null;query.IsEnabled=url.IsEnabled=mode.IsEnabled=true;cancel.IsEnabled=false;add.IsEnabled=results.SelectedItems?.Count>0;}
        };
        add.Click+=async(_,_)=>{
            if(operation!=null||manifest==null)return;
            var selected=results.SelectedItems!.OfType<Choice>().Select(x=>x.Lesson).OrderBy(x=>x.Ordem).ToList();
            if(selected.Count==0)return;
            add.IsEnabled=false;
            try{if(await import(manifest with{Aulas=selected}))status.Text="Seleção enviada. Confira o destino e confirme a autorização na biblioteca antes de baixar.";}
            finally{add.IsEnabled=results.SelectedItems?.Count>0;}
        };
    }
    private sealed record Choice(Lesson Lesson)
    { public override string ToString()=>$"{Lesson.Ordem:D3} · {Lesson.Titulo}"; }
}
