using System.Diagnostics;

namespace CourseDownloader.Core;

public sealed class DownloadEngine(string executable, string ffmpeg)
{
    public async Task<string> DownloadAsync(Lesson lesson, string directory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(executable) || !File.Exists(ffmpeg))
            throw new FileNotFoundException("Motor de download ou FFmpeg não encontrado.");
        Directory.CreateDirectory(directory);
        var stem = CourseManifest.FileStem(lesson);
        var target = Path.Combine(directory, stem + ".mp4");
        if (File.Exists(target)) return "Já existe (ignorado)";
        // Use a separate work directory: partial output is never treated as completed.
        var work = Path.Combine(directory, ".incompletos", stem);
        Directory.CreateDirectory(work);
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { lesson.Url, "--save-dir", work, "--tmp-dir", Path.Combine(work, "tmp"),
            "--save-name", stem, "--auto-select", "--ffmpeg-binary-path", ffmpeg,
            "--mux-after-done", "format=mp4", "--no-ansi-color" })
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Não foi possível iniciar o motor.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var registration = token.Register(() => { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } });
        await process.WaitForExitAsync();
        await Task.WhenAll(stdout, stderr);
        token.ThrowIfCancellationRequested();
        var output = Path.Combine(work, stem + ".mp4");
        if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0)
            throw new IOException($"Motor retornou código {process.ExitCode} ou não produziu MP4. Confira a validade e a permissão do link.");
        File.Move(output, target, overwrite: false);
        return "Concluído";
    }
}