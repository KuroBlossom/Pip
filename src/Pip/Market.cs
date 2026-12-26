using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Pocket;

sealed record Good(int Id,string Name,string Code,bool Illegal){
    public string Label=>Code is "RMC" or "CMAT"?Code:Name;
}
sealed record Port(int Id,string Name,string System,int Orbit,string Area,string City,bool Nqa,bool CityTrade);
sealed record Quote(Port Port,Good Good,decimal Price,int Demand,DateTimeOffset Updated);
readonly record struct Origin(string System,int Orbit,string Label);
readonly record struct LocalFix(string System,string Labels);

static class TradeText {
    public static string Key(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("’","").Replace("'",""),"[^a-z0-9]+"," ").Trim();
    public static string Money(decimal amount)=>amount.ToString("#,0.##",CultureInfo.InvariantCulture);
    public static string Age(TimeSpan elapsed)=>elapsed.TotalMinutes<1?"just now":elapsed.TotalHours<1?$"{(int)elapsed.TotalMinutes}m":
        elapsed.TotalDays<1?$"{(int)elapsed.TotalHours}h":$"{(int)elapsed.TotalDays}d";
}

// No query builder. The only requests the feed can make are these public, fixed URLs.
// No game, conversation, voice or profile state ever reaches this class.
sealed class MarketSource:IDisposable {
    internal static readonly string[] Resources={"commodities_prices_all","commodities","terminals","orbits",
        "orbits_distances?id_star_system_origin=55","orbits_distances?id_star_system_origin=64","orbits_distances?id_star_system_origin=68"};
    readonly HttpClient http=new(new SocketsHttpHandler {
        UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate,
        ConnectTimeout=TimeSpan.FromSeconds(8),MaxResponseHeadersLength=48
    }){Timeout=TimeSpan.FromSeconds(22),MaxResponseContentBufferSize=8*1024*1024};
    readonly CancellationTokenSource stop=new();
    public Market? Current {get;private set;}
    public bool Offline {get;private set;}
    DateTimeOffset tried=DateTimeOffset.MinValue;
    Task<Market?>? pending;
    public Task<Market?> Load(bool refresh=false){
        if(pending is {IsCompleted:false})return pending;
        var now=DateTimeOffset.UtcNow;
        if(now-tried<TimeSpan.FromSeconds(45)||(!refresh&&!Offline&&Current!=null&&now-Current.Fetched<TimeSpan.FromMinutes(30)))
            return Task.FromResult(Current);
        tried=now;
        return pending=Fetch(stop.Token);
    }
    async Task<Market?> Fetch(CancellationToken token){
        try{
            var results=await Task.WhenAll(Resources.Select(async path=>{
                using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.uexcorp.uk/2.0/"+path);
                req.Headers.UserAgent.ParseAdd("Pip-Trade/0.6");
                using var response=await http.SendAsync(req,token).ConfigureAwait(false);
                if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException("UEX unavailable");
                return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            }));
            var snapshot=await Task.Run(()=>Market.Parse(results,DateTimeOffset.UtcNow),token);
            token.ThrowIfCancellationRequested();
            Current=snapshot;Offline=false;
        }catch(Exception ex) when(ex is not OutOfMemoryException){Offline=true;}
        return Current;
    }
    public void Dispose(){stop.Cancel();http.Dispose();stop.Dispose();}
}

