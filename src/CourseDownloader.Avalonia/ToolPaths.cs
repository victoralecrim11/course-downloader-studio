namespace CourseDownloader.AvaloniaDesktop;
internal static class ToolPaths
{
    internal static string Resolve(string? configured,string name)
    {
        var executable=OperatingSystem.IsWindows()?name+".exe":name;
        if(!string.IsNullOrWhiteSpace(configured))
        {
            var path=configured.Trim();
            if(!Path.IsPathFullyQualified(path)||!File.Exists(path))throw new IOException("Motor não encontrado.");
            return Path.GetFullPath(path);
        }
        foreach(var folder in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))
        {
            if(!Path.IsPathFullyQualified(folder))continue;
            var candidate=Path.Combine(folder,executable);
            if(File.Exists(candidate))return candidate;
        }
        throw new IOException("Motor não encontrado: "+executable);
    }
}
