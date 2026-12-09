using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace CourseDownloader.Desktop;

internal sealed record EnginePaths(string Downloader, string FFmpeg)
{
    public static EnginePaths Resolve(bool requireEmbedded = false) =>
        new(ResolveTool("N_m3u8DL-RE.exe", requireEmbedded), ResolveTool("ffmpeg.exe", requireEmbedded));

    private static string ResolveTool(string name, bool requireEmbedded)
    {
        var assembly = typeof(EnginePaths).Assembly;
        using var resource = assembly.GetManifestResourceStream("CourseStudio.Tools." + name);
        if (resource is null)
        {
            if (requireEmbedded) throw new InvalidDataException("Motor não incorporado: " + name);
            var sibling = Path.Combine(AppContext.BaseDirectory, name);
            return File.Exists(sibling) ? sibling : throw new FileNotFoundException("Motor não encontrado: " + name, sibling);
        }

        // Single-file publication does not change OS execution permissions.
        // Use a versioned, per-user cache; do not override security or runtime settings.
        string hash = Convert.ToHexString(SHA256.HashData(resource)).ToLowerInvariant();
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CourseDownloaderStudio", "tools", hash);
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, name);
        if (Matches(target, hash)) return target;
        var temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var input = assembly.GetManifestResourceStream("CourseStudio.Tools." + name)!)
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            if (!Matches(temporary, hash)) throw new InvalidDataException("Falha de integridade: " + name);
            try { File.Move(temporary, target, overwrite: true); }
            catch (IOException) when (Matches(target, hash)) { /* Another instance completed extraction. */ }
            if (!Matches(target, hash)) throw new InvalidDataException("Motor extraído inválido: " + name);
            return target;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static bool Matches(string path, string hash)
    {
        if (!File.Exists(path)) return false;
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).Equals(hash, StringComparison.OrdinalIgnoreCase);
    }

    public static void VerifyExecutable(string path, string argument)
    {
        var info = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(path)! };
        info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Não foi possível iniciar o motor.");
        if (!process.WaitForExit(30000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Tempo de verificação excedido.");
        }
        if (process.ExitCode != 0) throw new IOException("Motor retornou código " + process.ExitCode);
    }
}