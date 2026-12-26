#if TESTING
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace Pocket;

static class HudChecks {
    static void CheckThat(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Packet(Sample s,Reactions r){
        if(s.Sequence==1)CheckThat(s.GameTime==1000&&s.Decoys==6&&s.Noise==2&&s.Tracked&&s.Job?.Total==4&&s.Boost==.5f&&s.Breathable==true,"sensor decode");
        if(s.Sequence==3)CheckThat(r.Panel?.Value=="READY","alignment decode");
        if(s.Sequence==4)CheckThat(r.Panel?.Value=="01:24"&&r.Panel?.Target=="ArcCorp"&&s.Jump.Distance==18765432123d&&r.Panel?.Detail=="18.77 GM left","ETA and double distance");
        if(s.Sequence==6)CheckThat(r.Panel?.Label=="ELAPSED","missing ETA");
        if(s.Sequence==7)CheckThat(r.Panel?.Value=="00:10"&&r.Panel?.Final==true,"countdown");
        if(s.Sequence==8)CheckThat(r.Panel==null&&r.Detail?.Contains("QUANTUM")==true,"early stop");
        if(s.Sequence==4)CheckThat(r.Mission?.AfterJump==912&&r.Mission?.Cargo==true,"mission ETA");
        if(s.Sequence==12)CheckThat(r.Mission?.Job.Objective=="Deliver 3/5 boxes to Area18"&&r.Detail=="OBJECTIVES   2 / 4","objective counts");
        if(s.Sequence==13)CheckThat(r.Detail=="CONTRACT   05:00 LEFT","retained deadline");
    }
    public static void Check(){
        var turn=Impression.Read(new Sample{Heading=1,GameTime=1100,HasFlight=true},new Sample{Heading=359,GameTime=1000,HasFlight=true},null);
        CheckThat(Math.Abs(turn.Turn-.2)<.01,"heading wrap");
        var drink=Impression.Read(new Sample{Thirst=.05f},null,null);
        CheckThat(drink.Thought(Voice.Dreamer,0)?.value?.Contains("5%")==true,"contextual check-in");
        var nav=new Navigator();
        var a=new Drive(DriveState.Aligning,.9f,.4f,"MIC-L1",null,null);
        var ready=a with{Calibration=1,Spool=1};
        var start=ready with{State=DriveState.Traveling,Eta=80,Distance=1.23e10};
        var idle=a with{State=DriveState.Idle};
        CheckThat(nav.Read(a,0)==null&&nav.Panel?.Value=="40%","calibration progress");
        CheckThat(nav.Read(ready,1)==Event.Aligned&&nav.Read(ready,2)==null,"aligned once");
        CheckThat(nav.Read(start,3)==null&&nav.Panel?.Value=="01:20"&&nav.Panel?.Progress==0,"jump start");
        CheckThat(nav.Read(start with{Eta=29.2f,Distance=1.23e9},54)==Event.Near&&nav.Panel?.Value=="00:30"&&nav.Panel?.Progress==90,"near");
        CheckThat(nav.Read(start with{Eta=31},55)==null&&nav.Read(start with{Eta=28},56)==null,"no duplicate");
        CheckThat(nav.Read(start with{Eta=null,Distance=null},57)==null&&nav.Panel?.Label=="ELAPSED"&&nav.Panel?.Value=="00:54"&&nav.Panel?.Progress==-1,"no false ETA");
        CheckThat(nav.Read(start with{Eta=9.9f},73)==Event.Final&&nav.Panel?.Final==true&&nav.Read(start with{Eta=9},74)==null,"final once");
        CheckThat(nav.Read(idle,83)==Event.Drop&&nav.Panel==null&&nav.Summary?.EndsWith("01:20")==true,"exit");
        CheckThat(nav.Read(start with{Eta=7},86)==Event.Final,"short jump");
        CheckThat(nav.Read(default,88)==null&&nav.Panel==null,"telemetry loss");
        CheckThat(nav.Read(start with{Eta=null},93)==null&&nav.Panel?.Label=="TRACKED"&&nav.Panel?.Progress==-1,"joined late");
        CheckThat(nav.Read(idle,96)==Event.Drop&&nav.Summary=="TRACKED   00:03","partial duration");
        CheckThat(HudText.Time(3700)=="1:01:40","time units");
        foreach(var (meters,label) in new (double,string)[]{
            (0,"0 m"),(999,"999 m"),(1000,"1 km"),(12020,"12.02 km"),(999990,"999.99 km"),
            (1e6,"1 MM"),(4e6,"4 MM"),(175420000,"175.42 MM"),(999999999,"1 GM"),
            (1e9,"1 GM"),(3.72e9,"3.72 GM"),(1e12,"1 TM"),(2e15,"2 PM")})
            CheckThat(HudText.Range(meters)==label,"distance "+meters+" became "+HudText.Range(meters));
        CheckThat(TinySpeaker.Expand("1 MM left")=="one megameter left"&&
            TinySpeaker.Expand("3.72 GM left")=="three point seven two gigameters left"&&
            TinySpeaker.Expand("420 km")=="four hundred twenty kilometers","spoken units");
        CheckThat(TinySpeaker.Expand("ETA 02:07   ·   5 MM left")=="two minutes, seven seconds to go, five megameters left","spoken distance and time");
        var b=new Brain(Profile.Parse(@"{""Theme"":0,""Style"":0,""Size"":184}"));
        b.Act(Event.Jump);b.Act(Event.Land);b.Act(Event.Land);b.Act(Event.Land);
        CheckThat(Dialogue.Line(Event.Land,b,0).Contains("3 smooth"),"memory");
        var copy=Profile.Parse(JsonSerializer.Serialize(b.P));
        CheckThat(copy.Current.SmoothStreak==3&&copy.Current.Jumps==1,"counter persistence");
        b.Act(Event.Bump);CheckThat(b.M.SmoothStreak==0,"streak resets");
        PreferenceChecks.Check();MemoryChecks.Check();
        b.M.Speech=Talk.Alerts;
        var speech=new Speech();
        CheckThat(speech.Choose(b,Event.Near)==null&&speech.Choose(b,Event.Final)!=null,"alerts only");
        CheckThat(speech.Choose(b,Event.Missile)!=null&&speech.Choose(b,Event.Final)==null,"urgent override");
        var s=new Sample{HasPilot=true,HasFlight=true,Sequence=1,HasLocation=true,Movement=1,Temperature=15,Radiation=0,
            Breathable=true,BoostCritical=false,Shield=1,Speed=90,Decoys=5,Noise=2,Armistice=true,Coupled=true,Shaker=0,
            Hunger=.3f,Thirst=.3f,Health=.5f,Pulse=74,Tracked=true,Job=new Contract("A",1,4,1000000),GameTime=1};
        void Transition(Event e,Sample now,Sample? before=null){
            var r=new Reactions();r.Read(before??s,0);
            var got=r.Read(now with{Sequence=2},5);
            CheckThat(got==e,e+" got "+got);
        }
        Transition(Event.Doors,s with{DoorsOpen=true},s with{Landed=true});
        Transition(Event.Flares,s with{Decoys=3});Transition(Event.Flares,s with{Noise=0});
        Transition(Event.Boost,s with{BoostCritical=true});Transition(Event.Stall,s with{Shaker=.7f});
        Transition(Event.Air,s with{Breathable=false});Transition(Event.Rads,s with{Radiation=.1f});
        Transition(Event.Extreme,s with{Temperature=-80});Transition(Event.Pulse,s with{Pulse=155});
        Transition(Event.Board,s with{Craft="test"},s with{HasFlight=false});
        Transition(Event.Mining,s with{Operator=7});Transition(Event.Drift,s with{Coupled=false});
        Transition(Event.Close,s with{Proximity=true});ShipChecks.Check();
        Transition(Event.Healed,s with{Health=.88f});Transition(Event.Drink,s with{Thirst=.49f});Transition(Event.Eat,s with{Hunger=.75f});
        Transition(Event.Unsafe,s with{Armistice=false});Transition(Event.Zone,s,s with{Armistice=false});
        Transition(Event.Eva,s with{Movement=2});Transition(Event.Gravity,s,s with{Movement=2});
        Transition(Event.Objective,s with{Job=new Contract("A",2,4,1000000)});
        Transition(Event.Missile,s with{Missile=true,Decoys=0,Jump=start with{Eta=6},Quantum=true});
        var sequence=new Reactions();sequence.Read(s,0);
        CheckThat(sequence.Read(s with{Sequence=2,Job=null,GameTime=700010},5)==Event.Deadline,"5 min");
        CheckThat(sequence.Read(s with{Sequence=3,Job=null,GameTime=800000},6)==null,"no duplicate deadline");
        CheckThat(sequence.Read(s with{Sequence=4,Job=null,GameTime=940001},7)==Event.Deadline,"1 min");
        sequence=new Reactions();sequence.Read(s,0);
        CheckThat(sequence.Read(s with{Sequence=2,Shield=0,Hit=true},1)==Event.Shields,"shield drop");
        CheckThat(sequence.Read(s with{Sequence=3,Shield=.27f},6)==Event.Restored,"shield recovery");
        CheckThat(sequence.Read(s with{Sequence=4,Shield=.32f},7)==null,"no duplicate recovery");
        Console.WriteLine("Navigation, profile and sensor checks passed.");
    }
    public static void Preview(string folder){
        var view=new Portrait(new Brain(new Profile()));
        var sample=Proof.Render(1212,364,dc=>{
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(16,44,58),Color.FromRgb(6,17,28),58),null,new Rect(0,0,1212,364));
            for(int i=0;i<3;i++){
                string text=i==0?"Hi… I’m Pip.":i==1?"I’ll keep the cargo brief handy.":"Eyes up. I’ve got the job details.";
                Route? trip=i==2?new Route("ArcCorp",HudText.Range(175420000)+" left","ETA","00:09",92,true):null;
                MissionView? card=i==0?null:new MissionView(new("a",i==1?0:1,3,100000,"Local freight",i==1?"Collect 16 SCU of medical supplies.":"Deliver 16 SCU of medical supplies to Area18."),true,i==1?1560:874,i==2?865:null);
                var panel=new Balloon(text,2,16.48,1,366,trip,null,card);
                double center=202+i*404;
                dc.PushTransform(new TranslateTransform(center-panel.Width/2,230-panel.Height));
                panel.Draw(dc);dc.Pop();
                dc.PushTransform(new TranslateTransform(center-102,213));dc.PushTransform(new ScaleTransform(.8,.8));
                view.LookY=-.3;view.Paint(dc,2.8,i==0?Face.Shy:i==1?Face.Tally:Face.Brave,i==0?.84:1.82,0);
                dc.Pop();dc.Pop();
            }
        });
        File.WriteAllBytes(Path.Combine(folder,"mission.png"),sample);
        var png=Proof.Render(1128,258,dc=>{
            var wash=new LinearGradientBrush(Color.FromRgb(26,55,62),Color.FromRgb(8,20,31),34);
            dc.DrawRectangle(wash,null,new Rect(0,0,1128,258));
            for(int i=0;i<3;i++){
                var line=i==0?"I call the window seat.":i==1?"Almost there, pilot!":"Shields are charging again.";
                var route=i==1?new Route("ArcCorp",HudText.Range(175420000)+" left","ETA","00:09",92,true):(Route?)null;
                var panel=new Balloon(line,2,16.48,1,route.HasValue?333:302,route,i==2?"SHIELDS   28%":null);
                double center=257+376*i;
                panel.Tail=panel.Width-96;
                dc.PushTransform(new TranslateTransform(center-panel.Tail,141-panel.Height));
                panel.Draw(dc);dc.Pop();
                view.LookX=i==1?-.5:0;view.LookY=i==1?-.94:-.12;
                dc.PushTransform(new TranslateTransform(center-92,120));
                dc.PushTransform(new ScaleTransform(184/256.0,184/256.0));
                view.Paint(dc,1.7,i==0?Face.Calm:i==1?Face.Brave:Face.Snug,1.2,0);
                dc.Pop();dc.Pop();
            }
        });
        File.WriteAllBytes(Path.Combine(folder,"hud.png"),png);
        var cards=Proof.Render(1086,518,dc=>{
            dc.DrawRectangle(new LinearGradientBrush(Colors.Gainsboro,Color.FromRgb(9,28,47),0),null,new Rect(0,0,1086,518));
            for(int i=0;i<9;i++){
                Route? r=i switch{
                    0=>new Route("MIC-L1 Shallow Frontier Station","Spool 100%  ·  Cal 99%","DRIVE","99%",99,false,true),
                    1=>new Route("Orison","Fully calibrated","DRIVE","READY",100,false,true),
                    2=>new Route("Wala",HudText.Range(3.72e9)+" left","ETA","03:21",65),
                    3=>new Route("Quantum travel","In quantum","TRACKED","00:39",-1),
                    4=>new Route("Port Tressler",HudText.Range(1272000)+" left","ETA","1:10:00",16,false,false),
                    5=>new Route("ArcCorp",HudText.Range(420000)+" left","ETA","00:01",99,true),
                    _=>null
                };
                var panel=new Balloon(i switch{3=>"The stars are still again.",4=>"I’m resting my pixels.",5=>"Missile warning! Watch out!",6=>"Shields down. I liked those.",7=>"Your health is low. Stay with me.",8=>"Time’s slipping by on this job.",_=>""},
                    i==5||i==6||i==7?4:i==8?3:2,16.48,1,322,r,i switch{5=>"DECOYS   3",6=>"SHIELDS   0%",7=>"HEALTH   19%",8=>"CONTRACT   00:50 LEFT",_=>null});
                panel.Below=i>5;panel.Tail=225;
                dc.PushTransform(new TranslateTransform(20+362*(i%3),22+170*(i/3)));
                panel.Draw(dc);dc.Pop();
            }
        });
        File.WriteAllBytes(Path.Combine(folder,"hud-qa.png"),cards);
    }
}
#endif
