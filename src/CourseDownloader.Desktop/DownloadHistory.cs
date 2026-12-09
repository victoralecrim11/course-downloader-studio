using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CourseDownloader.Desktop;

// Only records successful downloads made by this application. URLs may contain
// temporary credentials; protect them for the current Windows user, never log them.
internal sealed class DownloadHistory(string? storage = null)
{
    private readonly string directory = storage ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CourseDownloaderStudio", "download-history");
    private sealed record Entry(string Url, long Length, long LastWriteUtc);
    private string Key(string path) => Path.Combine(directory, Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant()))) + ".bin");

    public string? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            var key = Key(path);
            if (!file.Exists || !File.Exists(key)) return null;
            var entry = JsonSerializer.Deserialize<Entry>(ProtectedData.Unprotect(File.ReadAllBytes(key), null, DataProtectionScope.CurrentUser));
            return entry != null && entry.Length == file.Length && entry.LastWriteUtc == file.LastWriteTimeUtc.Ticks ? entry.Url : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException or ArgumentException) { return null; }
    }
    public bool Save(string path, string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        string? tmp = null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0) return false;
            Directory.CreateDirectory(directory);
            var key = Key(path);
            tmp = key + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var payload = JsonSerializer.SerializeToUtf8Bytes(new Entry(url, file.Length, file.LastWriteTimeUtc.Ticks));
            File.WriteAllBytes(tmp, ProtectedData.Protect(payload, null, DataProtectionScope.CurrentUser));
            File.Move(tmp, key, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException) { return false; }
        finally { if (tmp != null) { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
    }
    public void Forget(string path)
    {
        try { File.Delete(Key(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
    }
}
