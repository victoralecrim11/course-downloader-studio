using System.Text.RegularExpressions;
using System.Globalization;

namespace CourseDownloader.Core;

public sealed record OrderedPlaylistItem(string Id,string VideoId,string Title,int Position);
public sealed record PlaylistMove(string Id,int Position);
public static class PlaylistOrdering
{
    public static int? Number(string title)
    {
        var m=Regex.Match(title.Trim(),@"^(\d{1,9})\s*[-–—.)]\s*");
        return m.Success&&int.TryParse(m.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out var n)?n:null;
    }
    public static IReadOnlyList<PlaylistMove> Plan(IEnumerable<OrderedPlaylistItem> source,Func<OrderedPlaylistItem,int?> rank)
    {
        var items=source.OrderBy(x=>x.Position).ToList();
        if(items.Select(x=>x.Id).Distinct().Count()!=items.Count||items.Where((x,i)=>x.Position!=i).Any())
            throw new InvalidOperationException("Posições da playlist inconsistentes; atualize e tente novamente.");
        var eligible=items.Select(x=>(Item:x,Rank:rank(x))).Where(x=>x.Rank.HasValue).ToList();
        var selected=eligible.Select(x=>x.Item.Id).ToHashSet();
        var sorted=new Queue<OrderedPlaylistItem>(eligible.OrderBy(x=>x.Rank).Select(x=>x.Item));
        var desired=items.Select(x=>selected.Contains(x.Id)?sorted.Dequeue():x).Select(x=>x.Id).ToList();
        var current=items.Select(x=>x.Id).ToList();
        if(current.SequenceEqual(desired))return [];
        var moves=new List<PlaylistMove>();
        // Move only eligible entries, anchoring each to its successor from right to left.
        for(int i=desired.Count-1;i>=0;i--)
        {
            var id=desired[i];if(!selected.Contains(id))continue;
            int from=current.IndexOf(id);
            current.RemoveAt(from);
            int to=i==desired.Count-1?current.Count:current.IndexOf(desired[i+1]);
            if(to<0)throw new InvalidOperationException("Ordem inconsistente.");
            current.Insert(to,id);
            if(from!=to)moves.Add(new(id,to));
        }
        if(!current.SequenceEqual(desired))throw new InvalidOperationException("Não foi possível planejar a ordem com segurança.");
        return moves;
    }
}
