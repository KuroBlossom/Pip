using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PipCommunity;

namespace Pocket;

// Check-ins use only a retry token and catalog ID. Registration has its own
// request body and explicit action in Installation.cs.
internal sealed partial class CommunityClient : IAsyncDisposable {
    static readonly Uri DefaultServer=new("http://127.0.0.1:38471/");
    static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){
        DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
    readonly HttpClient http=new(new HttpClientHandler{
        AllowAutoRedirect=false,UseCookies=false,UseProxy=false
    }){Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=65536};
    const int Lifetime=1800;
    readonly Uri? configured;
    readonly string? file;
    sealed record OptIn(string Host,bool Notices);
    // Independent random retry IDs per place. Nothing about visits goes in the save.
    readonly Dictionary<string,(string Token,long At)> submitted=new();
    public bool Notices {get;private set;}
    public bool Enabled {get;private set;}
    public string Host=>Local?"This PC only":configured!.GetLeftPart(UriPartial.Authority);
    public bool Local=>configured==null||configured.Host=="127.0.0.1";
    public string? Problem {get;private set;}
    public bool Busy {get;private set;}
    public Snapshot? Board {get;private set;}
    public long Received {get;private set;}
    public long Age=>Math.Max(0,(Environment.TickCount64-Received)/1000);
    public bool Current=>Board!=null&&Problem==null&&Age<75;
    public bool Recent(string id)=>submitted.TryGetValue(id,out var item)&&
        Environment.TickCount64-item.At<Lifetime*1000L;
    public void Prune(){
        foreach(var id in submitted.Keys.Where(x=>!Recent(x)).ToArray())submitted.Remove(id);
        if(Board!=null&&Age>=Lifetime)Board=null;
    }
    public bool BadConfig {get;private set;}
    public static CommunityClient Open(bool test){
        if(test)return new();
        string config=Path.Combine(AppContext.BaseDirectory,"CommunityServer.txt");
        try{
            string[] settings=File.Exists(config)?File.ReadAllLines(config):Array.Empty<string>();
            Uri? server=settings.Length>0?ParseServer(settings[0].Trim()):null;
            var client=new CommunityClient(server,Path.Combine(Path.GetDirectoryName(Profile.FileName)!,"community.bin"));
            if(server!=null&&!client.Local){
                string code=settings.Length>1?settings[1].Trim():"";
                if(!System.Text.RegularExpressions.Regex.IsMatch(code,@"\A[A-Za-z0-9_-]{32,128}\z"))throw new InvalidDataException();
                client.http.DefaultRequestHeaders.Authorization=new("Bearer",code);
            }
            return client;
        }catch(Exception){return new(){BadConfig=true,Problem="Check CommunityServer.txt and restart Pip."};}
    }
    internal static Uri ParseServer(string host){
        if(!Uri.TryCreate(host,UriKind.Absolute,out var uri)||uri.UserInfo!=""||uri.Query!=""||
           uri.Fragment!=""||uri.AbsolutePath!="/"||uri.Host==""||
           !(uri.Scheme=="https"||(uri.Scheme=="http"&&uri.Host=="127.0.0.1")))
            throw new InvalidDataException();
        return uri;
    }
    internal CommunityClient(Uri? server=null,string? file=null){
        configured=server;this.file=file;
        http.BaseAddress=server??DefaultServer;
        if(file==null||!File.Exists(file))return;
        try{
            var pref=JsonSerializer.Deserialize<OptIn>(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser));
            if(pref?.Host!=Host)return;
            Enabled=true;Notices=pref.Notices;
        }catch{Problem="Couldn’t read Community preferences. Enable it again to reset them.";}
    }
    void Save(){
        if(file==null)return;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if(!Enabled){File.Delete(file);File.Delete(file+".new");return;}
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new OptIn(Host,Notices));
        File.WriteAllBytes(file+".new",ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
        File.Move(file+".new",file,true);
    }
    public void Enable(){
        if(BadConfig)return;
        Enabled=true;
        try{Save();}catch{Enabled=false;Problem="Couldn’t save Community settings.";}
    }
    public void SetNotices(bool on){
        if(!Enabled)return;
        bool prior=Notices;
        Notices=on;
        try{Save();}catch{Notices=prior;Problem="Couldn’t save arrival alerts.";}
    }
    public bool Disable(){
        if(Busy)return false;
        Enabled=Notices=false;Board=null;submitted.Clear();Problem=null;
        try{Save();return true;}catch{Enabled=true;Problem="Couldn’t remove Community settings.";return false;}
    }
    public async Task<bool> Sync(Place? choice=null){
        if(!Enabled||Busy||BadConfig)return false;
        if(choice!=null&&!Place.All.ContainsKey(choice.Id))return false;
        Busy=true;
        try{
            Prune();
            if(choice!=null&&!Recent(choice.Id))
                submitted[choice.Id]=(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),Environment.TickCount64);
            using var response=choice==null?await http.GetAsync("v1/activity"):
                await http.PostAsJsonAsync("v1/checkin",new VisitRequest(submitted[choice.Id].Token,choice.Id),Json);
            if(response.StatusCode==System.Net.HttpStatusCode.Unauthorized){
                Problem="Check the private access code in CommunityServer.txt and restart Pip.";return false;
            }
            response.EnsureSuccessStatusCode();
            var snapshot=await response.Content.ReadFromJsonAsync<Snapshot>(Json);
            if(snapshot==null||snapshot.Rows==null||snapshot.History==null||snapshot.Days==null||snapshot.Days.Length>31||
                snapshot.History.Length>Place.All.Count||snapshot.History.Any(h=>h==null||!Place.All.ContainsKey(h.Place)||h.Day<0||h.Day>h.Week||h.Week>h.Month||h.Month>h.Total)||
                snapshot.History.DistinctBy(h=>h.Place).Count()!=snapshot.History.Length||
                snapshot.Days.Any(d=>d==null||d.Visits<0||!DateOnly.TryParseExact(d.Date,"yyyy-MM-dd",out _))||snapshot.Rows.Length>Place.All.Count||
                snapshot.Now<1||snapshot.Now>253402300799L||
                snapshot.Rows.Any(r=>r==null||r.Place==null||!Place.All.ContainsKey(r.Place)||
                    r.Visits is <1 or >20000||r.Last5<0||r.Last5>r.Last15||r.Last15>r.Visits||
                    r.Latest>snapshot.Now||r.Latest<snapshot.Now-1860)||
                snapshot.Rows.DistinctBy(r=>r.Place).Count()!=snapshot.Rows.Length||
                (choice!=null&&!snapshot.Rows.Any(x=>x.Place==choice.Id)))
                throw new InvalidDataException();
            Board=snapshot;Problem=null;Received=Environment.TickCount64;
            return true;
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            Problem=Local?"Start the local Community server, then refresh.":choice==null?"Activity unavailable. Try refreshing.":"Couldn’t confirm that change. Refresh to check.";
            return false;
        }finally{Busy=false;}
    }
    public ValueTask DisposeAsync(){http.Dispose();return ValueTask.CompletedTask;}
}
