using System.Diagnostics;

namespace CourseDownloader.Core;

public sealed class DownloadEngine(string executable, string ffmpeg, string? ytDlp = null)
{
    public async Task<string> DownloadAsync(Lesson lesson, string directory, CancellationToken token,
        IProgress<DownloadTelemetry>? progress = null, string? maxSpeed = null)
    {
        token.ThrowIfCancellationRequested();
        var kind=MediaSources.Classify(lesson.Url);
        var motor=kind switch {MediaKind.Hls=>executable,MediaKind.YouTube=>ytDlp,_=>ffmpeg};
        if (string.IsNullOrWhiteSpace(motor)||!File.Exists(motor)||!File.Exists(ffmpeg))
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
        var info = new ProcessStartInfo(motor)
        {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = work,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        string[] arguments=kind switch
        {
            MediaKind.Hls=>[lesson.Url,"--save-dir",work,"--tmp-dir",Path.Combine(work,"tmp"),
                "--save-name",stem,"--auto-select","--ffmpeg-binary-path",ffmpeg,
                "--mux-after-done","format=mp4","--no-ansi-color","--force-ansi-console","--thread-count","4"],
            MediaKind.YouTube=>["--ignore-config","--no-plugin-dirs","--no-playlist","--no-cache-dir",
                "--no-overwrites","--ffmpeg-location",ffmpeg,"--newline",
                "-f","bv[ext=mp4][vcodec^=avc1]+ba[ext=m4a]/b[ext=mp4][vcodec^=avc1]",
                "--merge-output-format","mp4","-o",output.Replace("%","%%"),"--",MediaSources.YouTubeUrl(lesson.Url,false)],
            _=>["-nostdin","-hide_banner","-loglevel","error","-protocol_whitelist","http,https,tcp,tls,crypto",
                "-rw_timeout","30000000","-i",lesson.Url,"-map","0:v:0","-map","0:a:0?",
                "-c:v","libx264","-preset","fast","-pix_fmt","yuv420p","-c:a","aac","-movflags","+faststart","-n",output]
        };
        foreach(var argument in arguments)info.ArgumentList.Add(argument);
        if (!string.IsNullOrWhiteSpace(maxSpeed) && kind==MediaKind.Hls)
        { info.ArgumentList.Add("--max-speed"); info.ArgumentList.Add(maxSpeed); }
        else if(!string.IsNullOrWhiteSpace(maxSpeed)&&kind!=MediaKind.Hls)
            throw new FormatException("O limite de velocidade desta fila é suportado apenas para HLS.");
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