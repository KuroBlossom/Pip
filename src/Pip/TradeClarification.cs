using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Pocket.TradeMaterials;

namespace Pocket;

sealed partial class TradeBook {
    sealed record PendingName(Part Slot,Good[] Options,DateTimeOffset Until);
    PendingName? pendingName;
    public bool AwaitingMaterial(DateTimeOffset now)=>pendingName!=null&&now<pendingName.Until;
    static string Or(string[] labels)=>labels.Length switch{
        1=>labels[0],2=>labels[0]+" or "+labels[1],_=>string.Join(", ",labels[..^1])+", or "+labels[^1]
    };
    TradeReply Clarify(Part part,Good[] choices,DateTimeOffset now){
        pendingName=new(part,choices,now.AddSeconds(35));
        string ask=choices.Length==0?"I missed the material. What was it called?":
            "Did you mean "+Or(choices.Select(g=>g.Label).ToArray())+"?";
        return Reply(ask+(choices.Length switch{2=>" Say first or second.",3=>" Say first, second, or third.",_=>""}));
    }

    // Hold the whole question until its material is resolved. No partial cargo, filter or
    // price-watch changes while the pilot is deciding, including for mixed loads.
    public TradeReply Ask(Market db,string question,LocalFix? live,DateTimeOffset now,TradeHearing? heard=null){
        string text=Clean(question);
        var pending=AwaitingMaterial(now)?pendingName:null;
        pendingName=null;
        bool correction=Regex.IsMatch(text,@"^(?:(?:no |actually )?i (?:meant|said)|no) (?!pyro\b)[a-z]");
        string? readback=null;
        if(pending!=null){
            if(text is "no" or "nope" or "neither" or "never mind" or "cancel")return Reply("Okay, I’ll leave that alone.");
            var options=pending.Options;
            int index=text switch{
                "yes" or "yeah" or "yep" or "correct" or "thats right" when options.Length==1=>0,
                "1" or "first" or "first option" or "the first 1"=>0,
                "2" or "second" or "second option" or "the second 1"=>1,
                "3" or "third" or "third option" or "the third 1"=>2,_=>-1
            };
            string answer=Regex.Replace(text,@"^(?:(?:no |actually )?i (?:meant|said)|no) ","");
            Good? pick=index>=0?options.ElementAtOrDefault(index):Lookup(db,answer);
            if(pick!=null&&index<0&&Grade(pending.Slot.Name)=="raw"&&Grade(answer)==""&&!correction){
                // A short reply such as "copper" to a question about ore keeps the grade.
                pick=Lookup(db,"raw "+answer);
                if(pick==null)return Clarify(pending.Slot,options,now);
            }
            if(pick!=null){
                // Resolve against this snapshot in case the feed changed during the turn.
                if(Lookup(db,TradeText.Key(pick.Name))?.Id!=pick.Id)return Reply("That listing changed. Ask me again.");
                text=pending.Slot.Fill(pick);readback=pick.Label;
                heard=null;correction=false;
            }else if(index>=0||Confirmation(text))return Clarify(pending.Slot,options,now);
        }else if(Confirmation(text))return Reply("There’s no material waiting for confirmation.");
        if(correction){
            string value=Regex.Replace(text,@"^(?:(?:no |actually )?i (?:meant|said)|no) ","");
            if(Lookup(db,value)!=null)text="i meant "+value;
        }
        var edits=new List<(Part Slot,Good Good)>();
        foreach(var part in Parts(db,text)){
            var exact=Lookup(db,part.Name);
            if(exact!=null){
                if(heard!=null){
                    var alternatives=heard.Alternatives.Select(part.Alternative).OfType<string>()
                        .Select(n=>Lookup(db,n)).OfType<Good>().Prepend(exact)
                        .DistinctBy(g=>g.Id).Take(3).ToArray();
                    if(alternatives.Length>1||part.Name.Split(' ').Any(heard.Uncertain.Contains))
                        return Clarify(part,alternatives,now);
                }
                if(!db.Goods.ContainsKey(part.Name))edits.Add((part,exact));
                continue;
            }
            var (choices,clear)=Suggest(db,part.Name);
            if(choices.Length>0){
                if(!clear||text.Has("watch|alert|when|notify|remove|drop|tell me if"))
                    return Clarify(part,choices,now);
                edits.Add((part,choices[0]));
            }else if(part.Required){
                if(Grade(part.Name)!="")return Reply("I couldn’t match that grade. Is it raw or refined? Please say the full material name.");
                return Clarify(part,choices,now);
            }
        }
        // Offsets are for the original utterance, so apply replacements from the end.
        foreach(var (part,good) in edits.AsEnumerable().Reverse()){
            text=part.Before+TradeText.Key(good.Name)+text[(part.Before.Length+part.Name.Length)..];
        }
        if(correction&&Load.Count>1&&TradeLanguage.GoodsIn(db,text).Count==1)
            return Reply("Which one changed? Remove the old material, then add the right one.");
        var result=AnswerTrade(db,text,live,now);
        if(edits.Count>0||readback!=null||heard!=null&&result.Rows.Length>0){
            var names=TradeLanguage.GoodsIn(db,text).Select(i=>i.Good.Label).ToArray();
            if(names.Length>0)readback=string.Join(" and ",names);
        }
        return readback!=null&&!result.Text.Contains(readback,StringComparison.OrdinalIgnoreCase)
            ?result with{Text=readback+". "+result.Text}:result;
    }
}
