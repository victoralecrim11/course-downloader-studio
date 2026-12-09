using System.Text.RegularExpressions;

namespace CourseDownloader.Core;

public sealed record LocalVideo(Lesson Lesson, string Path);

public static class LocalLibrary
{
    private static readonly Regex Numbered = new(@"^(\d+)\s*[-_.]\s*(.+)$", RegexOptions.Compiled);
    public static List<LocalVideo> Read(string folder, bool includeModules)
    {
        if (!Directory.Exists(folder)) return [];
        var directories = new List<string> { folder };
        if (includeModules)
            directories.AddRange(Directory.EnumerateDirectories(folder).Where(p =>
                !Path.GetFileName(p).StartsWith('.') && (File.GetAttributes(p) & (FileAttributes.ReparsePoint | FileAttributes.Hidden)) == 0));
        var items = directories.SelectMany(dir => Directory.EnumerateFiles(dir, "*.mp4", SearchOption.TopDirectoryOnly)
            .Where(p => ExistingVideos.IsUsable(p) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0)
            .Select(p =>
            {
                var stem = Path.GetFileNameWithoutExtension(p);
                var m = Numbered.Match(stem);
                int n = m.Success && int.TryParse(m.Groups[1].Value, out var parsed) && parsed > 0 ? parsed : 0;
                return (Path: p, Number: n, Title: n > 0 ? m.Groups[2].Value.Trim() : stem,
                    Module: dir == folder ? null : Path.GetFileName(dir));
            })).OrderBy(x => x.Number == 0 ? int.MaxValue : x.Number)
            .ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList();
        bool preserve = items.All(x => x.Number > 0) && items.Select(x => x.Number).Distinct().Count() == items.Count;
        return items.Select((x, i) => new LocalVideo(new Lesson(preserve ? x.Number : i + 1, x.Title, "", Modulo: x.Module), x.Path)).ToList();
    }

    public static bool IsInside(string root, string path)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }
}
