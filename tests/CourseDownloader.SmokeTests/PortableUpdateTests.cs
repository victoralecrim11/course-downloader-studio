using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CourseDownloader.Core;

internal static class PortableUpdateTests
{
    internal static async Task RunAsync(Action<bool,string> check)
    {
        var root=Directory.CreateTempSubdirectory("studio-portable-regression-").FullName;
        try
        {
            foreach(bool zip in new[]{true,false})
            foreach(bool legacy in new[]{true,false})
            {
                var folder=Directory.CreateDirectory(Path.Combine(root,(zip?"zip":"tar")+(legacy?"-legacy":"-canonical"))).FullName;
                var name=zip?"CourseDownloaderStudio-win-x64-multi.zip":"CourseDownloaderStudio-linux-x64.tar.gz";
                var file=Path.Combine(folder,legacy?name:ReleaseUpdater.CanonicalAsset(name));
                var executable=zip?"CourseDownloaderStudio.exe":"CourseDownloaderStudio.Avalonia";
                var old=Directory.CreateDirectory(Path.Combine(folder,"old")).FullName;
                File.WriteAllText(Path.Combine(old,"personal.txt"),"preserve");
                WriteArchive(file,zip,executable,false);
                var update=Metadata(file);
                var installed=await PortableUpdateInstaller.InstallArchiveAsync(update,file,CancellationToken.None);
                check(File.ReadAllText(installed)=="fixture"&&File.ReadAllText(Path.Combine(old,"personal.txt"))=="preserve", "Portable "+(zip?"ZIP":"TAR")+" installed beside original");
                try{await PortableUpdateInstaller.InstallArchiveAsync(update,file,CancellationToken.None);check(false,"Existing destination refused");}
                catch(IOException){check(true,"Existing destination refused");}
                Directory.Delete(Path.GetDirectoryName(installed)!,true);
                try{await PortableUpdateInstaller.InstallArchiveAsync(update with{Sha256=new string('0',64)},file,CancellationToken.None);check(false,"Portable hash mismatch refused");}
                catch(IOException){check(true,"Portable hash mismatch refused");}
                WriteArchive(file,zip,executable,true);
                try{await PortableUpdateInstaller.InstallArchiveAsync(Metadata(file),file,CancellationToken.None);check(false,"Traversal refused");}
                catch(IOException){check(true,"Traversal refused");}
                check(!Directory.EnumerateDirectories(folder).Any(d=>Path.GetFileName(d).StartsWith(".studio-install-"))&&
                    !Directory.Exists(Path.Combine(folder,"CourseDownloaderStudio-2.0.0"))&&!File.Exists(Path.Combine(folder,"escape.txt")),"Portable failure leaves no partial installation");
            }
        }
        finally{Directory.Delete(root,true);}
    }

    private static StudioUpdate Metadata(string file)
    {
        var bytes=File.ReadAllBytes(file);var name=Path.GetFileName(file);
        return new(new Version(2,0,0),name,new Uri(ReleaseUpdater.ReleasesPage+"/download/v2.0.0/"+name),
            Convert.ToHexString(SHA256.HashData(bytes)),bytes.Length);
    }

    private static void WriteArchive(string file,bool zip,string executable,bool malicious)
    {
        using var stream=File.Create(file);
        if(zip)
        {
            using var archive=new ZipArchive(stream,ZipArchiveMode.Create);
            var entry=archive.CreateEntry(malicious?"../escape.txt":executable);
            using var writer=new StreamWriter(entry.Open(),new UTF8Encoding(false));
            writer.Write("fixture");
        }
        else
        {
            using var gzip=new GZipStream(stream,CompressionMode.Compress);
            using var archive=new TarWriter(gzip,TarEntryFormat.Pax);
            var entry=new PaxTarEntry(TarEntryType.RegularFile,"CourseDownloaderStudio-linux-x64-preview/"+(malicious?"../escape.txt":executable));
            entry.Mode=UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute;
            using var data=new MemoryStream(Encoding.UTF8.GetBytes("fixture"));
            entry.DataStream=data;
            archive.WriteEntry(entry);
        }
    }
}
