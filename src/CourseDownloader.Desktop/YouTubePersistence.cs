using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;
using CourseDownloader.Core;

namespace CourseDownloader.Desktop;

internal sealed class ProtectedStudioStore(string directory)
{
    internal static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CourseDownloaderStudio", "youtube");
    internal T? Read<T>(string name) where T : class
    {
        var path = Path.Combine(directory,name);
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<T>(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))
            ?? throw new InvalidDataException("Estado local inválido.");
    }
    internal void Save<T>(string name,T value)
    {
        Directory.CreateDirectory(directory);
        var path=Path.Combine(directory,name);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            var bytes=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(value),null,DataProtectionScope.CurrentUser);
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {file.Write(bytes);file.Flush(true);}
            File.Move(temp,path,true);
        }
        finally { if(File.Exists(temp))File.Delete(temp); }
    }
    internal void Delete(string name){var path=Path.Combine(directory,name);if(File.Exists(path))File.Delete(path);}
    internal static string QueueName(string channel)=>"queue-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(channel)))+".bin";
}
internal sealed record SavedOAuth(string ClientId,string ClientSecret,string ChannelId,string TokenJson);
internal sealed class ProtectedOAuthStore(ProtectedStudioStore disk,ClientSecrets secrets) : IDataStore
{
    internal const string User="current-session";
    private const string FileName="oauth.bin";
    private readonly object gate=new();
    private string? json;
    private string? channel;
    internal static SavedOAuth? Load(ProtectedStudioStore disk)=>disk.Read<SavedOAuth>(FileName);
    internal static void Forget(ProtectedStudioStore disk)=>disk.Delete(FileName);
    internal void Activate(string channelId,TokenResponse token)
    {
        lock(gate)
        {
            json=Newtonsoft.Json.JsonConvert.SerializeObject(token);
            channel=channelId;
            Persist();
        }
    }
    internal void Deactivate(){lock(gate){channel=null;json=null;}}
    private void Persist()
    {
        if(channel!=null&&json!=null)disk.Save(FileName,new SavedOAuth(secrets.ClientId,secrets.ClientSecret,channel,json));
    }
    public Task StoreAsync<T>(string key,T value)
    {
        lock(gate)
        {
            if(key!=User||value is not TokenResponse)throw new InvalidOperationException("Tipo de credencial inesperado.");
            json=Newtonsoft.Json.JsonConvert.SerializeObject(value);Persist();
        }
        return Task.CompletedTask;
    }
    public Task<T> GetAsync<T>(string key)
    {
        lock(gate)return Task.FromResult(key==User&&json!=null?Newtonsoft.Json.JsonConvert.DeserializeObject<T>(json)!:default!);
    }
    public Task DeleteAsync<T>(string key)
    {
        lock(gate){if(key==User){if(channel!=null)Forget(disk);json=null;}}
        return Task.CompletedTask;
    }
    public Task ClearAsync()=>DeleteAsync<TokenResponse>(User);
}
internal sealed record SavedUpload(int Order,string Title,string Module,string Path,bool Selected,string? VideoId,string? ChannelId,
    string? PlaylistId,bool PlaylistPending,string PlaylistIssue,UploadState State,string Detail,long Length,long LastWriteUtc,
    string? PlaylistKey,string? PlaylistTitle,string? PlaylistPrivacy);
internal sealed record SavedQueue(List<SavedUpload> Rows,Dictionary<string,string> Playlists,DateTimeOffset? BlockedUntil,
    int Privacy,int Mode,string Name,int Audience,bool LongVideos,string? ExistingPlaylistId=null);
