using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PipCommunity;

namespace Pocket;

// Shared vocabulary for the local picker and recognizer. Only the spoken or typed name
// goes into Resolve. LocalFix is accepted only by the separate read-only Around method.
static class Places {
    static readonly string[] numbers="zero one two three four five six seven eight nine".Split();
    public static string Key(string text)=>TradeText.Key(text.Replace("&"," and "))
        .Replace("micro tech","microtech").Replace("arc corp","arccorp").Replace("grimhex","grim hex");
    public static string Compact(string text)=>Key(text).Replace(" ","");
    public static readonly Place[] List=Place.All.Values.OrderBy(p=>p.Name,StringComparer.Ordinal).ToArray();
    static readonly Dictionary<string,string[]> Forms=List.ToDictionary(p=>p.Id,p=>Variants(p)
        .Select(Key).Where(a=>a.Length>=3).Distinct().ToArray());
    public static readonly string[] Regions=List.SelectMany(p=>new[]{p.SystemName,p.Planet,p.Moon})
        .Where(x=>x!="").Distinct().ToArray();
    static readonly string[] SpokenNames=Forms.Values.SelectMany(x=>x).Select(Spoken)
        .Where(x=>x.Length>1).Distinct().ToArray();
    public static string[] Vocabulary=>SpokenNames;
    public static string Spoken(string s)=>Regex.Replace(s.Replace("&"," and ").Replace("ArcCorp","Arc Corp").Replace("MicroTech","Micro Tech"),
        "[0-9]",m=>" "+numbers[m.Value[0]-'0']+" ").Replace("-"," ").Replace("("," ").Replace(")"," ").Trim();
    static IEnumerable<string> Variants(Place p){
        yield return p.Name;
        yield return Spoken(p.Name);
        string name=p.Name;
        if(name.EndsWith(" Station"))yield return name[..^8];
        if(name.StartsWith("HDMS-")){
            yield return name[5..];yield return "H D M S "+name[5..];
        }
        if(name.StartsWith("Rayari "))yield return name.Split(' ')[1];
        if(name.StartsWith("Shubin "))yield return Spoken(name.Split(' ').Last());
        if(name.StartsWith("ArcCorp Mining Area"))yield return "Arc Corp "+Spoken(name.Split(' ').Last());
        if(name.Contains(" Gateway ("))yield return name.Split('(')[0].Trim();
        if(Regex.IsMatch(name,@"^[A-Z]{3}-L\d ")){
            var code=name[..6];
            yield return code;yield return Spoken(code);
            yield return string.Join(" ",code[..3].ToCharArray())+" L "+numbers[code[5]-'0'];
            yield return name[7..];yield return name[7..^8];
        }
        foreach(var alias in (name switch{
            "Grim HEX"=>"Green Imperial Housing Exchange|grim hacks|grim hecks|grim x|grimex|grim heck",
            "Area 18"=>"area eighteen|area one eight|area18|a eighteen",
            "New Babbage"=>"new babbage|new babbidge|new cabbage|new baggage",
            "Everus Harbor"=>"everus harbour|everest harbor|ever us harbor|everus",
            "Baijini Point"=>"bajini point|bye genie point|baijini",
            "Seraphim Station"=>"seraphim|seraphin|sarah fim station",
            "Port Tressler"=>"port tressler|port tress ler|port tresler|tressler",
            "Lorville"=>"lore ville|loreville|lorvil",
            "Orison"=>"orison|orrison|or is on",
            "Levski"=>"levski|lev ski|levsky",
            "Brio's Breaker Yard"=>"brios|brio's|brios breaker yard",
            "Terra Mills HydroFarm"=>"terra mills",
            "Ruin Station"=>"ruin|ruins station",
            "Orbituary"=>"orbit uary|obituary",
            _=>""
        }).Split('|'))if(alias.Length>0)yield return alias;
    }
    static int Edits(string a,string b){
        if(Math.Abs(a.Length-b.Length)>3)return 9;
        var d=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){
            int prev=d[0]++;
            for(int j=1;j<=b.Length;j++){
                int old=d[j];
                d[j]=Math.Min(Math.Min(d[j-1],old)+1,prev+(a[i-1]==b[j-1]?0:1));
                prev=old;
            }
        }
        return d[^1];
    }
    public static Place[] Resolve(string raw,bool search=false){
        string k=Compact(raw);
        if(k==""||k.Length>80)return Array.Empty<Place>();
        int cap=search?8:3;
        int max=k.Length<5?0:k.Length<8?1:k.Length<13?2:3;
        var hits=List.Select(p=>(place:p,score:Forms[p.Id].Min(v=>{
            string a=v.Replace(" ","");
            if(a==k)return 0;
            if(search&&a.StartsWith(k,StringComparison.Ordinal))return 1;
            if(search&&a.Contains(k))return 2;
            if(max==0)return 99;
            int cost=Edits(a,k);
            return cost<=max?cost+3:99;
        }))).Where(x=>x.score<99).OrderBy(x=>x.score).ToArray();
        if(hits.Length==0)return Array.Empty<Place>();
        return hits.Where(x=>search||x.score==hits[0].score).Take(cap).Select(x=>x.place).ToArray();
    }
    public static bool In(Place p,string region)=>new[]{p.SystemName,p.Planet,p.Moon}.Any(a=>a!=""&&Compact(a)==Compact(region));
    public static Place? Around(LocalFix? fix){
        if(fix is not LocalFix f||string.IsNullOrEmpty(f.Labels))return null;
        foreach(var part in f.Labels.Split('|',StringSplitOptions.RemoveEmptyEntries).Reverse()){
            var label=Compact(part);
            if(label.Length<3)continue;
            var exact=List.Where(p=>(f.System==""||f.System==p.SystemName)&&
                (Compact(p.Name)==label||p.Name=="Grim HEX"&&label=="greenimperialhousingexchange"||
                 Regex.IsMatch(p.Name,@"^[A-Z]{3}-L\d ")&&Compact(p.Name[..6])==label)).Take(2).ToArray();
            if(exact.Length==1)return exact[0];
        }
        return null;
    }
}

