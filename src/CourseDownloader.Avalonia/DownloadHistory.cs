using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CourseDownloader.AvaloniaDesktop;

// Only records successful downloads made by this application. URLs may contain
// temporary credentials; protect them for the current Linux user, never log them.
internal sealed class DownloadHistory(string? storage = null)
{
    private readonly string directory = storage ?? Path.Combine(LinuxSecrets.StateDirectory,"download-history");
    private sealed record Entry(string Url, long Length, long LastWriteUtc);
    private string Key(string path) => Path.Combine(directory, Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path)))) + ".bin");

    public string? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            var key = Key(path);
            if (!file.Exists || !File.Exists(key)) return null;
            var entry = JsonSerializer.Deserialize<Entry>(LinuxSecrets.Unprotect(File.ReadAllBytes(key)));
            return entry != null && entry.Length == file.Length && entry.LastWriteUtc == file.LastWriteTimeUtc.Ticks ? entry.Url : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException or ArgumentException or System.ComponentModel.Win32Exception or PlatformNotSupportedException) { return null; }
    }
    public bool Save(string path, string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        string? tmp = null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0) return false;
            LinuxSecrets.PrivateDirectory(directory);
            var key = Key(path);
            tmp = key + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var payload = JsonSerializer.SerializeToUtf8Bytes(new Entry(url, file.Length, file.LastWriteTimeUtc.Ticks));
            using(var f=new FileStream(tmp,new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None,UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite})){f.Write(LinuxSecrets.Protect(payload));f.Flush(true);}
            File.Move(tmp, key, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException or System.ComponentModel.Win32Exception or PlatformNotSupportedException) { return false; }
        finally { if (tmp != null) { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
    }
    public void Forget(string path)
    {
        try { File.Delete(Key(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
    }
}
