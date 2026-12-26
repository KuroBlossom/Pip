#if TESTING
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
namespace Pocket;
static class BanterChecks {
    static void Expect(bool pass,string key){if(!pass)throw new InvalidOperationException(key);}
    static void PilotNames(){
        var legacy=Profile.Parse("{\"Pilots\":[{\"Speech\":2}]}");
        Expect(legacy.Current.PilotName==""&&legacy.Current.Address("Hi, {name}.")=="Hi, pilot.","unnamed existing profile");
        Expect(Mind.CleanPilotName("  \t\u202e  ")==""&&Mind.CleanPilotName(null)=="","empty name");
        Expect(Mind.CleanPilotName(new string('a',23)+"🚀")==new string('a',23),"safe length");
        const string pilot="Éli O’Neil-7";
        legacy.Current.PilotName="  Éli  \nO’Neil-7\u202e ";
        var p=Profile.Parse(JsonSerializer.Serialize(legacy));
        var b=new Brain(p);var m=b.M;var talk=new Speech();
        Expect(m.PilotName==pilot,"name cleanup and save");
        foreach(var trust in new[]{.05,.5,.95}){
            m.Trust=trust;talk.Clear();
            Expect(talk.Choose(b,Event.Hello)?.Contains(pilot)==true,"named greeting");
        }
        b.Step(2);
        Expect(talk.Choose(b,Event.CheckIn)?.Contains(pilot)==false,"name cooldown");
        b.Step(200);m.PilotName="Nova";
        Expect(talk.Choose(b,Event.CheckIn)?.Contains("Nova")==true,"new name");
        foreach(var ev in Enum.GetValues<Event>().Where(ev=>Dialogue.Priority(ev)>=3)){
            string? alert=new Speech().Choose(b,ev);
            Expect(alert!=null&&!alert.Contains("Nova")&&!alert.Contains("{name}"),"unmodified warning "+ev);
        }
        m.Speech=Talk.Alerts;Expect(new Speech().Choose(b,Event.Hello)==null,"alerts only");
        m.Speech=Talk.Off;Expect(new Speech().Choose(b,Event.CheckIn)==null,"face only");
        m.Speech=Talk.NonVerbose;Expect(new Speech().Choose(b,Event.CheckIn)=="Right here, Nova.","direct voice reply");
        m.Sayings=new[]{"See you later, {name}."};
        var lines=new Remarks();
        Expect(Enumerable.Range(0,13).Any(_=>lines.Pick(m)=="See you later, Nova."),"custom token");
        m.PilotName="";m.Speech=Talk.Verbose;
        Expect(m.Address("Hi, {name}.")=="Hi, pilot."&&!new Speech().Choose(b,Event.Hello)!.Contains("Nova"),"clear name");
    }
    public static void Check(){
        PilotNames();
        var all=Repertoire.All;
        var deck=new Repertoire();
        var events=Enum.GetValues<Event>();
        foreach(var e in events)Expect(all.ContainsKey(e.ToString()),"missing deck "+e);
        foreach(var v in Enum.GetValues<Voice>())Expect(all.ContainsKey("Fury"+v)&&all.ContainsKey("Quiet"+v),"missing voice "+v);
        foreach(var (key,lines) in all){
            Expect(lines.All(s=>s.Length>0&&s.Length<=80&&!s.Contains('—')),key+" length");
            var items=Enumerable.Range(0,lines.Length).Select(_=>deck.Pick(key)).ToArray();
            Expect(items.Distinct().Count()==lines.Length&&items.All(t=>lines.Contains(t)),key+" shuffle");
            Expect(deck.Pick(key)!=items.Last(),key+" boundary");
        }
        var words=all.Values.SelectMany(s=>s).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var stock=Dialogue.Stock().Concat(Remarks.Stock()).Concat(events.Select(Brief.Line).OfType<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var count=stock.Concat(words).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var b=new Brain(new Profile());var m=b.M;double trust=m.Trust,sensitivity=m.Sensitivity;
        b.Act(Event.Bump);Expect(!m.Annoyed,"first");
        b.Step(10);b.Act(Event.Bump);Expect(m.Annoyed&&!m.Furious&&all["ShortFuse"].Contains(Dialogue.Line(Event.Bump,b,1)),"second");
        b.Step(20);b.Act(Event.Bump);
        Expect(m.Furious&&b.Expression==Face.Fuming&&m.Sensitivity>sensitivity&&m.Trust>=trust,"third");
        Expect(all["Fury"+m.Voice].Contains(Dialogue.Line(Event.Bump,b,2)),"voice");
        foreach(var mode in new[]{Talk.Off,Talk.NonVerbose,Talk.Alerts}){
            m.Speech=mode;Expect(new Speech().Choose(b,Event.Bump)==null&&b.Expression==Face.Fuming,"quiet");
        }
        b.Step(24);Expect(b.Expression==Face.Sulk,"sulk");
        var saved=Profile.Parse(JsonSerializer.Serialize(b.P));
        Expect(saved.Current.Frustration==m.Frustration&&saved.Current.Sensitivity==m.Sensitivity,"persistence");
        var chill=new Brain(saved);chill.Step(10000);Expect(chill.M.Frustration==0&&chill.MakePeace,"time");
        saved.Current.Frustration=3;saved.Current.LastSeen=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-10000;
        Expect(new Brain(saved).M.Frustration==0,"offline");
        var angry=m.Frustration;b.Act(Event.Snack);Expect(b.CareLanded&&m.Frustration<angry&&all["MadFood"].Contains(Dialogue.Line(Event.Snack,b,0)),"snack");
        var fed=m.Frustration;b.Act(Event.Snack);Expect(m.Frustration==fed&&!b.CareLanded,"care cooldown");
        b.Step(30);b.Act(Event.Land);Expect(m.Frustration<fed&&b.WasAnnoyed,"calm");
        for(int i=1;i<=6;i++){b.Step(30+20*i);b.Act(Event.Land);}
        Expect(m.Frustration==0&&m.Sensitivity<sensitivity&&m.Trust>=trust,"soft streak");
        File.WriteAllText("../hud-review/dialogue-checks.txt",$"{count} distinct lines ({stock.Length} existing + {count-stock.Length} distinct additions from {words.Length} new lines), {all.Count} decks, {events.Length} events. Mood, persistence, cooling, care, shuffle & mute passed.");
    }
}
#endif
