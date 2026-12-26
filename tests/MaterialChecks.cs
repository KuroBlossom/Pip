#if TESTING
using System;
using System.Linq;
namespace Pocket;
static class MaterialChecks {
    public static void Run(Market db,DateTimeOffset now,Action<string> print){
        var book=new TradeBook();
        var origin=new LocalFix("Stanton","Stanton|Stanton2|Crusader|Orison");
        TradeReply Say(string q,TradeHearing? heard=null){
            var r=book.Ask(db,q,origin,now,heard);
            print($"{q} => {r.Text} [{book.Summary}]");return r;
        }
        void Check(bool ok,string why){
            if(!ok)throw new Exception("Material check: "+why);
        }
        foreach(var (given,want) in new[]{("are em sea","rmc"),("our em see","rmc"),("see mats","cmat"),
                ("quanta nium","quantainium"),("quantainuim","quantainium"),("larant ie","laranite"),
                ("laranight","laranite"),("had a night","hadanite"),("coppper","copper"),
                ("titanum","titanium"),("bex a light","bexalite"),("raw quantanium","quantainium raw"),
                ("coppper ore","copper ore"),("laranite ore","laranite raw"),("medical suplies","medical supplies")}){
            book=new();
            Say("Pip where's the closest place to sell 42 SCU of "+given+" right now?");
            Check(book.Load.Count==1&&book.Load[0].Good.Id==db.Goods[want].Id&&book.Load[0].Quantity==42&&book.Mode==SortTrade.Nearest,given);
        }
        book=new();
        var shortName=Say("Pip, who buys quant?");
        Check(shortName.Text.Contains("Quantainium")&&shortName.Text.Contains("Quantum Fuel")&&book.Load.Count==0,"partial name");
        Say("first");Check(book.Load.Single().Good.Name=="Quantainium","partial resolution");
        Say("new trip");Say("I have 21 SCU of bex");
        Check(book.AwaitingMaterial(now)&&book.Load.Count==0,"short name");
        Say("yes");Check(book.Load.Single() is {Good.Code:"BEXA",Quantity:21},"one option");
        Say("new trip");Say("Where can I sell R N C?");
        Check(book.AwaitingMaterial(now)&&book.Load.Count==0,"misheard letters");
        Say("yes");Check(book.Load.Single().Good.Code=="RMC","confirmed letters");
        Say("new trip");Say("sell raw aranite");Say("Laranite");
        Check(book.Load.Single().Good.Id==db.Goods["laranite raw"].Id,"preserve grade");
        Say("new trip");
        Say("sell 27 SCU of gold");
        var prompt=Say("where's the closest place to sell 80 SCU of aranite in Stanton");
        Check(prompt.Text.Contains("Laranite")&&prompt.Text.Contains("Taranite")&&book.Load.Single().Good.Code=="GOLD"&&book.SystemFilter=="","ask without mutation");
        Say("yes");Check(book.AwaitingMaterial(now),"ambiguous yes");
        Say("Laranite");
        Check(book.Load.Single() is {Quantity:80,Good.Code:"LARA"}&&book.Mode==SortTrade.Nearest&&book.SystemFilter=="Stanton","resolved context");
        Say("No I meant Taranite");
        Check(book.Load.Single() is {Quantity:80,Good.Code:"TARA"}&&book.Mode==SortTrade.Nearest,"post-answer correction");
        Say("watch gold above 999999");
        var previous=book.Target;
        Say("watch titanum above 989898");Check(book.Target==previous&&book.AwaitingMaterial(now),"guard watch");
        Say("no");Check(!book.AwaitingMaterial(now)&&book.Target==previous,"decline");
        Say("watch titanum above 989898");Say("yeah");
        Check(book.Target is {Good.Code:"TITA",Target:989898},"confirmed watch");
        Say("watch unlistedstuff above 777777");Check(book.Target?.Target==989898,"unknown watch never falls back");
        Say("new trip");
        Say("I have 32 SCU of are em sea and 8 SCU of aranite");
        Check(book.Load.Count==0&&book.AwaitingMaterial(now),"mixed prompt");
        Say("I meant gold");
        Check(book.Load.Count==2&&book.Load[0] is {Quantity:32,Good.Code:"RMC"}&&book.Load[1] is {Quantity:8,Good.Code:"GOLD"},"mixed cargo");
        Say("new trip");Say("sell laranite",new(new[]{"sell taranite","watch gold above 5000"},Array.Empty<string>()));
        Check(book.Load.Count==0&&book.AwaitingMaterial(now),"Windows alternatives");
        Say("the second one");Check(book.Load.Single().Good.Code=="TARA"&&book.Target==null,"second material");
        Say("sell 99 SCU of gold",new(Array.Empty<string>(),new[]{"gold"}));
        Check(book.AwaitingMaterial(now),"weak material");
        now=now.AddSeconds(36);Say("yes");
        Check(book.Load.Single().Good.Code=="TARA","expired");
        Say("sell 20 SCU of unobtainium");Say("gold");
        Check(book.Load.Single() is {Good.Code:"GOLD",Quantity:20},"retry unknown");
        Say("sell raw medical supplies");Check(book.Load.Single().Good.Code=="GOLD","grade guard");
        Say("sell rmc",new(new[]{"sell are em see","sell 5 scu of iron","sell our em see"},new[]{"sell"}));
        Check(!book.AwaitingMaterial(now)&&book.Load.Single().Good.Code=="RMC","equivalent sounds");
        foreach(string q in new[]{"Anything closer?","How much is that?","what about Nyx","somewhere safer","How old is that report?","highest price","show demand","one stop","what about the second one","clear filters","no Pyro","what am I carrying","can they take it all","sell it all","where am I","use my location","what about in Orison"}){
            book.Ask(db,q,origin,now);
            Check(!book.AwaitingMaterial(now)&&book.Load.Single().Good.Code=="RMC","non-material "+q);
        }
        foreach(var good in db.Goods.Values.DistinctBy(g=>g.Id)){
            string exact=TradeText.Key(good.Name);
            if(exact.Any(char.IsDigit))continue;
            book=new();
            book.Ask(db,"Where can I sell "+exact+"?",origin,now);
            Check(!book.AwaitingMaterial(now)&&book.Load.Count==1&&book.Load[0].Good.Id==good.Id,"exact name "+exact);
        }
        print("Material resolution and context checks passed.");
    }
}
#endif
