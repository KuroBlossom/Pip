using System;
using System.Linq;
using System.Text.RegularExpressions;
using static Pocket.TradeText;
using static Pocket.TradeLanguage;

namespace Pocket;

sealed partial class TradeBook {
    bool askingCost,askingOrigin;
    int? pendingSCU;
    public TradeReply Ask(Market db,string question,LocalFix? live,DateTimeOffset now){
        string text=Normalize(question.Length>360?question[..360]:question);
        text=Regex.Replace(text,@"^(?:(?:hey |okay )?pip )?(?:please |so |okay )?","").Trim();
        if(askingCost&&Regex.IsMatch(text,@"^\d+(?:\.\d+)?(?: credits)?(?: per (?:unit|scu)| total| each)?$"))text="i paid "+text;
        if(askingOrigin&&!text.Has("pyro gateway|stanton gateway")&&db.Find(Regex.Replace(text,@"^(?:at |near |from )","")) is Origin)
            text="im at "+Regex.Replace(text,@"^(?:at |near |from )","");
        askingCost=askingOrigin=false;
        bool has(string pattern)=>text.Has(pattern);
        if(has("clear everything|forget everything|reset trade|clear conversation|new trip")){
            pendingSCU=null;FiltersOff();Load.Clear();Manual=null;Target=null;Last=Array.Empty<Offer>();Selected=0;
            From=db.Locate(live);return Reply("Fresh start. What are we hauling?");
        }
        if(has("stop watching|stop monitoring|cancel (?:the |my |price )*alert|clear (?:my )?watch")){
            Target=null;return Reply("Price watch is off.");
        }
        if(has("whats on (?:my )?watch|what are you watching|show my watch"))
            return Reply(Target==null?"I’m not watching a price.":"I’m watching "+Target.Good.Label+" for "+Money(Target.Target)+" or more per SCU.");
        if(has("clear cargo|forget (?:the |my )?(?:load|cargo)|empty hold|sold it all")){
            pendingSCU=null;Load.Clear();FiltersOff();Last=Array.Empty<Offer>();Selected=0;return Reply("Hold cleared. Any price watch stays on.");
        }
        bool useLive=has("use (?:my )?(?:real |actual |live |current )?(?:position|location|telemetry)|clear origin|back to live");
        if(useLive)Manual=null;
        var loc=Regex.Match(text,@"\b(?:im|i am|were|we are|currently|now|starting|flying|leaving|start|departing|origin|set origin|set my location|near me im) (?:currently )?(?:at |near |in |from |to |by |on |around )+(.+)$");
        if(loc.Success){
            var tokens=loc.Groups[1].Value.Split(' ');
            Origin? found=null;
            for(int i=Math.Min(tokens.Length,9);i>0&&found==null;i--)found=db.Find(string.Join(" ",tokens,0,i));
            if(found==null){askingOrigin=true;return Reply("I couldn’t place that. Try “I’m at Lorville” or “use my location”.");}
            Manual=found;
        }
        From=Manual??db.Locate(live);
        if(has("where am i|where are we|which origin|where do you think we are"))
            return Reply(From is Origin fx?(Manual!=null?"You set us at ":"Telemetry places us near ")+fx.Label+".":"No fresh location. Tell me where you’re starting.");
        if(has("what (?:am i|are we) (?:carrying|hauling)|what(?:s| is) in (?:the|my|our) hold|show (?:my )?cargo"))
            return Reply(Load.Count==0?"You haven’t told me what’s aboard yet.":"You told me we have "+Summary.Replace("   +   ",", plus ")+".");
        var items=GoodsIn(db,text);
        if(items.Any(x=>x.Quantity==0))return Reply("Give me a whole number between 1 and 100,000 SCU.");
        bool alert=has("alert|notify|watch|let me know|tell me (?:when|if)|keep an eye|ping me|monitor");
        if(alert){
            if(items.Count>1||items.Count==0&&Load.Count!=1)return Reply("Which one should I watch? Try “watch RMC above 7500”.");
            Good good=items.Count>0?items[0].Good:Load[0].Good;
            decimal? price=Capture(text,@"\b(?:above|over|at least|reaches|hits|at|to|past|exceeds|for|gets to) (\d+(?:\.\d+)?)\b");
            if(price is not >0 or >1000000000)return Reply("What price per SCU? Try “let me know when RMC hits 8000”.");
            string region=has("in stanton")?"Stanton":has("in nyx")?"Nyx":has("in pyro")?"Pyro":SystemFilter;
            Target=new(good,price.Value,region,Cities,AvoidPyro,items.FirstOrDefault().Quantity??Load.Find(x=>x.Good.Id==good.Id)?.Quantity);
            return CheckWatch(db,now)??Reply($"I’ll watch {good.Label} for {Money(price.Value)} per SCU or higher while I’m open. I’ll check every 30 minutes.");
        }
        bool add=has("extra|additional|also|another load|add|plus|as well|too|another|more of|along with|on top|and ive got")||text.StartsWith("and ");
        bool remove=has("remove|drop|forget|sold|without");
        bool paid=has("paid|bought|cost me|my cost|purchase price|got (?:it|them) for|buy price");
        decimal? cost=paid?Capture(text,@"\b(?:paid|spent|cost me|my cost|purchase price|buy price|for|at)(?: (?:about|around|was|is|me|only|roughly|of))* (\d+(?:\.\d+)?)\b"):null;
        if(paid&&cost==null&& !has("how much|what did")){askingCost=true;return Reply("How much did you pay? Say “I paid 5000 per SCU” or “I paid 100000 total”.");}
        bool total=has("total|in all|altogether|overall|whole load|for the lot|for everything|in full");
        if(items.Count>0&&cost!=null&&items.Count==1&&Regex.IsMatch(text,@"\bpaid \d+(?:\.\d+)? (?:for |per )?(?:scu |a |of )*(?:[a-z]+)$")&&!has("scu of"))
            items[0]=(items[0].Good,null);
        if(items.Count>0&&has("ore|raw")&&items.Any(x=>!x.Good.Name.Contains('('))&&!items.Any(x=>x.Good.Name.Contains('(')))
            return Reply("I don’t have that raw grade. Tell me the listed commodity name so I don’t quote the refined price.");
        if(remove&&items.Count>0){
            Load.RemoveAll(c=>items.Any(x=>x.Good.Id==c.Good.Id));
            if(Load.Count==0){Last=Array.Empty<Offer>();return Reply("That’s the last of it. What’s next?");}
            items.Clear();
        }
        bool numbers=has(@"\d+(?:\.\d+)?");
        decimal? qty=Capture(text,@"\b(\d+(?:\.\d+)?) (?:scu|units)\b");
        if(qty==null&&items.Count==0&&!paid&&!has("first|second|third|option|number|choice|area18|compare"))
            qty=Capture(text,@"(?:^|(?:make (?:it|that)|actually|how about|its|i have|ive got|what about|what if i had|change it to|only|we have|i meant|i have got|for) )(\d+(?:\.\d+)?)(?:$| instead| total)");
        if(qty.HasValue&&Quantity(qty.Value)==0)return Reply("I need a whole number of SCU from 1 to 100,000.");
        if(items.Count==0&&Regex.IsMatch(text,@"\b(?:scu of|carrying|hauling) (?!it\b|that\b|this\b|what\b|[0-9])\w+"))
            return Reply("I couldn’t match that cargo to a commodity. Try its UEX name or code.");
        if(Load.Count==0&&items.Count==0&&qty is decimal countOnly&&!paid){
            pendingSCU=Quantity(countOnly);return Reply($"Got it. {pendingSCU} SCU of what?");
        }
        if(items.Count==0&&has("sell|offload|hauling|carrying|unload")&&
            Regex.IsMatch(text,@"\b(?:sell|offload|hauling|carrying|unload) (?!it\b|this\b|that\b|all\b|my\b|the\b|in\b|at\b|near\b|everything\b|anything\b|there\b|here\b|now\b|for\b|[0-9])\w+"))
            return Reply("Which commodity? I couldn’t match that name to a UEX listing.");
        if(items.Count>0){
            if(pendingSCU!=null&&items.Count==1&&items[0].Quantity==null&&qty==null)qty=pendingSCU;
            pendingSCU=null;
            bool keep=add||paid&&Load.Any(c=>items.Any(i=>i.Good.Id==c.Good.Id))||has("change|make (?:the|my)|actually")&&items.All(i=>Load.Any(c=>c.Good.Id==i.Good.Id));
            var draft=keep?Load.ToList():new System.Collections.Generic.List<Cargo>();
            foreach(var pair in items){
                var old=Load.Find(x=>x.Good.Id==pair.Good.Id);
                int? count=pair.Quantity??(items.Count==1&&qty!=null?Quantity(qty.Value):null);
                if(count==null&&old!=null)count=old.Quantity;
                if(count==null&&items.Count==1&&!keep&&Load.Count==1&&has("what about|what if|instead|how about"))count=Load[0].Quantity;
                var existing=draft.Find(x=>x.Good.Id==pair.Good.Id);
                if(existing!=null&&add&&pair.Quantity!=null)count=(existing.Quantity??0)+pair.Quantity;
                if(count>100000)return Reply("That’s over my limit of 100,000 SCU per commodity.");
                var updated=new Cargo(pair.Good,count,old?.UnitCost);
                if(existing!=null)draft[draft.IndexOf(existing)]=updated;else draft.Add(updated);
            }
            if(draft.Count>8)return Reply("I can compare eight materials at a time. Remove one first.");
            Load.Clear();Load.AddRange(draft);
            if(!keep&&!paid&&!has("instead|what about|what if|how about")){
                Destination="";
                if(has("sell|unload|price|offload"))Mode=SortTrade.Best;
            }
        }else if(qty!=null&&Load.Count>0&&!paid){
            if(Load.Count>1)return Reply("Which material? Say “change gold to 20 SCU”.");
            Load[0]=Load[0] with {Quantity=Quantity(qty.Value)};
        }
        if(has("clear filters|anywhere|all systems|everywhere|start over|no restrictions|open it up|no filters"))FiltersOff();
        if(has("avoid pyro|skip pyro|not pyro|no pyro|outside pyro|except pyro|stay out of pyro|dont want to go to pyro|without pyro")){
            AvoidPyro=true;if(SystemFilter=="Pyro")SystemFilter="";Destination="";
        }else if(has("include pyro|allow pyro")){AvoidPyro=false;Cities=false;SystemFilter=Destination="";}
        else if(!loc.Success&&has("stanton|pyro|nyx")&&!has("gateway")){
            SystemFilter=has("stanton")?"Stanton":has("pyro")?"Pyro":"Nyx";
            if(SystemFilter=="Pyro")AvoidPyro=false;
            if(SystemFilter!="Stanton")Cities=false;
            Destination="";
        }
        if(!has("is it safe|is that safe|is there safe|is this safe")&&has("safer|safest|safe|less risk|less risky|city only|cities|avoid trouble|low risk|stay legal")){
            Cities=true;SystemFilter=Destination="";
        }
        if(!paid&&!has("can they|will they|could they|can that")&&has("whole load|entire load|enough demand|all of it|all at once|take everything|full load|one stop|all in one|sell it all|take it all|everything together"))Whole=true;
        if(has("ignore demand|partial|split (?:it|the load)|any demand"))Whole=false;
        if(has("closer|nearest|closest|shortest|quickest|nearby|near me|fastest|close by|local only|least travel|less travel"))Mode=SortTrade.Nearest;
        else if(has("highest|most money|best price|best paying|most credits|pays (?:the )?most|top price|maximum|biggest payout|most profit"))Mode=SortTrade.Highest;
        else if(has("freshest|newest|recent|latest|fresher"))Mode=SortTrade.Freshest;
        else if(has("best overall|best fit|recommend|balance|worth it"))Mode=SortTrade.Best;
        if(!loc.Success){
            var match=Regex.Match(text,@"\b(?:what about|how about|at|in|near|only|for|to) (.+?)(?: instead| right now| please| only)?$",RegexOptions.RightToLeft);
            if(match.Success){
                string name=match.Groups[1].Value;
                var dest=db.Find(name);
                if(dest is {Orbit:>0} landing){
                    var port=db.Ports.FirstOrDefault(p=>Key(p.Name)==name);
                    Destination=port?.Name??landing.Label;SystemFilter="";
                }
            }
        }
        if(Load.Count==0&&useLive)return Reply(From is Origin pos?"Live location is "+pos.Label+". What are we hauling?":"No current location. Set a starting point if you want distances.");
        if(Load.Count==0)return Reply(From!=null&&loc.Success?$"Starting near {From.Value.Label}. What are we carrying?":"What are you selling? Try “I’ve got 100 SCU of RMC”.");
        if(Load.Count>1&&Load.Any(c=>c.Quantity==null))
            return Reply("How many SCU of "+Load.First(c=>c.Quantity==null).Good.Label+"? Say “change "+Load.First(c=>c.Quantity==null).Good.Label+" to 10 SCU”.");
        if(cost is decimal amount){
            var item=items.Count==1?Load.Find(c=>c.Good.Id==items[0].Good.Id):Load.Count==1?Load[0]:null;
            if(item==null)return Reply("Give me the cost for each commodity. Try “I paid 5000 per SCU for gold”.");
            if(total&&item.Quantity==null)return Reply("How many SCU did you buy? I need that before I can use a total cost.");
            Load[Load.IndexOf(item)]=item with{UnitCost=amount/(total?item.Units:1)};
        }
        if(Mode==SortTrade.Nearest&&From is not {Orbit:>0}){
            askingOrigin=true;Last=Array.Empty<Offer>();Selected=0;
            return Reply("Where are you starting from? I need a city, station or planet to find the closest buyer.");
        }
        if(items.Count==0&&!loc.Success&&!useLive&&!paid&&!remove&&!numbers&&Destination==""&&
            !has("sell|more|closest|closer|near|nearby|place|safer|safe|cities|risk|safest|price|report|recent|old|freshest|newest|latest|fresher|demand|take|offer|pay|worth|profit|margin|money|make|payout|earn|net|gross|total|option|choice|1|2|3|second|third|first|last|alternative|else|another|compare|next|instead|difference|how much|what would|how far|distance|how long|flight|eta|trip|best|highest|most|why|explain|station|buyer|who|recommend|anywhere|everywhere|filters|all|whole|everything|partial|refresh|repeat|again|nyx|stanton|pyro|route|faster|quickest|fastest|nearest|shortest|close|travel|update|route|new babbage|orison|levski|lorville|grimhex|show|better|where|fresh|stale"))
            return Reply("I missed that. Ask about price, demand, travel time or another buyer.");
        int previous=Selected;
        int priorPort=Last.ElementAtOrDefault(previous)?.Port.Id??-1;
        Rank(db,now);
        if(Last.Length==0){
            if(Whole)return Reply("I can’t confirm enough demand at one stop. Try “ignore demand” for price estimates.");
            if(Mode==SortTrade.Nearest)return Reply("No orbital distance available for those buyers. Try “highest price”.");
            if(Cities||Destination!=""||SystemFilter!=""||AvoidPyro)return Reply("No matching buyers with those limits. Try “clear filters”.");
            return Reply(Load.Count>1?"No single terminal lists this entire mix. Try removing one material.":"No sell reports for "+Load[0].Good.Label+" right now.");
        }
        bool compare=has("difference|compare|instead|next|other option|else|alternative|another|second|third");
        int index=has(@"third|(?:number|option|choice) 3")?2:has(@"second|(?:number|option|choice) 2")?1:
            has(@"first|(?:number|option|choice) 1")?0:has("next|else|alternative|another|other option")&&items.Count==0?previous+1:
            has("compare|difference")?1:0;
        bool detail=has("how far|distance|how long|eta|travel time|flight time|drive time|how old|age|when was|how fresh|why|how recent|explain|demand|how much|profit|margin|make|payout|earn|net|gross|per unit|per scu|repeat|again|can they take|is it safe|is that safe");
        if(detail&&!compare&&items.Count==0&&!has("first|option|number|choice|nearest|closer|ignore demand|enough demand|take it all|whole load|safer"))
            index=Math.Max(0,Array.FindIndex(Last,x=>x.Port.Id==priorPort));
        if(index>=Last.Length)return Reply(Last.Length==1?"I only have one match. Try “clear filters”.":"That’s the end of my shortlist. Try “first option”.",true);
        Selected=index;var q=Last[index];string portName=q.Port.Name;
        if(has("how far|distance|how long|eta|travel time|flight time|drive time")){
            if(q.GM==null){askingOrigin=true;return Reply(From is {Orbit:>0}?"No reported route to "+portName+".":"I need an origin. Try “I’m at Levski”.",true);}
            return Reply(q.GM==0?$"{portName} is in the same orbital region. I can’t time the last leg.":
                $"{portName} is about {q.GM:0.##} GM. Budget {q.Time}{(q.Crossing?", including a gate allowance":"")}, plus landing.",true);
        }
        if(has("is (?:it|that|this|there) safe|how risky"))
            return Reply(q.Port.CityTrade?"It’s a Stanton city terminal. I can’t see local threats.":"I can’t see local threats. Ask for somewhere safer to stick to Stanton cities.",true);
        if(has("how old|how fresh|how recent|when was|last updated|how reliable|trust that price"))
            return Reply($"{portName}, updated {q.AgeText}. {q.Demand}."+(q.GM==null?"":$" {q.Range}.")+(q.Old?" Check that price.":""),true);
        if(has("demand|can they take|can i sell it all|can they buy|will they take")&&!has("ignore demand|enough demand"))
            return Reply(q.Quotes.Length>1?$"{portName}. {q.Demand}. Check each material at the terminal.":
                q.Quotes[0].Demand>0?$"{portName} has estimated demand for {Money(q.Quotes[0].Demand)} SCU. Updated {q.AgeText}.":
                $"I can’t confirm demand at {portName}. I’d check before making the trip.",true);
        if(cost!=null||has("profit|margin|net|how much (?:will|would|do|can) (?:we|i) make|earn")){
            if(q.Margin==null){
                askingCost=Load.Count==1;
                return Reply($"That’s {Money(q.Gross)}{(q.PerUnit?" per SCU":" credits")} before costs. "+(askingCost?"What did you pay per SCU?":"Give me a cost for each material."),true);
            }
            var v=q.Margin.Value;
            return Reply($"{portName}. {(v<0?"Loss":"Profit")} of {Money(Math.Abs(v))}{(q.PerUnit?" per SCU":" credits")} before expenses."+
                (q.Short||!q.Full?" Assuming a full sale.":"")+(q.Old?" Old report.":""),true);
        }
        if(has("per scu|per unit")&&q.Quotes.Length==1)return Reply($"{portName} reports {Money(q.Quotes[0].Price)} per SCU. Updated {q.AgeText}.",true);
        if(has("worth it|worth the trip")){
            if(From is not {Orbit:>0})return Reply("I need your starting point to weigh the extra trip.",true);
            if(!q.Full||q.Old)return Reply($"I’d check {portName} before leaving. "+(q.Old?"The price is over a day old.":"Demand might not cover your load."),true);
            var alt=Offers(db,now).Where(x=>x.GM<q.GM&&x.Full&&!x.Old).OrderByDescending(x=>x.Gross).FirstOrDefault();
            if(alt!=null&&alt.Gross<q.Gross)return Reply($"You’d get {Money(q.Gross-alt.Gross)} more{(q.PerUnit?" per SCU":" credits")} than at {alt.Port.Name}, for {q.GM-alt.GM:0.#} extra GM.",true);
        }
        if(qty!=null&&items.Count==0&&!paid&&Load.Count==1&&q.Gross>0){
            string caveat=q.Short?" Demand looks short.":!q.Full?" Demand is uncertain.":q.Old?" Check that price first.":"";
            return Reply($"For {Money(Load[0].Units)} SCU, that’s {Money(q.Gross)} credits at {portName} if it all sells."+caveat,true);
        }
        if(has("why|explain")){
            var reason=Mode switch{
                SortTrade.Highest=>"It has the highest listed price.",SortTrade.Nearest=>"It’s the closest match by orbital distance.",
                SortTrade.Freshest=>"It has the newest report.",_=>q.Full?"I like the price and the demand looks good.":"It’s a price lead. Confirm the demand."
            };
            return Reply($"{portName}. {reason} Updated {q.AgeText}.",true);
        }
        return Pick(q,compare);
    }
}
