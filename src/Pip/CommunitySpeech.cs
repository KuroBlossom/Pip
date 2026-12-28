using System;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;
using PipCommunity;

namespace Pocket;

enum CommunityAction { Say,Open,Submit,Rank,At,Area,Here }
sealed record CommunityTurn(CommunityAction Action,string Text="",Place? Place=null,int Window=0);

sealed class CommunitySpeech {
    const string Check="check in|check me in|mark a visit|log a visit";
    const string Lead="check in at|check in|check me in at|check me in|check in to|mark a visit at|I visited|log a visit to";
    const string Query="any pippers at|any pippers around|any pippers near|how many pippers at|how many pippers are at|how many visits at|how busy is|who visited|any visits at|any check ins at";
    const string Nearby="any pippers around here|any pippers nearby|how many pippers are around here|how many pippers are here|any visits here|any check ins here|who has been here";
    const string Top="where is everyone hanging out|where's everyone hanging out|where are the pippers|where are most pippers|where has everyone been|where have pippers been|where is everyone|where are most pippers checking in|where is the most activity";
    const string First="what is the busiest|what's the busiest|which is the busiest|tell me the busiest|busiest|what is the most popular|what's the most popular";
    const string Windows="right now|at the moment|in the last five minutes|in the last fifteen minutes|in the last thirty minutes|today|over the last seven days|over the last thirty days|of all time";
    const string Decisions="confirm|confirm visit|confirm check in|cancel|never mind|first|second|third|the first one|the second one|the third one";
    const string Open="open community|show community|show visits|open check ins";
    static string Clean(string s)=>Regex.Replace(Places.Key(s),@"\bcheckin(s?)\b","check in$1").Replace("pipers","pippers");
    static string[] Options(string s)=>s.Split('|').Select(Clean).Distinct().ToArray();
    static bool Is(string s,string options)=>Options(options).Contains(s);
    static string? After(string s,string options){
        foreach(string lead in Options(options).OrderByDescending(x=>x.Length))
            if(s.StartsWith(lead+" ",StringComparison.Ordinal))return s[(lead.Length+1)..];
        return null;
    }
    public static Grammar Build(CultureInfo culture,bool follow){
        GrammarBuilder Seq(params string[][] steps){
            var g=new GrammarBuilder{Culture=culture};
            foreach(var v in steps)g.Append(new Choices(v));
            return g;
        }
        var names=Places.Vocabulary;
        var replies=new Choices(Seq(names),Seq(Decisions.Split('|')));
        var root=new GrammarBuilder{Culture=culture};
        if(follow)root.Append(replies);
        else{
            var rank=Seq(First.Split('|'),new[]{"station","city","outpost","place","spot"});
            rank.Append(Seq(Windows.Split('|')),0,1);
            root.Append(new Choices("Pip","hey Pip","okay Pip"));
            root.Append(new Choices(Seq((Open+"|"+Check+"|"+Nearby+"|"+Top+"|"+Decisions).Split('|')),
                Seq(Lead.Split('|'),names),Seq(Query.Split('|'),names.Concat(Places.Regions.Select(Places.Spoken)).Distinct().ToArray()),rank));
        }
        return new Grammar(root){Name=follow?"Visit reply":"Community question"};
    }
    Place[] candidates=Array.Empty<Place>();
    long expires;
    public bool Pending=>Environment.TickCount64<expires;
    public void Clear(){expires=0;candidates=Array.Empty<Place>();}
    CommunityTurn Ask(Place[] options){
        candidates=options;expires=Environment.TickCount64+30000;
        if(options.Length==0)return new(CommunityAction.Say,"Which place did you visit?");
        if(options.Length==1)return new(CommunityAction.Say,"Log a visit to "+options[0].Name+"? Say confirm or cancel.",options[0]);
        return new(CommunityAction.Say,"Which one? "+string.Join(" or ",options.Select(x=>x.Name))+"?");
    }
    public CommunityTurn? Parse(string raw,bool bare=false){
        string s=Regex.Replace(Clean(raw),@"^(?:(?:hey|okay) )?pip ","");
        if(!Pending)Clear();
        if(bare&&!Pending)return null;
        if(Is(s,Decisions)){
            if(!Pending)return null;
            if(s is "cancel" or "never mind"){Clear();return new(CommunityAction.Say,"Canceled.");}
            if(s.StartsWith("confirm")&&candidates.Length==1){
                var selected=candidates[0];Clear();
                return new(CommunityAction.Submit,Place:selected);
            }
            int n=s.Contains("first")?0:s.Contains("second")?1:s.Contains("third")?2:-1;
            if(n>=0&&candidates.Length>1&&n<candidates.Length)return Ask(new[]{candidates[n]});
            return Ask(candidates);
        }
        if(bare){
            var match=Places.Resolve(s);
            return match.Length==0?null:Ask(match);
        }
        Clear();
        if(Is(s,Open))return new(CommunityAction.Open);
        if(Is(s,Check))return Ask(Array.Empty<Place>());
        if(After(s,Lead) is string visit)return Ask(Places.Resolve(visit));
        if(Is(s,Nearby))return new(CommunityAction.Here);
        if(Is(s,Top))return new(CommunityAction.Rank);
        if(After(s,First) is string rank){
            int window=rank.Contains("today")?-1:rank.Contains("seven days")?-7:rank.Contains("thirty days")?-30:
                rank.Contains("all time")?-100:rank.Contains("five minutes")?5:rank.Contains("fifteen minutes")?15:rank.Contains("thirty minutes")?30:0;
            string kind=rank.Split(' ')[0] switch{"station"=>"Station","city"=>"City","outpost"=>"Outpost",_=>""};
            return new(CommunityAction.Rank,kind,Window:window);
        }
        if(After(s,Query) is string name){
            var region=Places.Regions.FirstOrDefault(x=>Places.Compact(x)==Places.Compact(name));
            if(region!=null)return new(CommunityAction.Area,region);
            var match=Places.Resolve(name);
            return match.Length==1?new(CommunityAction.At,Place:match[0]):new(CommunityAction.Say,"Which location did you mean?");
        }
        return null;
    }
}
