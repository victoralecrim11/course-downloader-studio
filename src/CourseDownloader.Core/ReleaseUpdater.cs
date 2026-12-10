using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace CourseDownloader.Core;

public sealed record StudioUpdate(Version Version,string AssetName,Uri DownloadUrl,string Sha256,long Size);
public static class ReleaseUpdater
{
    public const string Repository="victoralecrim11/course-downloader-studio";
    public const string ReleasesPage="https://github.com/"+Repository+"/releases";
    private const long MaxBytes=1024L*1024*1024;
    public static string? CurrentAsset()
    {
        if(RuntimeInformation.ProcessArchitecture!=Architecture.X64)return null;
        if(OperatingSystem.IsWindows())return File.Exists(Path.Combine(AppContext.BaseDirectory,"CourseDownloaderStudio.dll"))?
            "CourseDownloaderStudio-win-x64-multi.zip":"CourseDownloaderStudio-win-x64-single.exe";
        if(!OperatingSystem.IsLinux())return null;
        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE")))return "CourseDownloaderStudio-linux-x64.AppImage";
        if(AppContext.BaseDirectory.StartsWith("/opt/course-downloader-studio/",StringComparison.Ordinal))
        {
            if(File.Exists("/etc/arch-release"))return "CourseDownloaderStudio-linux-x64.pkg.tar.zst";
            if(File.Exists("/etc/debian_version"))return "CourseDownloaderStudio-linux-amd64.deb";
            return null;
        }
        return "CourseDownloaderStudio-linux-x64.tar.gz";
    }
    private static HttpClient Client()
    {
        var client=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CourseDownloaderStudio/1.1");
        return client;
    }
    public static StudioUpdate? ParseRelease(string json,Version current,string assetName)
    {
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())return null;
        var tag=root.GetProperty("tag_name").GetString()??"";
        if(!tag.StartsWith("v",StringComparison.Ordinal)||!Version.TryParse(tag[1..],out var version)
            ||version.Build<0||version.Revision>=0||tag!="v"+version||version<=current)return null;
        foreach(var asset in root.GetProperty("assets").EnumerateArray())
        {
            if(asset.GetProperty("name").GetString()!=assetName)continue;
            if(asset.GetProperty("state").GetString()!="uploaded")throw new IOException("Pacote não publicado completamente.");
            var expected=ReleasesPage+"/download/"+tag+"/"+assetName;
            if(asset.GetProperty("browser_download_url").GetString()!=expected)
                throw new IOException("Endereço de atualização inesperado.");
            var digest=asset.GetProperty("digest").GetString()??"";
            if(!digest.StartsWith("sha256:",StringComparison.Ordinal)||digest.Length!=71||!digest[7..].All(Uri.IsHexDigit))
                throw new IOException("Atualização sem SHA-256 verificável.");
            var size=asset.GetProperty("size").GetInt64();
            if(size<=0||size>MaxBytes)throw new IOException("Tamanho de atualização inválido.");
            return new(version,assetName,new Uri(expected),digest[7..],size);
        }
        return null;
    }
    public static async Task<StudioUpdate?> CheckAsync(Version current,string assetName,CancellationToken token)
    {
        using var client=Client();
        using var response=await client.GetAsync("https://api.github.com/repos/"+Repository+"/releases/latest",token);
        if(response.StatusCode==HttpStatusCode.NotFound)return null;
        response.EnsureSuccessStatusCode();
        return ParseRelease(await response.Content.ReadAsStringAsync(token),new Version(current.Major,current.Minor,Math.Max(0,current.Build)),assetName);
    }
    public static async Task<string> DownloadAsync(StudioUpdate update,string directory,IProgress<double>? progress,CancellationToken token)
    {
        using var client=Client();
        return await DownloadAsync(update,directory,progress,token,client);
    }
    // Keep distinct releases in separate directories. Existing files must pass the
    // same size/digest checks as fresh downloads. Never replace a failed cache entry.
    public static async Task<(string Path,bool Reused)> StageAsync(StudioUpdate update,string root,IProgress<double>? progress,CancellationToken token,HttpClient? client=null)
    {
        Validate(update);
        token.ThrowIfCancellationRequested();
        if(!Path.IsPathFullyQualified(root))throw new IOException("Escolha uma pasta absoluta.");
        var folder=Path.Combine(root,"CourseDownloaderStudio-v"+update.Version);
        Directory.CreateDirectory(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("A pasta da atualização não pode ser um link.");
        var path=Path.Combine(folder,update.AssetName);
        if(File.Exists(path))
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pacote existente não pode ser um link.");
            await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
            if(stream.Length!=update.Size||!string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(stream,token)),update.Sha256,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Pacote existente não corresponde à release. Escolha outra pasta ou remova essa cópia manualmente.");
            progress?.Report(100);
            return (path,true);
        }
        return (client==null?await DownloadAsync(update,folder,progress,token):await DownloadAsync(update,folder,progress,token,client),false);
    }
    internal static void Validate(StudioUpdate update)
    {
        if(string.IsNullOrWhiteSpace(update.AssetName)||Path.GetFileName(update.AssetName)!=update.AssetName||
           update.AssetName.IndexOfAny(['/', '\\', ':'])>=0||update.AssetName is "." or ".."||
           update.Version.Build<0||update.Version.Revision>=0||update.Size<=0||update.Size>MaxBytes||
           update.Sha256.Length!=64||!update.Sha256.All(Uri.IsHexDigit)||
           update.DownloadUrl.AbsoluteUri!=ReleasesPage+"/download/v"+update.Version+"/"+update.AssetName)
            throw new IOException("Pacote inválido.");
    }
    // The caller supplies a folder chosen by the user; no automatic execution or overwrite.
    public static async Task<string> DownloadAsync(StudioUpdate update,string directory,IProgress<double>? progress,CancellationToken token,HttpClient client)
    {
        Validate(update);
        var target=Path.Combine(directory,update.AssetName);
        if(File.Exists(target))throw new IOException("O arquivo já existe. Escolha outra pasta ou remova a cópia antiga.");
        var temp=Path.Combine(directory,".studio-update-"+Guid.NewGuid().ToString("N")+".part");
        try
        {
            using var response=await client.GetAsync(update.DownloadUrl,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long length&&length!=update.Size)throw new IOException("Tamanho divergente.");
            await using(var input=await response.Content.ReadAsStreamAsync(token))
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            using(var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer=new byte[81920];long received=0;int count;
                while((count=await input.ReadAsync(buffer,token))>0)
                {
                    received+=count;if(received>update.Size)throw new IOException("Pacote maior que o declarado.");
                    hash.AppendData(buffer,0,count);await output.WriteAsync(buffer.AsMemory(0,count),token);
                    progress?.Report(100d*received/update.Size);
                }
                if(received!=update.Size||!string.Equals(Convert.ToHexString(hash.GetHashAndReset()),update.Sha256,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Integridade da atualização não confirmada (SHA-256/tamanho).");
                await output.FlushAsync(token);
            }
            token.ThrowIfCancellationRequested();File.Move(temp,target,false);return target;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
