using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Pocket;

// Intentionally independent of CommunityServer, visits, the game link and companion saves.
internal sealed class Usage : IDisposable {
    internal static Usage Open(string profile)=>new(profile,new Uri("https://15bfqxei6q.apps.bot-hosting.cloud/"));

    sealed record State(bool? Enabled,string? Server,string? Day,string? Stamp=null);
    readonly string path;
    readonly Uri target;
    readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        Timeout=TimeSpan.FromSeconds(10)
    };
    State state=new(true,null,null);
    bool busy,closed;
    double next=30,backoff=60;
    CancellationTokenSource? sending;
    internal bool Enabled=>state.Enabled==true;
    internal bool NeedsNotice=>Enabled&&state.Server!=target.AbsoluteUri;
    internal string Host=>target.Host;
    internal Usage(string profile,Uri origin){
        if(origin.Scheme!=Uri.UriSchemeHttps&&!(origin.IsLoopback&&origin.Scheme==Uri.UriSchemeHttp))
            throw new ArgumentException("Usage requires HTTPS.");
        target=new Uri(origin,"/v1/activations");
        path=Path.Combine(Path.GetDirectoryName(profile)!,"usage.json");
        try{
            state=JsonSerializer.Deserialize<State>(File.ReadAllBytes(path))??new(false,null,null);
        }catch(FileNotFoundException){}
        catch(DirectoryNotFoundException){}
        catch(Exception ex)when(ex is JsonException or IOException or UnauthorizedAccessException){
            state=new(false,null,null);
        }
    }
    bool Store(State value){
        state=value;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(value));
            File.Move(temp,path,true);
            return true;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){return false;}
        finally{try{File.Delete(temp);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}}
    }
    internal bool SetEnabled(bool on){
        if(!on)sending?.Cancel();
        return Store(state with {Enabled=on,Server=target.AbsoluteUri,Day=state.Server==target.AbsoluteUri?state.Day:null});
    }
    internal void Repaired()=>Store(state with {Day=null});
    // Called on the UI dispatcher. Use monotonic time for retries and UTC only for the day boundary.
    internal async Task Poll(Installation? id,double elapsed,DateTime? utc=null){
        if(closed||!Enabled||busy||id==null||elapsed<next)return;
        next=elapsed+30;
        string today=(utc??DateTime.UtcNow).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        // If the ID file was replaced today, the new install still needs its first report.
        string stamp=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(id.Value.ToByteArray()));
        if(state.Server==target.AbsoluteUri&&state.Day==today&&state.Stamp==stamp)return;
        busy=true;
        using var cancel=new CancellationTokenSource();
        sending=cancel;
        bool ok=false;
        try{
            using var request=new HttpRequestMessage(HttpMethod.Post,target){
                Content=JsonContent.Create(new {id=id.Id,version=Updates.Current})
            };
            using var result=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel.Token);
            ok=result.StatusCode==HttpStatusCode.NoContent;
        }catch(Exception ex)when(ex is HttpRequestException or OperationCanceledException or ObjectDisposedException or IOException){}
        finally{busy=false;sending=null;}
        if(closed||!Enabled||cancel.IsCancellationRequested)return;
        if(ok){
            Store(new(true,target.AbsoluteUri,today,stamp));
            backoff=60;
        }else{
            next=elapsed+backoff;
            backoff=Math.Min(3600,backoff*2);
        }
    }
    public void Dispose(){closed=true;sending?.Cancel();client.Dispose();}
}
