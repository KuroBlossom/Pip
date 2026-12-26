using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

namespace Pocket;

// Only text from the same local grammar is carried into the trade turn. Never keep audio.
sealed record TradeHearing(string[] Alternatives,string[] Uncertain){
    public static TradeHearing Read(RecognitionResult hit){
        var weak=hit.Words.Where(w=>w.Confidence<.54f).Select(w=>TradeLanguage.Normalize(w.Text)).ToArray();
        try{
            var others=hit.Alternates.Where(a=>a.Grammar?.Name==hit.Grammar.Name&&a.Text!=hit.Text
                &&a.Confidence>=hit.Confidence-.09f).Take(4).Select(a=>TradeMaterials.Clean(a.Text)).ToArray();
            return new(others,weak);
        }catch(Exception e) when(e is NotSupportedException or InvalidOperationException or System.Runtime.InteropServices.COMException){
            return new(Array.Empty<string>(),weak);
        }
    }
}

static class TradeMaterials {
    // The same list supplies Windows' constrained vocabulary and the local resolver.
    static readonly (string Name,string Variants)[] Sounds={
        ("rmc","are em see|are em sea|our em see|arm see|ar em cee|r m see|r m sea|recycled material composites|recycled materials composite|reclaimed material composite"),
        ("cmat","see mats|sea mats|c mat|see mat|construction material"),
        ("quantainium","quanta nium|quant tanium|kwan tanium|quantainum|quantinium|quantanium|quantainium"),
        ("laranite","lara night|lar a night|lair a night|laranight|larenite"),
        ("taranite","tara night|tar a night|taranight"),
        ("hadanite","had a night|hadda night|hadanight|hadonite"),
        ("bexalite","bex a light|bex light|bexalight"),
        ("agricium","agri cium|agrisium"),
        ("janalite","jana light|janalight"),
        ("hephaestanite","hefestanite|hephaest a night"),
        ("medical supplies","medical supply|med supply"),
        ("gasping weevil eggs","weevil egg|weevil eggs|gasping weevil egg")
    };
    static readonly Dictionary<string,string> Variants=Sounds
        .SelectMany(row=>row.Variants.Split('|').Select(v=>(Key:v,Value:row.Name)))
        .ToDictionary(x=>x.Key,x=>x.Value);
    const string Raw="beryl|bexalite|corundum|diamond|hephaestanite|laranite|quantainium|quartz|taranite|ice|silicon|stileron|cobalt|aslarite|ouratite|sadaryx|caranite";
    const string Ores="agricium|aluminum|borase|copper|gold|iron|titanium|tungsten|riccite|saldynium|jaclium|tin|lindinium|savrilium|torite";
    public static string SpeechNames=>string.Join("|",Variants.Keys
        .Concat(Raw.Split('|').SelectMany(n=>new[]{"raw "+n,n+" raw"}))
        .Concat(Ores.Split('|').SelectMany(n=>new[]{"raw "+n,n+" ore"}))
        .Append("caranite|carinite|kara night|aranite|carinite pure|quantanium raw|raw quantanium|quantainium ore|laranite ore")
        .Append("quant|quantum|medical|bexa|titan|laran|taran|hadan|agri|tung|bex|R N C|R M G|R and C"));
    public static string Clean(string input){
        string text=TradeLanguage.Normalize(input.Length>360?input[..360]:input);
        text=Regex.Replace(text,@"\br and c\b","randc");
        return Regex.Replace(text,@"^(?:(?:hey |okay )?pip )?(?:please |so |okay )?","").Trim();
    }

    public static bool Confirmation(string text)=>text is "yes" or "yeah" or "yep" or "thats right" or "correct"
        or "no" or "nope" or "neither" or "never mind" or "cancel" or "first" or "second" or "third";
    public static string Grade(string name)=>name.StartsWith("raw ")||name.EndsWith(" raw")||name.EndsWith(" ore")
        ?"raw":name.EndsWith(" pure")?"pure":"";
    static string Core(string name)=>Regex.Replace(name,@"^raw | (raw|ore|pure)$","");
    public static Good? Lookup(Market db,string name){
        if(db.Goods.TryGetValue(name,out var g))return g;
        string root=Core(name),grade=Grade(name);
        if(Variants.TryGetValue(root,out var mapped))root=mapped;
        if(!db.Goods.TryGetValue(root,out g))return null;
        string key=TradeText.Key(g.Name);
        return db.Goods.GetValueOrDefault(grade switch{"raw"=>"raw "+key,"pure"=>key+" pure",_=>key});
    }

