using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using CourseDownloader.Core;

internal static class UpdateInstallerTests
{
    internal static async Task RunAsync(Action<bool,string> check)
    {
        if(!OperatingSystem.IsLinux()&&!OperatingSystem.IsWindows())return;
        var root=Directory.CreateTempSubdirectory("studio-installer-regression-").FullName;
        try
        {
            var target=Path.Combine(root,OperatingSystem.IsWindows()?"Studio Test.exe":"Studio Test.AppImage");
            var oldBytes=Encoding.UTF8.GetBytes("old synthetic executable");
            var newBytes=Encoding.UTF8.GetBytes("new synthetic executable");
            File.WriteAllBytes(target,oldBytes);
            if(OperatingSystem.IsLinux())File.SetUnixFileMode(target,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            var digest=Convert.ToHexString(SHA256.HashData(newBytes));
            var code=await RunHelperAsync(root,target,newBytes,digest,newBytes.Length);
            check(code==0&&File.ReadAllBytes(target).SequenceEqual(newBytes),"External installer replaces a disposable file");
            var backups=Directory.GetFiles(root,Path.GetFileName(target)+".backup.*");
            check(backups.Length==1&&File.ReadAllBytes(backups[0]).SequenceEqual(oldBytes),"External installer preserves previous file");
            if(OperatingSystem.IsLinux())check(File.GetUnixFileMode(target).HasFlag(UnixFileMode.UserExecute),"AppImage executable mode preserved");
            code=await RunHelperAsync(root,target,newBytes,new string('0',64),newBytes.Length);
            check(code!=0&&File.ReadAllBytes(target).SequenceEqual(newBytes),"External installer refuses incorrect SHA-256");
            code=await RunHelperAsync(root,target,newBytes,digest,newBytes.Length+1);
            check(code!=0&&File.ReadAllBytes(target).SequenceEqual(newBytes),"External installer refuses incorrect size");
            check(Directory.GetDirectories(root).Length==0&&Directory.GetFiles(root,Path.GetFileName(target)+".update.*").Length==0,"Installer cleans temporary files");
            if(OperatingSystem.IsLinux())
            {
                var single=Path.Combine(root,"CourseDownloaderStudio-linux-x64-single");
                File.WriteAllBytes(single,oldBytes);
                File.SetUnixFileMode(single,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
                code=await RunHelperAsync(root,single,newBytes,digest,newBytes.Length,"single");
                check(code==0&&File.ReadAllBytes(single).SequenceEqual(newBytes)&&File.GetUnixFileMode(single).HasFlag(UnixFileMode.UserExecute),"Single-file installer replaces a disposable Linux executable");
                check(File.ReadAllBytes(Directory.GetFiles(root,Path.GetFileName(single)+".backup.*").Single()).SequenceEqual(oldBytes),"Single-file installer preserves previous executable");
                code=await RunHelperAsync(root,single,newBytes,new string('0',64),newBytes.Length,"single");
                check(code!=0&&File.ReadAllBytes(single).SequenceEqual(newBytes),"Single-file installer rejects invalid SHA-256");
            }
        }
        finally{Directory.Delete(root,true);}
    }

    private static async Task<int> RunHelperAsync(string root,string target,byte[] bytes,string digest,long size,string kind="appimage")
    {
        var folder=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N"))).FullName;
        var file=Path.Combine(folder,"synthetic-package");
        File.WriteAllBytes(file,bytes);
        // A PID outside the supported OS PID range: no running application is touched.
        const string pid="2147483647";
        var psi=new ProcessStartInfo
        {
            UseShellExecute=false,WorkingDirectory=root,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        if(OperatingSystem.IsWindows())
        {
            psi.FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe");
            foreach(var arg in new[]{"-NoProfile","-EncodedCommand",Convert.ToBase64String(Encoding.Unicode.GetBytes(UpdateInstaller.WindowsScript))})
                psi.ArgumentList.Add(arg);
            psi.Environment["STUDIO_INSTALL_FOLDER"]=folder;
            psi.Environment["STUDIO_INSTALL_FILE"]=file;
            psi.Environment["STUDIO_INSTALL_TARGET"]=target;
            psi.Environment["STUDIO_INSTALL_HASH"]=digest;
            psi.Environment["STUDIO_INSTALL_SIZE"]=size.ToString(System.Globalization.CultureInfo.InvariantCulture);
            psi.Environment["STUDIO_INSTALL_PID"]=pid;
        }
        else
        {
            psi.FileName="/bin/bash";
            foreach(var arg in new[]{"-c",UpdateInstaller.LinuxScript,"studio-test",folder,file,digest,size.ToString(System.Globalization.CultureInfo.InvariantCulture),pid,kind,target})
                psi.ArgumentList.Add(arg);
        }
        using var process=Process.Start(psi)??throw new IOException("Cannot start test installer.");
        var stdout=process.StandardOutput.ReadToEndAsync();
        var stderr=process.StandardError.ReadToEndAsync();
        try
        {
            await process.StandardInput.WriteLineAsync("");
            process.StandardInput.Close();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);
            Console.WriteLine((await stdout)+(await stderr));
            return process.ExitCode;
        }
        finally{if(!process.HasExited)process.Kill(true);}
    }
}