static class ActivityReport {
    public static ActivityRow[] Rank(Snapshot board,string kind="",int minutes=0){
        int Value(ActivityRow r)=>minutes switch{5=>r.Last5,15=>r.Last15,30=>r.Visits,_=>r.Score};
        return board.Rows.Where(r=>Value(r)>0&&(kind==""||Place.All[r.Place].Kind==kind))
            .OrderByDescending(Value).ThenByDescending(r=>r.Last5).ThenByDescending(r=>r.Last15)
            .ThenByDescending(r=>r.Latest).ThenBy(r=>Place.All[r.Place].Name,StringComparer.Ordinal).ToArray();
    }
    static string Count(int n)=>n+(n==1?" visit":" visits");
    public static string LongTerm(Snapshot board,string kind,int window){
        int Total(HistoryRow h)=>window switch{-1=>h.Day,-7=>h.Week,-30=>h.Month,_=>h.Total};
        string period=window switch{-1=>"today",-7=>"in the last seven days",-30=>"in the last thirty days",_=>"all time"};
        var rows=board.History.Where(r=>Total(r)>0&&(kind==""||Place.All[r.Place].Kind==kind))
            .OrderByDescending(Total).ThenBy(r=>Place.All[r.Place].Name,StringComparer.Ordinal).ToArray();
        if(rows.Length==0)return "No visits recorded for that period.";
        int first=Total(rows[0]),ties=rows.Count(r=>Total(r)==first);
        string name=Place.All[rows[0].Place].Name;
        if(ties>1)return (ties==2?name+" and "+Place.All[rows[1].Place].Name:ties+" places")+" are tied at "+Count(first)+" each.";
        return name+" leads with "+Count(first)+" "+period+".";
    }
    public static string Busiest(Snapshot board,string kind="",int minutes=0){
        if(minutes<0)return LongTerm(board,kind,minutes);
        var rows=Rank(board,kind,minutes);
        string target=kind==""?"place":kind.ToLowerInvariant();
        if(rows.Length==0)return $"No {target} check-ins in the last {(minutes==0?30:minutes)} minutes.";
        var top=rows[0];
        int Total(ActivityRow r)=>minutes switch{5=>r.Last5,15=>r.Last15,30=>r.Visits,_=>r.Score};
        string name=Place.All[top.Place].Name;
        int ties=rows.Count(r=>Total(r)==Total(top));
        if(ties>1)return ties==2?name+" and "+Place.All[rows[1].Place].Name+" are tied for first.":
            $"{ties} places are tied for first, including {name}.";
        if(minutes>0)return name+" leads with "+Count(Total(top))+" in the last "+minutes+" minutes.";
        return name+" leads on recent visits. "+Count(top.Visits)+" in 30 minutes, "+top.Last5+" in the last five.";
    }
    public static string At(Snapshot board,string name,Func<Place,bool> match){
        var rows=board.Rows.Where(r=>match(Place.All[r.Place])).ToArray();
        int n=rows.Sum(r=>r.Visits);
        return n==0?$"No check-ins at {name} in the last 30 minutes.":
            name+" had "+Count(n)+" in the last 30 minutes, "+rows.Sum(r=>r.Last5)+" in the last five.";
    }
}
