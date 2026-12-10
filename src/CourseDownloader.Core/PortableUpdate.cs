using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CourseDownloader.Core;

// Side-by-side installation. Never replace the running executable or run a package.
public static class PortableUpdate
{
    private const long MaxExpandedBytes=2L*1024*1024*1024;
    private const int MaxEntries=10000;
    public static bool Supports(string asset)=>asset is "CourseDownloaderStudio-win-x64-single.exe"
        or "CourseDownloaderStudio-win-x64-multi.zip" or "CourseDownloaderStudio-linux-x64.tar.gz"
        or "CourseDownloaderStudio-linux-x64.AppImage";

    public static async Task<string> PrepareAsync(StudioUpdate update,string package,CancellationToken token)
    {
        ReleaseUpdater.Validate(update);
        if(!Supports(update.AssetName)||!Path.IsPathFullyQualified(package)||Path.GetFileName(package)!=update.AssetName)
            throw new IOException("Formato de instalação portátil inválido.");
        token.ThrowIfCancellationRequested();
        var parent=Path.GetDirectoryName(package)!;
        if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(package)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Links não são permitidos na preparação da atualização.");
        var destination=Path.Combine(parent,"instalacao-portatil");
        if(Directory.Exists(destination)||File.Exists(destination))
            throw new IOException("A instalação preparada já existe. Preserve-a ou escolha outra pasta de atualização.");
        var temp=Path.Combine(parent,".studio-install-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            await using var input=new FileStream(package,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
            if(input.Length!=update.Size||!string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(input,token)),update.Sha256,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Integridade do pacote não confirmada.");
            input.Position=0;
            string launcher;
            long total=0;int entries=0;
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            async Task WriteEntry(string relative,Stream? data,long length)
            {
                token.ThrowIfCancellationRequested();
                if(++entries>MaxEntries||length<0||length>MaxExpandedBytes-total)
                    throw new IOException("Limite de extração excedido.");
                var normalized=relative.TrimEnd('/');
                var parts=normalized.Split('/');
                if(parts.Any(p=>p.Length==0||p is "." or ".."||p.EndsWith('.')||p.EndsWith(' ')||
                    p.Any(c=>c<' '||c is '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*')||
                    IsReserved(p)))
                    throw new IOException("Caminho inválido no pacote.");
                if(!names.Add(normalized))throw new IOException("Entrada duplicada no pacote.");
                var target=Path.Combine(temp,Path.Combine(parts));
                if(data==null){Directory.CreateDirectory(target);return;}
                total+=length;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
                var buffer=new byte[81920];long written=0;int count;
                while((count=await data.ReadAsync(buffer,token))>0)
                {
                    written+=count;if(written>length)throw new IOException("Entrada maior que o declarado.");
                    await output.WriteAsync(buffer.AsMemory(0,count),token);
                }
                if(written!=length)throw new IOException("Entrada incompleta.");
            }
            if(update.AssetName.EndsWith(".zip",StringComparison.Ordinal))
            {
                using var archive=new ZipArchive(input,ZipArchiveMode.Read,leaveOpen:true);
                foreach(var entry in archive.Entries)
                {
                    var type=(entry.ExternalAttributes>>16)&0xF000;
                    if(type!=0&&type!=0x8000&&type!=0x4000)throw new IOException("Tipo de entrada ZIP não permitido.");
                    if((entry.ExternalAttributes&0x400)!=0)throw new IOException("Link ZIP não permitido.");
                    if(entry.FullName.EndsWith('/'))await WriteEntry(entry.FullName,null,0);
                    else {using var data=entry.Open();await WriteEntry(entry.FullName,data,entry.Length);}
                }
                launcher="CourseDownloaderStudio.exe";
            }
            else if(update.AssetName.EndsWith(".tar.gz",StringComparison.Ordinal))
            {
                using var gzip=new GZipStream(input,CompressionMode.Decompress,leaveOpen:true);
                using var tar=new TarReader(gzip,leaveOpen:true);
                TarEntry? entry;
                while((entry=tar.GetNextEntry())!=null)
                {
                    const string prefix="CourseDownloaderStudio-linux-x64-preview";
                    if(entry.Name.TrimEnd('/')==prefix&&entry.EntryType==TarEntryType.Directory)continue;
                    if(!entry.Name.StartsWith(prefix+"/",StringComparison.Ordinal))throw new IOException("Raiz TAR inesperada.");
                    var relative=entry.Name[(prefix.Length+1)..];
                    if(entry.EntryType==TarEntryType.Directory)await WriteEntry(relative,null,0);
                    else if(entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile)
                    {
                        if(entry.DataStream==null&&entry.Length!=0)throw new IOException("Entrada TAR inválida.");
                        await WriteEntry(relative,entry.DataStream??Stream.Null,entry.Length);
                    }
                    else throw new IOException("Tipo de entrada TAR não permitido.");
                }
                launcher="CourseDownloaderStudio.Avalonia";
            }
            else
            {
                launcher=update.AssetName;
                await WriteEntry(launcher,input,update.Size);
            }
            var exe=Path.Combine(temp,launcher);
            if(!File.Exists(exe)||new FileInfo(exe).Length==0)throw new IOException("Executável ausente no pacote.");
            if(OperatingSystem.IsLinux()&&(launcher=="CourseDownloaderStudio.Avalonia"||launcher.EndsWith(".AppImage",StringComparison.Ordinal)))
            {
                File.SetUnixFileMode(exe,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
                var register=Path.Combine(temp,"register-native-host-linux.sh");
                if(File.Exists(register))File.SetUnixFileMode(register,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            }
            token.ThrowIfCancellationRequested();
            Directory.Move(temp,destination);
            return Path.Combine(destination,launcher);
        }
        finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
    private static bool IsReserved(string part)
    {
        var stem=part.Split('.')[0].ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL"||
            stem.Length==4&&(stem.StartsWith("COM",StringComparison.Ordinal)||stem.StartsWith("LPT",StringComparison.Ordinal))&&stem[3] is >= '0' and <= '9';
    }
}
