using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CourseDownloader.Core;

// Portable editions are installed side by side. Never remove or overwrite the old
// directory, which can contain user media or settings.
public static class PortableUpdateInstaller
{
    private const long MaxExpandedBytes=3L*1024*1024*1024;
    private const int MaxEntries=10000;
    private const string ZipName="video-downloader-studio-win-x64-multi.zip";
    private const string TarName="video-downloader-studio-linux-x64.tar.gz";
    private const string TarRoot="CourseDownloaderStudio-linux-x64-preview";

    public static bool Supported(string asset) => SupportedCanonical(ReleaseUpdater.CanonicalAsset(asset));
    private static bool SupportedCanonical(string asset) =>
        (OperatingSystem.IsWindows()&&asset==ZipName)||(OperatingSystem.IsLinux()&&asset==TarName);

    public static async Task<string> InstallAsync(StudioUpdate update,string path,CancellationToken token)
    {
        if(!Supported(update.AssetName)||!ReleaseUpdater.SameFormat(ReleaseUpdater.CurrentAsset(),update.AssetName))
            throw new IOException("Formato portátil incompatível.");
        return await InstallArchiveAsync(update,path,token);
    }

    internal static async Task<string> InstallArchiveAsync(StudioUpdate update,string path,CancellationToken token)
    {
        if(ReleaseUpdater.CanonicalAsset(update.AssetName) is not (ZipName or TarName)||Path.GetFileName(path)!=update.AssetName)
            throw new IOException("Pacote portátil inválido.");
        if(update.Version.Major<0||update.Version.Minor<0||update.Version.Build<0||update.Version.Revision>=0)
            throw new IOException("Versão inválida.");
        path=Path.GetFullPath(path);
        var parent=Path.GetDirectoryName(path)!;
        var destination=Path.Combine(parent,"CourseDownloaderStudio-"+update.Version);
        if(Directory.Exists(destination)||File.Exists(destination))throw new IOException("A pasta da nova versão já existe.");
        var work=Path.Combine(parent,".studio-install-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            if(OperatingSystem.IsLinux())File.SetUnixFileMode(work,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            var snapshot=Path.Combine(work,"package");
            await using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true))
            await using(var output=new FileStream(snapshot,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            {
                if(update.Size<=0||update.Size>1024L*1024*1024||input.Length!=update.Size)throw new IOException("Tamanho inválido.");
                await CopyBoundedAsync(input,output,update.Size,token);
            }
            await UpdateInstaller.VerifyFileAsync(update,snapshot,token);
            var stage=Directory.CreateDirectory(Path.Combine(work,"payload")).FullName;
            await Task.Run(async ()=>
            {
                await using var stream=File.OpenRead(snapshot);
                long total=0;int count=0;
                void Limit(long size)
                {
                    if(++count>MaxEntries||size<0||size>MaxExpandedBytes-total)throw new IOException("Limite de extração excedido.");
                    total+=size;
                }
                if(ReleaseUpdater.CanonicalAsset(update.AssetName)==ZipName)
                {
                    using var archive=new ZipArchive(stream,ZipArchiveMode.Read);
                    foreach(var entry in archive.Entries)
                    {
                        token.ThrowIfCancellationRequested();
                        var mode=(entry.ExternalAttributes>>16)&0xf000;
                        if(mode!=0&&mode!=0x8000&&mode!=0x4000)throw new IOException("Tipo de entrada ZIP não permitido.");
                        if((entry.ExternalAttributes&0x400)!=0)throw new IOException("Reparse point não permitido.");
                        bool directory=entry.FullName.EndsWith("/",StringComparison.Ordinal);
                        Limit(entry.Length);
                        var target=SafePath(stage,entry.FullName);
                        if(directory){Directory.CreateDirectory(target);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        await using var source=entry.Open();
                        await using var file=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
                        await CopyBoundedAsync(source,file,entry.Length,token);
                    }
                }
                else
                {
                    using var gzip=new GZipStream(stream,CompressionMode.Decompress);
                    using var archive=new TarReader(gzip);
                    TarEntry? entry;
                    while((entry=archive.GetNextEntry())!=null)
                    {
                        token.ThrowIfCancellationRequested();
                        Limit(entry.Length);
                        if(entry.Name.TrimEnd('/')==TarRoot&&entry.EntryType==TarEntryType.Directory)continue;
                        if(!entry.Name.StartsWith(TarRoot+"/",StringComparison.Ordinal))throw new IOException("Raiz TAR inesperada.");
                        var target=SafePath(stage,entry.Name[(TarRoot.Length+1)..]);
                        if(entry.EntryType==TarEntryType.Directory){Directory.CreateDirectory(target);continue;}
                        if(entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                            throw new IOException("Links e entradas especiais TAR não são permitidos.");
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        await using(var file=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                        {
                            if(entry.DataStream!=null)await CopyBoundedAsync(entry.DataStream,file,entry.Length,token);
                            else if(entry.Length!=0)throw new IOException("Entrada TAR incompleta.");
                        }
                        if(OperatingSystem.IsLinux())File.SetUnixFileMode(target,UnixFileMode.UserRead|UnixFileMode.UserWrite|
                            (entry.Mode&UnixFileMode.UserExecute));
                    }
                }
            },token);
            var executable=Path.Combine(stage,ReleaseUpdater.CanonicalAsset(update.AssetName)==ZipName?"CourseDownloaderStudio.exe":"CourseDownloaderStudio.Avalonia");
            if(!File.Exists(executable)||new FileInfo(executable).Length==0)throw new IOException("Executável esperado ausente.");
            if(ReleaseUpdater.CanonicalAsset(update.AssetName)==TarName&&OperatingSystem.IsLinux()&&!File.GetUnixFileMode(executable).HasFlag(UnixFileMode.UserExecute))
                throw new IOException("Executável Linux sem permissão de execução.");
            token.ThrowIfCancellationRequested();
            Directory.Move(stage,destination);
            return Path.Combine(destination,Path.GetFileName(executable));
        }
        finally{try{Directory.Delete(work,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }

    private static string SafePath(string root,string name)
    {
        var parts=name.TrimEnd('/').Split('/');
        if(parts.Any(p=>p.Length==0||p=="."||p==".."||p.EndsWith('.')||p.EndsWith(' ')||
            p.Contains('\\')||p.Contains(':')||IsReservedDevice(p)||p.Any(char.IsControl)||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0))
            throw new IOException("Caminho de arquivo inválido.");
        var full=Path.GetFullPath(Path.Combine(root,Path.Combine(parts)));
        if(!full.StartsWith(root+Path.DirectorySeparatorChar,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))
            throw new IOException("Entrada fora da pasta de destino.");
        return full;
    }

    private static bool IsReservedDevice(string part)
    {
        var name=part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return name is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"||
            (name.Length==4&&(name.StartsWith("COM",StringComparison.Ordinal)||name.StartsWith("LPT",StringComparison.Ordinal))&&
            "123456789¹²³".Contains(name[3]));
    }

    private static async Task CopyBoundedAsync(Stream input,Stream output,long expected,CancellationToken token)
    {
        var buffer=new byte[81920];long total=0;int n;
        while((n=await input.ReadAsync(buffer,token))>0)
        {
            total+=n;if(total>expected)throw new IOException("Entrada maior que o esperado.");
            await output.WriteAsync(buffer.AsMemory(0,n),token);
        }
        if(total!=expected)throw new IOException("Entrada incompleta.");
        await output.FlushAsync(token);
    }
}
