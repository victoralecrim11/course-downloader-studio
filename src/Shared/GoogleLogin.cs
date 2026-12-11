using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;

namespace CourseDownloader.Shared;

// Keep the SDK's loopback receiver, state verification and PKCE unchanged.
internal static class GoogleLogin
{
    internal static readonly string[] Browsers=["Navegador padrão","Google Chrome","Microsoft Edge","Firefox"];
    internal static string Prompt(bool renew)=>renew?"select_account consent":"select_account";
    internal static TimeSpan Timeout=>TimeSpan.FromMinutes(15);
    internal static bool IsGoogleAuthorizationUrl(string url)=>
        Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme==Uri.UriSchemeHttps&&
        uri.Host=="accounts.google.com"&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo);
    internal static string? FindBrowser(int index)
    {
        if(index==0)return null;
        string[] candidates;
        if(OperatingSystem.IsWindows())
        {
            var relative=index switch {1=>@"Google\Chrome\Application\chrome.exe",2=>@"Microsoft\Edge\Application\msedge.exe",3=>@"Mozilla Firefox\firefox.exe",_=>throw new BrowserLaunchException()};
            candidates=new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}
                .Where(p=>Path.IsPathFullyQualified(p)).Select(p=>Path.Combine(p,relative)).ToArray();
        }
        else candidates=index switch {
            1=>["/usr/bin/google-chrome-stable","/usr/bin/google-chrome","/opt/google/chrome/google-chrome"],
            2=>["/usr/bin/microsoft-edge-stable","/usr/bin/microsoft-edge"],
            3=>["/usr/bin/firefox","/usr/bin/firefox-esr"],
            _=>throw new BrowserLaunchException()};
        return candidates.FirstOrDefault(File.Exists)??throw new BrowserLaunchException();
    }
    internal static string Explain(Exception ex)=>ex switch
    {
        BrowserLaunchException=>"Não foi possível abrir o navegador escolhido. Selecione o navegador padrão ou um navegador instalado.",
        TokenResponseException t when t.Error?.Error=="access_denied"=>"Autorização recusada no Google. Confira a conta e conclua a verificação de identidade no navegador.",
        TokenResponseException t when t.Error?.Error=="invalid_grant"=>"Autorização expirada ou revogada. Use Renovar permissões e confirme a identidade no Google.",
        TokenResponseException t when t.Error?.Error is "invalid_client" or "unauthorized_client"=>"Cliente OAuth inválido ou não autorizado. Confira o cliente Desktop e os usuários de teste no Google Cloud.",
        TokenResponseException=>"O Google não concluiu a autorização. Confira a conta, permissões e mensagens no navegador.",
        System.Net.Http.HttpRequestException=>"Não foi possível comunicar com o Google. Confira a conexão e tente novamente.",
        _=>"Não foi possível conectar ou salvar a sessão. Confira o navegador, a conta, o cliente OAuth e o armazenamento protegido."
    };
    internal static void VerifyPolicy()
    {
        if(Prompt(false)!="select_account"||Prompt(true)!="select_account consent"||Timeout.TotalMinutes!=15||
            FindBrowser(0)!=null||!IsGoogleAuthorizationUrl("https://accounts.google.com/o/oauth2/v2/auth")||
            IsGoogleAuthorizationUrl("https://accounts.google.com.example.org/o/oauth2/v2/auth")||
            IsGoogleAuthorizationUrl("http://accounts.google.com/o/oauth2/v2/auth"))
            throw new InvalidOperationException("Google login policy regression.");
    }
}
internal sealed class BrowserLaunchException : Exception { }
internal sealed class StudioCodeReceiver(string? executable) : LocalServerCodeReceiver
{
    protected override bool OpenBrowser(string url)
    {
        if(!GoogleLogin.IsGoogleAuthorizationUrl(url))throw new BrowserLaunchException();
        try
        {
            if(executable==null)
            {
                if(!base.OpenBrowser(url))throw new BrowserLaunchException();
                return true;
            }
            var info=new ProcessStartInfo(executable){UseShellExecute=false};
            info.ArgumentList.Add(url);
            using var process=Process.Start(info);
            return process!=null?true:throw new BrowserLaunchException();
        }
        catch{throw new BrowserLaunchException();}
    }
}
