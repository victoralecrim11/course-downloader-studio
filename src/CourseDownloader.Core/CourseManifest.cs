using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;
using N_m3u8DL_RE_GUI.Core;

namespace CourseDownloader.Core;

public sealed record Lesson(int Ordem, string Titulo, string Url, string? Duracao = null);
public sealed record CourseManifest(string Curso, string? Modulo, List<Lesson> Aulas)
{
    public static CourseManifest Import(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".json" => Validate(JsonSerializer.Deserialize<CourseManifest>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new FormatException("JSON vazio.")),
            ".csv" => FromCsv(path, name),
            ".txt" => FromText(File.ReadAllText(path), name),
            _ => throw new FormatException("Selecione TXT, CSV ou JSON.")
        };
    }

    public static CourseManifest FromText(string text, string course)
    {
        var lessons = new List<Lesson>();
        int lineNumber = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var pair = line.Split('|', 2);
            if (pair.Length == 2)
                lessons.Add(new(lessons.Count + 1, pair[0].Trim(), pair[1].Trim()));
            else if (BatchInputParser.TryParse(line, out var entry) && entry != null)
                lessons.Add(new(lessons.Count + 1, entry.HasCustomTitle ? entry.Title.Trim() : $"Aula {lessons.Count + 1:D3}", entry.Url));
            else throw new FormatException($"Linha {lineNumber} inválida.");
        }
        return Validate(new(course, null, lessons));
    }

    private static CourseManifest FromCsv(string path, string course)
    {
        using var parser = new TextFieldParser(path);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        var header = parser.ReadFields() ?? throw new FormatException("CSV vazio.");
        if (header.Length != 3 || !header.Select(s => s.Trim().ToLowerInvariant()).SequenceEqual(new[] { "ordem", "titulo", "url" }))
            throw new FormatException("Cabeçalho esperado: ordem,titulo,url");
        var lessons = new List<Lesson>();
        while (!parser.EndOfData)
        {
            var f = parser.ReadFields() ?? [];
            if (f.Length != 3 || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out int order))
                throw new FormatException("Linha CSV inválida.");
            lessons.Add(new(order, f[1], f[2]));
        }
        return Validate(new(course, null, lessons));
    }

    public static CourseManifest Validate(CourseManifest manifest)
    {
        if (string.IsNullOrWhiteSpace(manifest.Curso) || manifest.Aulas is not { Count: > 0 })
            throw new FormatException("Informe o curso e pelo menos uma aula.");
        var orders = new HashSet<int>();
        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lesson in manifest.Aulas)
        {
            if (lesson is null || lesson.Ordem < 1 || !orders.Add(lesson.Ordem) || string.IsNullOrWhiteSpace(lesson.Titulo))
                throw new FormatException("Ordem inválida/repetida ou título vazio.");
            if (!Uri.TryCreate(lesson.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" && uri.Scheme != "http" ||
                !uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new FormatException($"Aula {lesson.Ordem}: informe uma URL HTTP(S) M3U8 válida.");
            if (!urls.Add(lesson.Url)) throw new FormatException($"URL repetida na aula {lesson.Ordem}.");
        }
        return manifest with { Aulas = manifest.Aulas.OrderBy(a => a.Ordem).ToList() };
    }

    public static string SafeName(string value)
    {
        var name = Regex.Replace(value ?? "", "[\\x00-\\x1f<>:\"/\\\\|?*]", "_").Trim().TrimEnd('.');
        if (name.Length == 0 || name == "." || name == "..") name = "_";
        if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase)) name = "_" + name;
        return name.Length > 100 ? name[..100].TrimEnd(' ', '.') : name;
    }
    public static string FileStem(Lesson lesson) => $"{lesson.Ordem:D3} - {SafeName(lesson.Titulo)}";
    public string Destination(string root) => Path.Combine(root, SafeName(Curso), string.IsNullOrWhiteSpace(Modulo) ? "" : SafeName(Modulo));
}