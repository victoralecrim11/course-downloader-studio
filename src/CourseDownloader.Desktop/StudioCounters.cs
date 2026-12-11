using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CourseDownloader.Desktop;

internal static class StudioCounters
{
    internal static void Render(WrapPanel panel,string text)
    {
        panel.Children.Clear();
        foreach(var part in text.Split(" | ",StringSplitOptions.TrimEntries))
        {
            var tone=Tone(part);
            panel.Children.Add(new Border
            {
                Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(tone)),
                CornerRadius=new CornerRadius(6),Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,6,5),
                Child=new TextBlock{Text=part,Foreground=Brushes.White,FontWeight=FontWeights.SemiBold}
            });
        }
    }
    private static string Tone(string part)
    {
        if(part.StartsWith("Falhas")||part.StartsWith("Canceladas")||part.StartsWith("Não confirmados"))return "#B91C1C";
        if(part.StartsWith("Processados")||part.StartsWith("Concluídas")||part.StartsWith("Existentes"))return "#047857";
        if(part.StartsWith("Aguardando")||part.StartsWith("Pausadas")||part.StartsWith("Playlists pendentes"))return "#92400E";
        if(part.StartsWith("Selecionad")||part.StartsWith("Recebidos"))return "#6D28D9";
        return "#1D4ED8";
    }
}
