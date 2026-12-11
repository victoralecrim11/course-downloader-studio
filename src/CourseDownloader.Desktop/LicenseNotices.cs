using System.IO;
using System.IO.Compression;

namespace CourseDownloader.Desktop;

internal static class LicenseNotices
{
    private const string Resource="CourseStudio.Notices.THIRD-PARTY-NOTICES.zip";

    internal static Stream Open()=>typeof(LicenseNotices).Assembly.GetManifestResourceStream(Resource)
        ?? throw new InvalidOperationException("Avisos indisponíveis nesta build de desenvolvimento. Use um pacote publicado pelo script de distribuição.");

    internal static void Verify()
    {
        using var source=Open();
        using var archive=new ZipArchive(source,ZipArchiveMode.Read);
        foreach(var name in new[]{"LICENSE","THIRD-PARTY.md","nuget/inventory.json","upstream-licenses/README.md"})
        {
            var entry=archive.GetEntry(name);
            if(entry==null||entry.Length==0)throw new InvalidDataException("Aviso obrigatório ausente: "+name);
        }
        using var inventory=archive.GetEntry("nuget/inventory.json")!.Open();
        using var json=System.Text.Json.JsonDocument.Parse(inventory);
        if(json.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Array||json.RootElement.GetArrayLength()==0)
            throw new InvalidDataException("Inventário de licenças vazio.");
    }
}
