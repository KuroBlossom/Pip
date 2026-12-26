using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Pocket;

// Nothing from the release notes is displayed as markup, a path, a command or a URL.
sealed record Release(Version Version,long Size,string Hash,string Signature);
static class Updates {
    internal static readonly bool LocalBuild=typeof(Updates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.EndsWith("-local",StringComparison.Ordinal)==true;
    internal static readonly Version Running=typeof(Updates).Assembly.GetName().Version!;
    internal static string Current=>LocalBuild?typeof(Updates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion:Running.ToString(3);
    internal const string Key="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEPV3oBWx3f1aXQ37v4wsSLkA3vBSTPYOOPOFGVdQj3QdjykTNkx83O6uvDokyQDCc4IjJPaIsq79Zc9UglmP65w==";
    internal const string Asset="Pip-win-x64.zip";
    internal const string Home="https://github.com/KuroBlossom/Pip";
    const string Latest="https://api.github.com/repos/KuroBlossom/Pip/releases/latest";
    const int MaxZip=128*1024*1024,MaxExe=192*1024*1024;
    internal static byte[] Payload(Release r)=>Encoding.ASCII.GetBytes(
        FormattableString.Invariant($"Pip/Windows-x64/v1\n{r.Version}\n{r.Size}\n{r.Hash}"));
    static void Authenticate(Release r,string key){
        if(r.Size is <=0 or >MaxZip||!Regex.IsMatch(r.Hash,@"\A[0-9a-f]{64}\z"))throw new InvalidDataException();
        using var signer=ECDsa.Create();
        signer.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key),out _);
        if(!signer.VerifyData(Payload(r),Convert.FromBase64String(r.Signature),HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation))throw new CryptographicException();
    }
    internal static Release? Parse(byte[] json,Version current,string key){
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=24});
        var root=doc.RootElement;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())return null;
        string tag=root.GetProperty("tag_name").GetString()??"";
        if(tag=="v0.5")return null;
        if(!Regex.IsMatch(tag,@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z")||
           !Version.TryParse(tag[1..],out var version)||"v"+version!=tag)throw new InvalidDataException();
        if(version<=current)return null;
        var markers=Regex.Matches(root.GetProperty("body").GetString()??"",
            @"<!-- pip-update-v1 ([0-9a-f]{64}) ([A-Za-z0-9+/]{86}==) -->",RegexOptions.CultureInvariant);
        if(markers.Count!=1)throw new InvalidDataException();
        Release? result=null;
        foreach(var asset in root.GetProperty("assets").EnumerateArray()){
            if(asset.GetProperty("name").GetString()!=Asset)continue;
            if(result!=null||asset.GetProperty("state").GetString()!="uploaded")throw new InvalidDataException();
            var r=new Release(version,asset.GetProperty("size").GetInt64(),markers[0].Groups[1].Value,markers[0].Groups[2].Value);
            Authenticate(r,key);
            result=r;
        }
        return result??throw new InvalidDataException();
    }
    internal static bool Allowed(Uri u)=>u.Scheme==Uri.UriSchemeHttps&&u.IsDefaultPort&&u.UserInfo.Length==0&&
        u.IdnHost is "api.github.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
    static async Task Receive(Uri url,Stream output,long cap,IProgress<int>? progress,CancellationToken ct){
        using var client=new HttpClient(new SocketsHttpHandler{
            AllowAutoRedirect=false,UseCookies=false,ConnectTimeout=TimeSpan.FromSeconds(8),
            MaxResponseHeadersLength=64,SslOptions={CertificateRevocationCheckMode=System.Security.Cryptography.X509Certificates.X509RevocationMode.Online}
        });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Pip-Windows/"+Current);
        for(int i=0;i<=3;i++){
            if(!Allowed(url))throw new InvalidDataException();
            using var res=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)res.StatusCode is 301 or 302 or 303 or 307 or 308){
                if(res.Headers.Location is not Uri location)throw new InvalidDataException();
                url=new Uri(url,location);continue;
            }
            if((int)res.StatusCode!=200)throw new HttpRequestException();
            if(res.Content.Headers.ContentLength>cap)throw new InvalidDataException();
            await using var src=await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            byte[] buf=new byte[81920];long total=0;int last=-1;
            while(true){
                int count=await src.ReadAsync(buf,ct).ConfigureAwait(false);if(count==0)break;
                total+=count;if(total>cap)throw new InvalidDataException();
                await output.WriteAsync(buf.AsMemory(0,count),ct).ConfigureAwait(false);
                int pct=(int)(total*100/cap);
                if(last!=pct){last=pct;progress?.Report(pct);}
            }
            return;
        }
        throw new InvalidDataException();
    }
    internal static async Task<Release?> Check(CancellationToken ct){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(18));
        using var bytes=new MemoryStream();
        await Receive(new Uri(Latest),bytes,512*1024,null,timeout.Token).ConfigureAwait(false);
        return Parse(bytes.ToArray(),Running,Key);
    }
    internal static async Task Download(Release r,IProgress<int> progress,CancellationToken ct){
        if(r.Version<=Running)throw new InvalidDataException();
        Authenticate(r,Key);
        string exe=Environment.ProcessPath??throw new IOException();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        string tmp=Path.Combine(Path.GetTempPath(),"pip-"+Guid.NewGuid().ToString("N")+".tmp");
        using var zip=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,FileOptions.DeleteOnClose|FileOptions.Asynchronous);
        await Receive(new Uri($"{Home}/releases/download/v{r.Version}/{Asset}"),zip,r.Size,progress,timeout.Token).ConfigureAwait(false);
        Install(zip,r,exe,Running,Key,timeout.Token);
    }
    // Only one fixed entry is read. No archive paths are ever extracted to disk.
    internal static void Install(Stream zip,Release r,string exe,Version current,string key,CancellationToken ct){
        if(r.Version<=current||zip.Length!=r.Size||Path.GetFileName(exe)!="Pip.exe")throw new InvalidDataException();
        Authenticate(r,key);zip.Position=0;
        if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(zip),Convert.FromHexString(r.Hash)))throw new CryptographicException();
        ct.ThrowIfCancellationRequested();zip.Position=0;
        using var archive=new ZipArchive(zip,ZipArchiveMode.Read,true);
        ZipArchiveEntry? binary=null;
        foreach(var item in archive.Entries){
            if(item.FullName!="Pip-win-x64/Pip.exe")continue;
            if(binary!=null||item.Length is <=0 or >MaxExe)throw new InvalidDataException();
            binary=item;
        }
        if(binary==null)throw new InvalidDataException();
        if((File.GetAttributes(exe)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        string stage=exe+"."+Guid.NewGuid().ToString("N")+".partial";
        string previous=exe+".previous";
        bool created=false;
        try{
            using(var next=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;
                using var source=binary.Open();var buf=new byte[81920];
                int count;while((count=source.Read(buf))>0){
                    ct.ThrowIfCancellationRequested();
                    if(next.Length+count>binary.Length)throw new InvalidDataException();
                    next.Write(buf,0,count);
                }
                if(next.Length!=binary.Length)throw new InvalidDataException();
                next.Flush(true);
            }
            using var locked=new FileStream(stage,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            using(var original=binary.Open())
                if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(locked),SHA256.HashData(original)))throw new CryptographicException();
            var info=FileVersionInfo.GetVersionInfo(stage);
            if(info.ProductName!="Pip"||info.FileVersion!=r.Version+".0")throw new InvalidDataException();
            ct.ThrowIfCancellationRequested();
            // Retain a rollback copy next to the app, never in the profile directory.
            if(File.Exists(previous))previous=exe+"."+Guid.NewGuid().ToString("N")+".previous";
            File.Move(exe,previous);
            try{File.Move(stage,exe);created=false;}
            catch{File.Move(previous,exe);throw;}
        }finally{if(created)try{File.Delete(stage);}catch(IOException){}}
    }
}
