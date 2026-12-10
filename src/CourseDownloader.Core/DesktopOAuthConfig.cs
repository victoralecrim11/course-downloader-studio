using System.Reflection;
using System.Text.Json;

namespace CourseDownloader.Core;

// Only native desktop OAuth configuration, never web/server credentials or access tokens.
public sealed record DesktopOAuthConfig(string ClientId,string ClientSecret)
{
    public static DesktopOAuthConfig Parse(Stream stream)
    {
        using var doc=JsonDocument.Parse(stream);
        if(!doc.RootElement.TryGetProperty("installed",out var installed))
            throw new FormatException("Use credenciais OAuth do tipo aplicativo para computador.");
        var id=installed.GetProperty("client_id").GetString();
        var secret=installed.GetProperty("client_secret").GetString();
        if(string.IsNullOrWhiteSpace(id)||!id.EndsWith(".apps.googleusercontent.com",StringComparison.Ordinal)
           ||string.IsNullOrWhiteSpace(secret)||id.Any(char.IsWhiteSpace)||secret.Any(char.IsWhiteSpace))
            throw new FormatException("Configuração OAuth desktop inválida.");
        return new(id,secret);
    }
    public static DesktopOAuthConfig? Bundled(Assembly assembly)
    {
        using var stream=assembly.GetManifestResourceStream("CourseStudio.OAuth.Desktop.json");
        return stream==null?null:Parse(stream);
    }
}
