namespace CourseDownloader.Core;

public static class DownloadWorkspace
{
    private static readonly object Gate = new();
    public static string Create(string directory, Lesson lesson)
    {
        lock (Gate)
        {
            var parent = Path.Combine(directory, ".incompletos");
            var work = Path.Combine(parent, CourseManifest.FileStem(lesson));
            CheckDirectory(parent);
            CheckDirectory(work);
            Directory.CreateDirectory(work);
            return work;
        }
    }

    // Called only after the final MP4 was moved successfully out of the workspace.
    public static void Complete(string directory, Lesson lesson)
    {
        lock (Gate)
        {
            var parent = Path.Combine(directory, ".incompletos");
            var work = Path.Combine(parent, CourseManifest.FileStem(lesson));
            try
            {
                CheckDirectory(parent);
                CheckDirectory(work);
                if (Directory.Exists(work) && !ContainsLink(work))
                    Directory.Delete(work, recursive: true);
                RemoveEmpty(parent);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A cleanup failure must not turn an already completed download into a failure.
                System.Diagnostics.Trace.WriteLine("Temporary workspace cleanup incomplete: " + ex.GetType().Name);
            }
        }
    }

    // Safe after a queue finishes, or when all requested files already exist.
    // Do not delete abandoned fragments: they may be needed by a retry.
    public static bool Prune(string directory)
    {
        lock (Gate)
        {
            var parent = Path.Combine(directory, ".incompletos");
            try
            {
                CheckDirectory(parent);
                if (!Directory.Exists(parent)) return true;
                foreach (var child in Directory.EnumerateDirectories(parent).ToArray())
                    PruneEmptyTree(child);
                RemoveEmpty(parent);
                return !Directory.Exists(parent);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    private static void PruneEmptyTree(string path)
    {
        if (IsLink(path)) return;
        foreach (var child in Directory.EnumerateDirectories(path).ToArray()) PruneEmptyTree(child);
        RemoveEmpty(path);
    }
    private static void RemoveEmpty(string path)
    {
        if (Directory.Exists(path) && !IsLink(path) && !Directory.EnumerateFileSystemEntries(path).Any())
            Directory.Delete(path, recursive: false);
    }
    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    private static void CheckDirectory(string path)
    {
        if (Directory.Exists(path) && IsLink(path)) throw new IOException("Temporary folder is a filesystem link.");
    }
    private static bool ContainsLink(string path)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(path))
        {
            var attrs = File.GetAttributes(entry);
            if ((attrs & FileAttributes.ReparsePoint) != 0) return true;
            if ((attrs & FileAttributes.Directory) != 0 && ContainsLink(entry)) return true;
        }
        return false;
    }
}