sealed class Market {
    public DateTimeOffset Fetched {get;}
    public readonly Dictionary<string,Good> Goods=new();
    public readonly List<Port> Ports=new();
    public readonly Dictionary<int,Dictionary<int,Quote>> Buyers=new();
    readonly Dictionary<(int,int),double> distances=new();
    readonly Dictionary<string,Origin> positions=new();
    readonly HashSet<string> ambiguous=new();
    public Market(DateTimeOffset fetched)=>Fetched=fetched;
    static int I(JsonElement row,string key)=>row.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.Number&&x.TryGetInt32(out int n)?n:0;
    static string S(JsonElement row,string key){
        if(!row.TryGetProperty(key,out var x)||x.ValueKind!=JsonValueKind.String)return "";
        var s=x.GetString()!.Trim();
        return s.Length<=110&&!s.Any(char.IsControl)?s:"";
    }
    static decimal N(JsonElement row,string key){
        if(!row.TryGetProperty(key,out var x))return 0;
        return decimal.TryParse(x.ToString(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)?n:0;
    }
    static void Rows(byte[] bytes,Action<JsonElement> read){
        using var d=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=14});
        var root=d.RootElement;
        if(S(root,"status")!="ok"||!root.TryGetProperty("data",out var rows)||rows.ValueKind!=JsonValueKind.Array||
            rows.GetArrayLength() is <1 or >35000)throw new InvalidDataException("Incomplete public market feed.");
        foreach(var row in rows.EnumerateArray())read(row);
    }
    void Location(string alias,Origin pos){
        string key=TradeText.Key(alias);
        if(key.Length<3||pos.Orbit<=0||ambiguous.Contains(key)||key is "pyro" or "stanton" or "nyx")return;
        if(positions.TryGetValue(key,out var old)&&old.Orbit!=pos.Orbit){
            ambiguous.Add(key);positions.Remove(key);return;
        }
        positions[key]=pos;
    }
    public static Market Parse(byte[][] feeds,DateTimeOffset now){
        var m=new Market(now);
        Dictionary<int,Good> goods=new();Dictionary<int,Port> ports=new();
        Rows(feeds[1],r=>{
            if(I(r,"is_available_live")!=1)return;
            var good=new Good(I(r,"id"),S(r,"name"),S(r,"code"),I(r,"is_illegal")==1);
            if(good.Id<=0||good.Name.Length==0)return;
            goods[good.Id]=good;
            string name=TradeText.Key(good.Name);
            m.Goods[name]=good;
            if(name.EndsWith(" raw"))m.Goods["raw "+name[..^4]]=good;
            if(name.EndsWith(" ore"))m.Goods["raw "+name[..^4]]=good;
            if(good.Code.Length>=3&&good.Code is not ("GAS" or "ICE" or "BUY" or "ORE" or "ONE" or "HAD" or "ALL" or "ANY" or "RAW" or "NEW" or "GET"))
                m.Goods.TryAdd(TradeText.Key(good.Code),good);
        });
        foreach(var (alias,key) in new[]{("recycled materials","rmc"),("recycled material composites","rmc"),("reclaimed material composite","rmc"),("r m c","rmc"),
            ("c mats","cmat"),("cmats","cmat"),("c mat","cmat"),("construction mats","cmat"),("quantanium","quantainium"),("aluminium","aluminum"),
            ("med supplies","medical supplies"),("weevil eggs","gasping weevil eggs")})
            if(m.Goods.TryGetValue(key,out var g))m.Goods[alias]=g;
        Rows(feeds[3],r=>{
            string system=S(r,"star_system_name"),name=S(r,"name");
            if(system is "Stanton" or "Pyro" or "Nyx")m.Location(name,new(system,I(r,"id"),name));
        });
        Rows(feeds[2],r=>{
            if(I(r,"is_available_live")!=1||I(r,"is_player_owned")==1)return;
            string city=S(r,"city_name"),system=S(r,"star_system_name"),area=S(r,"orbit_name");
            int orbit=I(r,"id_orbit");
            if(system.Length==0)return;
            foreach(string label in new[]{city,S(r,"space_station_name"),S(r,"outpost_name"),S(r,"moon_name")})
                m.Location(label,new(system,orbit,label));
            if(S(r,"type")!="commodity")return;
            string name=S(r,"nickname");
            if(name.Length==0)name=S(r,"name");
            bool nqa=I(r,"is_nqa")==1;
            var port=new Port(I(r,"id"),name,system,orbit,area,city,nqa,!nqa&&city.Length>0&&system=="Stanton"&&S(r,"faction_name")=="United Empire of Earth");
            if(port.Id<=0||name.Length==0)return;
            ports[port.Id]=port;m.Ports.Add(port);
            m.Location(name,new(system,orbit,name));
        });
        foreach(var (alias,key) in new[]{("area18","area 18"),("area eighteen","area 18"),("area one eight","area 18"),("arc corp","arccorp"),
            ("micro tech","microtech"),("grim hex","grimhex"),("seraphim station","seraphim"),("dudley and daughters","dudley daughters")})
            if(m.positions.TryGetValue(key,out var pos))m.Location(alias,pos);
        for(int i=4;i<feeds.Length;i++)Rows(feeds[i],r=>{
            int a=I(r,"id_orbit_origin"),b=I(r,"id_orbit_destination");
            var distance=N(r,"distance");
            if(a>0&&b>0&&a!=b&&distance is >0 and <100000)m.distances[(a,b)]=(double)distance;
        });
        Rows(feeds[0],r=>{
            decimal price=N(r,"price_sell");
            if(price is <=0 or >1000000000||!goods.TryGetValue(I(r,"id_commodity"),out var g)||!ports.TryGetValue(I(r,"id_terminal"),out var port))return;
            var date=DateTimeOffset.FromUnixTimeSeconds(I(r,"date_modified"));
            if(date>now.AddMinutes(10))return;
            if(!m.Buyers.TryGetValue(port.Id,out var quotes))m.Buyers[port.Id]=quotes=new();
            if(!quotes.TryGetValue(g.Id,out var old)||old.Updated<date)
                quotes[g.Id]=new(port,g,price,(int)Math.Clamp(N(r,"scu_sell"),0,100000000),date);
        });
        if(m.Buyers.Count==0)throw new InvalidDataException("No prices.");
        return m;
    }
    public Origin? Find(string input){
        string key=TradeText.Key(input);
        if(positions.TryGetValue(key,out var point))return point;
        if(key is "stanton" or "pyro" or "nyx")return new(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key),0,key);
        return null;
    }
    public Origin? Locate(LocalFix? fix){
        if(fix is not LocalFix f||string.IsNullOrWhiteSpace(f.Labels))return null;
        string system=f.System;
        foreach(var raw in f.Labels.Split('|').Reverse()){
            string part=TradeText.Key(raw);
            if(Find(part) is Origin match&&match.Orbit>0&&(system.Length==0||match.System==system))return match;
            string text=" "+part+" ";
            var alias=positions.Where(k=>(system.Length==0||k.Value.System==system)&&k.Key.Length>=5&&text.Contains(" "+k.Key+" "))
                .OrderByDescending(k=>k.Key.Length).FirstOrDefault();
            if(alias.Key!=null)return alias.Value;
        }
        return system.Length>0?new(system,0,system):null;
    }
    public double? Distance(Origin? from,Port to){
        if(from is not {Orbit:>0} pos||to.Orbit<=0)return null;
        if(pos.Orbit==to.Orbit)return 0;
        if(distances.TryGetValue((pos.Orbit,to.Orbit),out double d)||distances.TryGetValue((to.Orbit,pos.Orbit),out d))return d;
        return null;
    }
}
