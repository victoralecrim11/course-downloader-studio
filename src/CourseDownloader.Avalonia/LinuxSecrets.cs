using System.Diagnostics;
using System.Security.Cryptography;

namespace CourseDownloader.AvaloniaDesktop;

// Secret Service holds only the AES key. Ciphertexts live in a private per-user directory.
// No fallback to plaintext, machine ID, or environment-variable keys.
internal static class LinuxSecrets
{
    internal static string StateDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CourseDownloaderStudio", "avalonia-linux");
    private static readonly object Gate = new();
    private static byte[]? key;
    internal static void PrivateDirectory(string directory)
    {
        if(!OperatingSystem.IsLinux())throw new PlatformNotSupportedException("Armazenamento seguro desta prévia disponível em Linux.");
        Directory.CreateDirectory(directory,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
        if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("Diretório de estado não pode ser um link.");
        File.SetUnixFileMode(directory,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
    }
    private static (int Code,string Output) SecretTool(string command,string? input=null)
    {
        var info=new ProcessStartInfo("/usr/bin/secret-tool"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
        info.ArgumentList.Add(command);
        if(command=="store")info.ArgumentList.Add("--label=Course Downloader Studio");
        foreach(var arg in new[]{"application","course-downloader-studio","purpose","avalonia-key-v1"})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)??throw new IOException("Secret Service indisponível.");
        var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();
        if(input!=null)p.StandardInput.Write(input);p.StandardInput.Close();
        if(!p.WaitForExit(30000)){p.Kill(true);throw new IOException("Desbloqueie o cofre Secret Service e tente novamente.");}
        Task.WaitAll(output,error);
        return (p.ExitCode,output.Result.Trim());
    }
    private static byte[] Key()
    {
        lock(Gate)
        {
            if(key!=null)return key;
            // The automated UI test never opens real session files.
            if(Program.VerifyUi)return key=RandomNumberGenerator.GetBytes(32);
            PrivateDirectory(StateDirectory);
            var marker=Path.Combine(StateDirectory,"key-established");
            using var mutex=new FileStream(Path.Combine(StateDirectory,"key.lock"),new FileStreamOptions{Mode=FileMode.OpenOrCreate,Access=FileAccess.ReadWrite,Share=FileShare.None,UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite});
            var lookup=SecretTool("lookup");
            if(lookup.Code==0&&!string.IsNullOrWhiteSpace(lookup.Output))
            {
                var loaded=Convert.FromBase64String(lookup.Output);
                if(loaded.Length!=32)throw new CryptographicException("Chave inválida.");
                File.WriteAllText(marker,"1");return key=loaded;
            }
            if(File.Exists(marker)||Directory.EnumerateFiles(StateDirectory,"*.bin",SearchOption.AllDirectories).Any())
                throw new CryptographicException("Chave existente indisponível. Desbloqueie o cofre; dados preservados.");
            if(lookup.Code!=1)throw new IOException("Secret Service indisponível.");
            var generated=RandomNumberGenerator.GetBytes(32);
            if(SecretTool("store",Convert.ToBase64String(generated)).Code!=0)throw new IOException("Não foi possível guardar a chave no cofre.");
            var verified=SecretTool("lookup");
            if(verified.Code!=0||verified.Output!=Convert.ToBase64String(generated))throw new CryptographicException("Chave não confirmada.");
            File.WriteAllText(marker,"1");return key=generated;
        }
    }
    internal static byte[] Protect(byte[] plain)
    {
        var nonce=RandomNumberGenerator.GetBytes(12);var tag=new byte[16];var cipher=new byte[plain.Length];
        using var aes=new AesGcm(Key(),16);
        aes.Encrypt(nonce,plain,cipher,tag,"CourseStudio-v1"u8);
        return [1,..nonce,..tag,..cipher];
    }
    internal static byte[] Unprotect(byte[] data)
    {
        if(data.Length<29||data[0]!=1)throw new CryptographicException("Formato protegido inválido.");
        var plain=new byte[data.Length-29];
        using var aes=new AesGcm(Key(),16);
        aes.Decrypt(data.AsSpan(1,12),data.AsSpan(29),data.AsSpan(13,16),plain,"CourseStudio-v1"u8);
        return plain;
    }
}