    // Only fill the cargo part. Quantities, prices, locations and commands are left intact.
    const string Cue=@"sell|selling|haul(?:ing)?|carrying|offload|unload|trade|rid of|buys?|take|buyer for|price (?:of|for)|price check on|rate for|most for|how much is|i(?:ve)? (?:also |still )?(?:have got|have|got|had)|we(?:ve)? (?:have|got)|add|plus|remove|drop|change|what about|how about|what if its|i meant|i said|watch|(?:notify|alert|tell|ping) me (?:when|if)|let me know when";
    const string Amount=@"\d+(?:\.\d+)? (?:(?:scu|units) )?(?:of )?";
    const string Stop=@"and|plus|in|on|at|to|from|for|around|near|wheres?|whos?|whats?|how|find me|can you|today|right|please|instead|worth|too|as well|all at once|above|over|goes|is|hits|gets|reaches|per|with|without|avoid|only|now|i paid|we paid|or|[0-9]+";
    static readonly Regex Slot=new(
        @"(?:\b(?<cue>"+Cue+@") (?:about )?(?:"+Amount+@")?|\b(?<cue>and) (?:"+Amount+@")?|\b(?<qty>\d+(?:\.\d+)? (?:scu|units) of )|^(?!.*\b(?:"+Cue+@") ))"
        +@"(?:(?:all this|some|my|this|our(?! em see)|refined) )?(?<name>[a-z]+(?: [a-z]+){0,7}?)(?=$| (?:"+Stop+@")\b)",
        RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));

    public readonly record struct Part(string Before,string Name,string After,bool Required){
        public string Fill(Good g)=>Before+TradeText.Key(g.Name)+After;
        public string? Alternative(string text){
            int len=text.Length-Before.Length-After.Length;
            if(len<=0||!text.StartsWith(Before,StringComparison.Ordinal)||!text.EndsWith(After,StringComparison.Ordinal))return null;
            return text.Substring(Before.Length,len);
        }
    }
    public static IEnumerable<Part> Parts(Market db,string text){
        bool cargo=false;
        foreach(Match hit in Slot.Matches(text)){
            var group=hit.Groups["name"];
            string name=group.Value,cue=hit.Groups["cue"].Value;
            bool bare=cue.Length==0&&!hit.Groups["qty"].Success;
            if(cue=="and"&&!cargo)continue;
            if(Lookup(db,name)==null){
                if(bare&&(group.Length!=text.Length||name.Split(' ').Length>3))continue;
                if(name.Has(@"it|that|this|all|there|here|everything|anything|something|somewhere|cargo|stuff|them|scu|units|the|some|mine|ours|instead|what|where|how|i|we|my|is|closest|nearest|safer|highest|first|second|third|price|worth|demand|station|per|flight|profit|closer|more|another|only|in|at|your|near|now|load|avoid|filters|jump|option|credits|buyer|paid|refresh|time|repeat|why|watching|watch|cancel|stop|clear|new trip|again|daughters|travel|one stop|hold|total"))continue;
                if(db.Find(name)!=null)continue;
            }
            if(!bare)cargo=true;
            yield return new(text[..group.Index],name,text[(group.Index+group.Length)..],
                !bare&&cue is not ("how about" or "what about" or "how much is" or "change" or "take" or "buy" or "trade"));
        }
    }

    static string Fold(string s)=>s.Replace(" ","").Replace("ph","f")
        .Replace("nyte","nite").Replace("night","nite").Replace("light","lite").Replace("qu","kw");
    // Optimal string alignment distance. One swapped pair counts as a single error.
    static int Edits(string a,string b){
        int width=b.Length+1;
        Span<int> d=stackalloc int[3*width];
        for(int j=0;j<width;j++)d[j]=j;
        for(int i=1;i<=a.Length;i++){
            int row=i%3*width,prev=(i+2)%3*width,older=(i+1)%3*width;
            d[row]=i;
            for(int j=1;j<width;j++){
                int n=Math.Min(Math.Min(d[prev+j],d[row+j-1])+1,d[prev+j-1]+(a[i-1]==b[j-1]?0:1));
                if(i>1&&j>1&&a[i-2]==b[j-1]&&a[i-1]==b[j-2])n=Math.Min(n,d[older+j-2]+1);
                d[row+j]=n;
            }
        }
        return d[a.Length%3*width+b.Length];
    }
    public static (Good[] Choices,bool Clear) Suggest(Market db,string name){
        string grade=Grade(name),needle=Fold(Core(name));
        if(grade==""&&needle is "rnc" or "rmg" or "randc"&&db.Goods.TryGetValue("rmc",out var rmc))
            return (new[]{rmc},false);
        if(needle.Length>42||needle.Length<4&&needle!="bex")return (Array.Empty<Good>(),false);
        int limit=needle.Length<7?1:needle.Length<11?2:3;
        var ranked=new List<(Good Good,int Distance)>();
        var completions=new List<Good>();
        foreach(var good in db.Goods.Values.DistinctBy(g=>g.Id)){
            var key=TradeText.Key(good.Name);
            if(Grade(key)!=grade)continue;
            string candidate=Fold(Core(key));
            if(candidate.StartsWith(needle,StringComparison.Ordinal))completions.Add(good);
            if(Math.Abs(candidate.Length-needle.Length)>limit||candidate.Length<4)continue;
            int distance=Edits(needle,candidate);
            if(distance<=limit)ranked.Add((good,distance));
        }
        // A partial name can be the start of more than one listing. Always ask.
        if(completions.Count is >=1 and <=3&&!ranked.Any(r=>r.Distance==0))
            return (completions.OrderBy(g=>g.Name,StringComparer.Ordinal).ToArray(),false);
        if(ranked.Count==0)return (Array.Empty<Good>(),false);
        int best=ranked.Min(r=>r.Distance);
        var nearest=ranked.Where(r=>r.Distance==best).OrderBy(r=>r.Good.Name,StringComparer.Ordinal).Take(3).Select(r=>r.Good).ToArray();
        return (nearest,nearest.Length==1&&(best==0||best==1&&needle.Length>=6));
    }
}
