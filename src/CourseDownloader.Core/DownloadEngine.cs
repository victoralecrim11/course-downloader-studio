using System.Diagnostics;

namespace CourseDownloader.Core;

public sealed class DownloadEngine(string executable, string ffmpeg)
{
    public async Task<string> DownloadAsync(Lesson lesson, string directory, CancellationToken token,
        IProgress<DownloadTelemetry>? progress = null, string? maxSpeed = null)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(executable) || !File.Exists(ffmpeg))
            throw new FileNotFoundException("Motor de download ou FFmpeg não encontrado.");
        Directory.CreateDirectory(directory);
        var stem = CourseManifest.FileStem(lesson);
        var target = Path.Combine(directory, stem + ".mp4");
        if (ExistingVideos.IsUsable(target)) return "Já existe (ignorado)";
        if (File.Exists(target)) throw new IOException("O arquivo de destino está vazio. Remova-o manualmente antes de tentar novamente.");
        var work = DownloadWorkspace.Create(directory, lesson);
        var output = Path.Combine(work, stem + ".mp4");
        // Never accept a partially muxed MP4 from an earlier interrupted attempt.
        if (File.Exists(output)) File.Delete(output);
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { lesson.Url, "--save-dir", work, "--tmp-dir", Path.Combine(work, "tmp"),
            "--save-name", stem, "--auto-select", "--ffmpeg-binary-path", ffmpeg,
            "--mux-after-done", "format=mp4", "--no-ansi-color", "--force-ansi-console",
            "--thread-count", "4" })
            info.ArgumentList.Add(argument);
        if (!string.IsNullOrWhiteSpace(maxSpeed))
        {
            info.ArgumentList.Add("--max-speed"); info.ArgumentList.Add(maxSpeed);
        }
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Não foi possível iniciar o motor.");
        async Task ReadAsync(StreamReader reader)
        {
            // Spectre may redraw progress with CR rather than LF; ReadLineAsync handles both.
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
                if (DownloadTelemetry.Parse(line) is { } sample) progress?.Report(sample);
        }
        var stdout = ReadAsync(process.StandardOutput);
        var stderr = ReadAsync(process.StandardError);
        using var registration = token.Register(() => { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } });
        await process.WaitForExitAsync().ConfigureAwait(false);
        await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0)
            throw new IOException($"Motor retornou código {process.ExitCode} ou não produziu MP4. Confira a validade e a permissão do link.");
        File.Move(output, target, overwrite: false);
        DownloadWorkspace.Complete(directory, lesson);
        return "Concluído";
    }
}