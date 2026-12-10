using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using CourseDownloader.Core;

internal static class PortableUpdateTests
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        var root=Path.Combine(Path.GetTempPath(),"studio-portable-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            StudioUpdate Meta(string path)
            {
                var name=Path.GetFileName(path);
                return new(new Version(2,0,0),name,new Uri(ReleaseUpdater.ReleasesPage+"/download/v2.0.0/"+name),
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),new FileInfo(path).Length);
            }
            var zip=Path.Combine(root,"CourseDownloaderStudio-win-x64-multi.zip");
            void CreateZip(string entry)
            {
                if(File.Exists(zip))File.Delete(zip);
                using var z=ZipFile.Open(zip,ZipArchiveMode.Create);
                using var writer=new StreamWriter(z.CreateEntry(entry).Open());
                writer.Write("synthetic executable");
            }
            CreateZip("CourseDownloaderStudio.exe");
            var executable=await PortableUpdate.PrepareAsync(Meta(zip),zip,CancellationToken.None);
            check(File.ReadAllText(executable)=="synthetic executable"&&File.Exists(zip),"Portable ZIP prepared separately");
            try{await PortableUpdate.PrepareAsync(Meta(zip),zip,CancellationToken.None);check(false,"No overwrite installation");}
            catch(IOException){check(File.Exists(executable),"No overwrite installation");}
            Directory.Delete(Path.GetDirectoryName(executable)!,true);
            CreateZip("../outside.exe");
            try{await PortableUpdate.PrepareAsync(Meta(zip),zip,CancellationToken.None);check(false,"Archive traversal rejected");}
            catch(IOException){check(!File.Exists(Path.Combine(root,"outside.exe"))&&!Directory.Exists(Path.Combine(root,"instalacao-portatil")),"Archive traversal rejected and staging cleaned");}
            CreateZip("CourseDownloaderStudio.exe");
            try{await PortableUpdate.PrepareAsync(Meta(zip) with{Sha256=new string('0',64)},zip,CancellationToken.None);check(false,"Modified package rejected before extraction");}
            catch(IOException){check(!Directory.Exists(Path.Combine(root,"instalacao-portatil")),"Modified package rejected before extraction");}
            var tarPath=Path.Combine(root,"CourseDownloaderStudio-linux-x64.tar.gz");
            using(var stream=File.Create(tarPath))
            using(var gzip=new GZipStream(stream,CompressionMode.Compress))
            using(var tar=new TarWriter(gzip))
            {
                var entry=new PaxTarEntry(TarEntryType.RegularFile,"CourseDownloaderStudio-linux-x64-preview/CourseDownloaderStudio.Avalonia");
                using var data=new MemoryStream(System.Text.Encoding.UTF8.GetBytes("synthetic Linux binary"));
                entry.DataStream=data;
                tar.WriteEntry(entry);
            }
            var linuxExe=await PortableUpdate.PrepareAsync(Meta(tarPath),tarPath,CancellationToken.None);
            check(File.ReadAllText(linuxExe)=="synthetic Linux binary","Linux TAR prepared separately");
            if(OperatingSystem.IsLinux())check((File.GetUnixFileMode(linuxExe)&UnixFileMode.UserExecute)!=0,"Linux launcher executable");
            Directory.Delete(Path.GetDirectoryName(linuxExe)!,true);
            var single=Path.Combine(root,"CourseDownloaderStudio-win-x64-single.exe");
            File.WriteAllText(single,"synthetic single binary");
            var singleExe=await PortableUpdate.PrepareAsync(Meta(single),single,CancellationToken.None);
            check(File.ReadAllText(singleExe)=="synthetic single binary","Single executable prepared");
            Directory.Delete(Path.GetDirectoryName(singleExe)!,true);
            using var cancelled=new CancellationTokenSource();
            cancelled.Cancel();
            try{await PortableUpdate.PrepareAsync(Meta(single),single,cancelled.Token);check(false,"Cancelled preparation");}
            catch(OperationCanceledException){check(!Directory.Exists(Path.Combine(root,"instalacao-portatil")),"Cancelled preparation leaves no installation");}
            check(!PortableUpdate.Supports("CourseDownloaderStudio-linux-amd64.deb"),"Native install remains package-manager controlled");
        }
        finally{Directory.Delete(root,true);}
    }
}
