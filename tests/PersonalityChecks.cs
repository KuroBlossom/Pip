#if TESTING
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
namespace Pocket;
static class PersonalityChecks {
    static void Require(bool ok,string note){if(!ok)throw new Exception(note);}
    public static void Check(){
        var p=Profile.Parse(@"{""Size"":152,""X"":71,""Y"":92,""Theme"":4,""Nerve"":0.38,""Trust"":0.7,""Associations"":[0.2,0,0,0,0,0,0,0,0,0]}");
        Require(p.Current.Nerve==.38&&p.Current.Trust==.7&&p.Size==152&&p.X==71&&p.Current.Associations[0]==.2,"Legacy preferences");
        var b=new Brain(p);
        b.Act(Event.Bump);b.Act(Event.Bump);b.Act(Event.Bump);b.Act(Event.Approach);
        Require(b.Expression==Face.Brace,"Landing fear");
        double old=p.Current.Landing;var voice=p.Current.Voice;
        var copy=Profile.Parse(JsonSerializer.Serialize(p));
        Require(copy.Current.Landing==old&&copy.Current.Seed==b.M.Seed,"Save and reload");
        for(int j=0;j<6;j++)b.Act(Event.Land);
        Require(b.M.Landing>.8,"Landing confidence");
        b.Act(Event.Approach);Require(b.Expression==Face.Snug,"Landing relief");
        var voices=new HashSet<string>();
        foreach(Voice v in Enum.GetValues<Voice>()){
            b.M.Voice=v;
            voices.Add(Dialogue.Line(Event.Bump,b,0));
            foreach(Event e in Enum.GetValues<Event>()){
                var line=Dialogue.Line(e,b,0);Require(line.Length>2&&line.Length<90,"Missing line "+e);
                var box=new Balloon(line,Dialogue.Priority(e),15,1);
                Require(box.Height<138&&box.Width<272,"Oversized line "+line);
            }
        }
        Require(voices.Count==5,"Unique voices");
        var speech=new Speech();b.M.Speech=Talk.Alerts;
        Require(speech.Choose(b,Event.Pat)==null,"Alerts only");
        Require(speech.Choose(b,Event.Shields)!=null,"Warning");
        b.M.Speech=Talk.Verbose;
        Require(speech.Choose(b,Event.Gain)==null&&speech.Choose(b,Event.Shields)==null,"Suppression");
        Require(speech.Choose(b,Event.Lost)!=null,"Emergency overrides");
        b.M.Speech=Talk.Off;Require(speech.Choose(b,Event.Missile)==null,"Muted");
        foreach(int left in new[]{0,-1920})foreach(int x in new[]{10,1720})foreach(int y in new[]{10,874}){
            var loc=Pet.Anchor(new System.Drawing.Rectangle(left,0,1920,1010),new System.Drawing.Rectangle(left+x,y,184,126),298,90);
            Require(loc.x>=left&&loc.x+298<=left+1920&&loc.y>=0&&loc.y+90<=1010&&loc.below==(y<100)&&loc.tip>0&&loc.tip<1,"Placement");
        }
        Checks();
    }
    static Sample Base()=>new Sample{HasPilot=true,HasFlight=true,Shield=1,Ship=.6f,Hydrogen=.5f,Health=1,Oxygen=1,Hunger=1,Thirst=1,
        Balance=90000,Crime=0,Intox=0,Altitude=200,HasLocation=true,Place="A",Sequence=1};
    static void Checks(){
        void Transition(Event expected,Sample sample){
            var a=new Reactions();a.Read(Base(),0);sample.Sequence=2;
            var actual=a.Read(sample,1);Require(expected==actual,expected+" got "+actual);
            Require(a.Read(sample,2)==null,"Duplicate "+expected);
        }
        Transition(Event.Critical,Base() with{Ship=.12f});Transition(Event.Repair,Base() with{Ship=.88f});
        Transition(Event.LowFuel,Base() with{Hydrogen=.11f});Transition(Event.Hit,Base() with{Hit=true});
        Transition(Event.Refill,Base() with{Hydrogen=.57f});Transition(Event.Strain,Base() with{G=9});
        Transition(Event.Low,Base() with{Altitude=32,Speed=131});Transition(Event.Pyro,Base() with{Pyro=true});
        Transition(Event.Crime,Base() with{Crime=2});Transition(Event.Gain,Base() with{Balance=170000});Transition(Event.Spend,Base() with{Balance=12000});
        Transition(Event.Hungry,Base() with{Hunger=.18f});Transition(Event.Thirsty,Base() with{Thirst=.18f});Transition(Event.Tipsy,Base() with{Intox=1});
        Transition(Event.Health,Base() with{Health=.22f});Transition(Event.Approach,Base() with{GearDown=true});
        var r=new Reactions();r.Read(Base(),0);r.Read(Base() with{Sequence=2,Hit=true},1);r.Read(Base() with{Sequence=3},1.3);
        Require(r.Read(Base() with{Sequence=4,Hit=true},1.8)==Event.Barrage,"Sustained hit");
        Require(r.Read(Base() with{Sequence=5},20)==Event.Recovered,"Recover");
        r.Read(Base() with{Sequence=6,Place="B"},30);
        Require(r.Read(Base() with{Sequence=7},40)==Event.Home,"Familiar place");
        r.Read(Base() with{Sequence=8,Quantum=true},46);
        Require(r.Read(Base() with{Sequence=9,Quantum=true},80)==Event.Cruise,"Long jump");
        Require(r.Read(Base() with{Sequence=10,Quantum=true},82)==null,"No repeated nap");
        r=new Reactions();r.Read(Base(),0);
        Require(r.Read(Base() with{Sequence=2,Ship=null,Balance=0,Hydrogen=null},5)==null,"Missing value");
        Require(r.Read(Base() with{Sequence=3},6)==null,"Restored value");
    }
    public static void Preview(string folder){
        var png=Proof.Render(906,248,dc=>{
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10,19,29)),null,new Rect(0,0,906,248));
            var b=new Brain(new Profile());
            var portraits=new Portrait(b);
            Voice[] voices={Voice.Deadpan,Voice.Guardian,Voice.Daredevil};

            for(int k=0;k<3;k++){
                b.M.Voice=voices[k];b.M.Landing=.5;
                var text=Dialogue.Line(Event.Bump,b,0);
                var bubble=new Balloon(text,2,16,1,257);
                int center=151+k*302;
                dc.PushTransform(new TranslateTransform(center-bubble.Width/2,99-bubble.Height));
                bubble.Draw(dc);dc.Pop();
                dc.PushTransform(new TranslateTransform(center-104,86));
                dc.PushTransform(new ScaleTransform(.81,.81));portraits.Paint(dc,.78,b.AfterBump,.75,0);dc.Pop();dc.Pop();
                var name=new FormattedText(voices[k].ToString(),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),14,new SolidColorBrush(Color.FromRgb(174,198,210)),1);
                dc.DrawText(name,new Point(center-name.Width/2,207));
            }
        });
        File.WriteAllBytes(Path.Combine(folder,"personalities.png"),png);
    }
}
#endif
