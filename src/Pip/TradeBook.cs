using System;
using System.Collections.Generic;
using System.Linq;
using static Pocket.TradeText;
using static Pocket.TradeLanguage;
namespace Pocket;

enum SortTrade { Best,Nearest,Highest,Freshest }
sealed record Cargo(Good Good,int? Quantity,decimal? UnitCost=null){
    public int Units=>Quantity??1;
    public string Summary=>(Quantity is int n?Money(n)+" SCU ":"")+Good.Label;
}
sealed record Watch(Good Good,decimal Target,string System,bool Cities,bool AvoidPyro,int? Quantity);
sealed record Offer(Port Port,Quote[] Quotes,decimal Gross,decimal? Margin,bool PerUnit,bool Full,bool Short,TimeSpan Age,double? GM,bool Crossing){
    public bool Old=>Age.TotalHours>=24;
    public string Value=>Money(Gross)+(PerUnit?" / SCU":" aUEC");
    public string Demand=>Short?"Partial load":Full?"Demand looks adequate":"Demand uncertain";
    public string Details=>string.Join("   ·   ",Quotes.Select(q=>q.Good.Label+"  "+Money(q.Price)+"/SCU   "+(q.Demand>0?Money(q.Demand)+" est. demand":"no demand forecast")));
    public string Range=>GM is double d?(d==0?"Same orbit":$"{d:0.##} GM")+(Crossing?" + gate":""):"Range unknown";
    // A planning estimate, not a drive readout. No estimate inside one orbital region.
    public double? Minutes=>GM is >0?GM.Value/.15/60+(Crossing?4:0):null;
    public string Time=>Minutes is double t?(t<1?"under a minute":t<1.5?"about one minute":$"about {Math.Round(t,MidpointRounding.AwayFromZero):0} minutes"):"";
    public string AgeText=>Age.TotalMinutes<1?"just now":Age.TotalHours<1?$"{(int)Age.TotalMinutes} min ago":
        Age.TotalDays<1?$"{(int)Age.TotalHours} hr ago":$"{(int)Age.TotalDays} day{(Age.TotalDays>=2?"s":"")} ago";
    public string Risk=>Port.Nqa?"No questions asked":Port.CityTrade?"Stanton city":Crossing?"System crossing":"";
}
sealed record TradeReply(string Text,Offer[] Rows,int Selected=0,bool List=true){
    public string Panel=>string.Join("\n",Rows.Take(3).Select((r,i)=>
        $"{(i==Selected?"›":" ")} {i+1}   {(r.Port.Name.Length>21?r.Port.Name[..20]+"…":r.Port.Name)}   {r.Value}   ·   {TradeText.Age(r.Age)}{(r.Old||!r.Full?"  !":"")}"));
}
sealed partial class TradeBook {
    public readonly List<Cargo> Load=new();
    public Watch? Target {get;private set;}
    public Origin? Manual {get;private set;}
    public Origin? From {get;private set;}
    public SortTrade Mode {get;private set;}
    public bool Cities {get;private set;}
    public bool AvoidPyro {get;private set;}
    public bool Whole {get;private set;}
    public string SystemFilter {get;private set;}="";
    public string Destination {get;private set;}="";
    public Offer[] Last {get;private set;}=Array.Empty<Offer>();
    public int Selected {get;private set;}
    public string Summary=>string.Join("   +   ",Load.Select(c=>c.Summary));
    public string Constraints=>string.Join("   ·   ",new[]{Mode switch{SortTrade.Nearest=>"Nearest",SortTrade.Highest=>"Top price",SortTrade.Freshest=>"Freshest",_=>"Best fit"},
        SystemFilter,Destination,Cities?"Stanton cities":"",AvoidPyro?"Avoid Pyro":"",Whole?"Full load":""}.Where(x=>x.Length>0));
    public string WatchText=>Target is Watch w?$"{w.Good.Label} ≥ {Money(w.Target)} / SCU"+(w.Cities?" · City":w.System!=""?" · "+w.System:w.AvoidPyro?" · No Pyro":""):"";
    static bool Eligible(Port p,string system,bool city,bool avoid)=>
        (!city||p.CityTrade)&&(!avoid||p.System!="Pyro")&&(system==""||p.System==system);
    public TradeReply? CheckWatch(Market data,DateTimeOffset now){
        if(Target is not Watch w||now-data.Fetched>TimeSpan.FromMinutes(35))return null;
        var hit=data.Buyers.Values.Select(r=>r.GetValueOrDefault(w.Good.Id)).OfType<Quote>()
            .Where(q=>Eligible(q.Port,w.System,w.Cities,w.AvoidPyro)&&q.Price>=w.Target&&now-q.Updated<TimeSpan.FromHours(24)
                &&q.Demand>=(w.Quantity??1)).OrderByDescending(q=>q.Price).FirstOrDefault();
        if(hit==null)return null;
        Target=null;
        return new($"Your {w.Good.Label} alert. {hit.Port.Name} reports {Money(hit.Price)} per SCU. Check demand before you go.",Array.Empty<Offer>(),0,false);
    }
    IEnumerable<Offer> Offers(Market db,DateTimeOffset now){
        if(Load.Count==0)yield break;
        foreach(var quotes in db.Buyers.Values){
            var port=quotes.Values.First().Port;
            if(!Eligible(port,SystemFilter,Cities,AvoidPyro))continue;
            if(Destination!=""&&!new[]{port.Name,port.Area,port.City}.Any(s=>Key(s)==Key(Destination)))continue;
            if(!Load.All(c=>quotes.ContainsKey(c.Good.Id)))continue;
            var rows=Load.Select(c=>quotes[c.Good.Id]).ToArray();
            bool full=Load.All(c=>quotes[c.Good.Id].Demand>=c.Units);
            bool partial=Load.Any(c=>quotes[c.Good.Id].Demand>0&&quotes[c.Good.Id].Demand<c.Units);
            if(Whole&&!full)continue;
            decimal gross=Load.Sum(c=>quotes[c.Good.Id].Price*c.Units);
            decimal? margin=Load.All(c=>c.UnitCost!=null)?gross-Load.Sum(c=>c.UnitCost!.Value*c.Units):null;
            yield return new(port,rows,gross,margin,Load[0].Quantity==null,full,partial,now-rows.Min(q=>q.Updated),
                db.Distance(From,port),From is Origin pos&&port.System!=pos.System);
        }
    }
    // Discount uncertainty and travel burden only in best-fit mode. Never change the displayed price.
    static double Score(Offer x){
        double demand=x.Short?.3:x.Full?1:.69;
        double age=Math.Max(.47,1/(1+Math.Max(0,x.Age.TotalHours)/150));
        double travel=1/(1+(x.GM??45)/500+(x.Crossing?.09:0));
        return (double)x.Gross*demand*age*travel;
    }
    public bool Rebase(Market db,LocalFix? fix,DateTimeOffset now){
        var next=Manual??db.Locate(fix);
        if(next==From)return false;
        From=next;
        if(Load.Count==0||Load.Count>1&&Load.Any(x=>x.Quantity==null))return false;
        Rank(db,now);
        if(Mode==SortTrade.Nearest&&From is not {Orbit:>0})askingOrigin=true;
        return true;
    }
    public void Rank(Market db,DateTimeOffset now){
        var options=Offers(db,now);
        Last=(Mode switch{
            SortTrade.Highest=>options.OrderByDescending(x=>x.Gross).ThenBy(x=>x.Age),
            SortTrade.Nearest=>options.Where(x=>x.GM.HasValue).OrderBy(x=>x.GM).ThenByDescending(x=>From is Origin o&&(Key(x.Port.City)==Key(o.Label)||Key(x.Port.Name)==Key(o.Label))).ThenBy(x=>x.Crossing).ThenByDescending(Score),
            SortTrade.Freshest=>options.OrderBy(x=>x.Age),
            _=>options.OrderByDescending(Score)
        }).ThenBy(x=>x.Port.Name,StringComparer.Ordinal).Take(3).ToArray();
        Selected=0;
    }
    TradeReply Reply(string text,bool display=false)=>new(text,display?Last:Array.Empty<Offer>(),Selected,display);
    TradeReply Pick(Offer q,bool compare=false){
        string suffix=q.Short?" They may only take part of it.":!q.Full?" Demand is uncertain.":"";
        if(q.Old)suffix=$" That report is {(int)q.Age.TotalDays} day{(q.Age.TotalDays>=2?"s":"")} old."+suffix;
        string where=q.Port.Name+", "+q.Port.System;
        string lead=Selected>0?"Another option is ":Mode switch{
            SortTrade.Highest=>"Top price is at ",SortTrade.Nearest=>q.GM==0?"Right in your orbit, ":"Closest route I found is ",SortTrade.Freshest=>"Freshest report is from ",_=>Cities?"I’d stick with ":"I’d try "};
        var amount=q.PerUnit?Money(q.Gross)+" per SCU":Money(q.Gross)+(q.Full?" credits":" if they take it all");
        if(q.GM==0&&Mode==SortTrade.Nearest&&Selected==0&&From is Origin here&&
            (Key(here.Label)==Key(q.Port.City)||Key(here.Label)==Key(q.Port.Name))){
            lead="You’re already near ";where=q.Port.Name;
        }
        string difference="";
        if(compare&&Selected>0&&suffix.Length<35){
            decimal diff=q.Gross-Last[0].Gross;
            difference=diff==0?" Same offer.":$" That’s {Money(Math.Abs(diff))} {(diff>0?"more":"less")}.";
        }
        return Reply(lead+where+". "+amount+"."+difference+suffix,true);
    }
    void FiltersOff(){
        SystemFilter=Destination="";Cities=AvoidPyro=Whole=false;Mode=SortTrade.Best;
    }
}
