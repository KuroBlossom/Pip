#if TESTING
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
namespace Pocket;
static class MemoryChecks {
    static void Assert(bool yes,string why){if(!yes)throw new Exception("Memory / "+why);}
    public static void Check(){
        var brain=new Brain(new Profile());
        var m=brain.M;
        Assert(m.Shy&&brain.Expression==Face.Shy,"starts shy");
        brain.Act(Event.Pat);var trust=m.Trust;
        for(int i=0;i<100;i++)brain.Act(Event.Pat);
        Assert(m.Trust==trust&&m.Pets==1,"care rate");
        long pat=m.LastPet;int cues=0;brain.OnCue=_=>cues++;
        brain.Expression=Face.Alarm;brain.Act(Event.Pat);
        Assert(!brain.CareLanded&&brain.Expression==Face.Alarm&&cues==0&&m.LastPet==pat,"blocked pat leaves alerts alone");
        brain.OnCue=null;
        var restored=Profile.Parse(JsonSerializer.Serialize(brain.P)).Current;
        Assert(!restored.Care(false,pat-1)&&!restored.Care(false,pat+59)&&restored.PatWait(pat+59)==1,"pat cooldown after restart");
        Assert(restored.PatWait(pat+60)==0&&restored.Care(false,pat+60)&&restored.Pets==2,"pat ready at 60 seconds");
        brain.Act(Event.Snack);Assert(m.Trust>trust&&m.Meals==1,"feeding");
        Assert(Dialogue.Line(Event.Snack,brain,0).Contains("pat"),"remembers petting");
        brain.Step(4);Assert(brain.Expression==Face.Shy,"after snack");
        var task=new Contract("hauling42",0,3,600000,"Freight to ArcCorp","Collect 16 SCU");
        var tracker=new MissionTracker();
        var s=new Sample{HasPilot=true,Tracked=true,GameTime=1000};
        Assert(tracker.Read(s)==null&&tracker.View==null,"late first details");
        Assert(tracker.Read(s with{Job=task})==Event.Tracking&&tracker.View?.Cargo==true&&tracker.View?.Freight==FreightTask.Collect,"new contract");
        Assert(tracker.Read(s)==null&&tracker.View?.Job.Title==task.Title,"remember last revision");
        Assert(tracker.Read(s with{Job=task})==null,"duplicate");
        var change=task with{Objective="Deliver 3/5 boxes to Area18"};
        Assert(tracker.Read(s with{Job=change})==Event.TaskChanged&&tracker.View?.Job.Done==0&&tracker.View?.Freight==FreightTask.Deliver,"crate and objective counts distinct");
        Assert(tracker.Read(s with{Job=change with{Done=1}})==Event.Objective,"progress");
        Assert(tracker.Read(s with{Quantum=true,Jump=new(DriveState.Traveling,0,0,"ArcCorp",55.5f,1)})==null&&tracker.View?.AfterJump==543,"QT slack");
        tracker.Read(s);Assert(tracker.View?.AfterJump==null,"missing ETA");
        brain.Memory.Observe(null,tracker.View,null,4);
        Assert(brain.Memory.Cargo&&brain.Memory.Activity==Activity.Cargo,"hauling");
        m.LastPet-=Mind.PatCooldown;
        brain.Act(Event.Bump);brain.Act(Event.Pat);
        Assert(brain.Comforted&&Dialogue.Line(Event.Pat,brain,0).Contains("needed"),"comfort");
        for(int i=0;i<22;i++)brain.Act(Event.Hit);
        Assert(brain.Memory.Count==16,"bounded");
        brain.Memory.Prune(300);Assert(brain.Memory.Count==0&&!brain.Memory.Cargo,"expired");
        for(int i=0;i<8;i++){m.LearnLanding(true,true);m.LearnLanding(false,false);}
        Assert(m.LandingConfidence(true)>.75&&m.LandingConfidence(false)<.25,"context predictions");
        brain.InFlight=true;
        double start=m.Together;
        for(int i=1;i<60000;i++){
            if(i%2==1)brain.Memory.Observe(null,tracker.View,null,4+i*.5);
            brain.Step(4+i*.5);
        }
        Assert(m.Close&&m.Together>start+29000&&m.Usual()==Activity.Cargo,"opening up over playtime");
        var blob=JsonSerializer.Serialize(brain.P);
        var copy=Profile.Parse(blob);
        Assert(!blob.Contains("hauling42")&&!blob.Contains("Area18")&&!blob.Contains("Pilots")&&copy.Current.Close&&
            copy.Current.Habits.SequenceEqual(m.Habits)&&copy.Current.Seed==m.Seed&&copy.Current.LastPet==m.LastPet,"persistent summary only");
        Assert(tracker.Read(s with{Tracked=false})==null&&tracker.View==null,"no false completion");
        var other=new Contract("survey",0,1,0,"Reconnaissance","Inspect the probe");
        Assert(tracker.Read(s with{Job=other})==Event.Tracking&&tracker.View?.Cargo==false&&tracker.View?.Seconds==null,"fresh contract");
        Assert(tracker.Read(s with{Job=task with{Ends=999999,Done=2}})==Event.Tracking,"swap");
        Assert(tracker.Read(s with{Job=task with{Ends=999999,Done=0}})==null,"step reset");
        Assert(tracker.Read(s with{GameTime=940000})==Event.Deadline&&tracker.Read(s with{GameTime=945000})==null,"one warning");
        tracker.Read(s with{GameTime=1000000});Assert(tracker.View?.Seconds==0,"timeout");
        var folder=Path.Combine(Path.GetTempPath(),"Pip-memory-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            string path=Path.Combine(folder,"profile.json");
            var legacy=JsonSerializer.Serialize(new{Format=3,Active=1,Theme=2,Pilots=new[]{new Mind(),new Mind{Seed=202,Trust=.75,AutoConnect=true,Speech=Talk.NonVerbose}}});
            File.WriteAllText(path,legacy);
            var migrated=Profile.Parse(legacy);
            Assert(migrated.Write(path)&&Directory.GetFiles(folder,"*.legacy-*").Length==1,"archive inactive saves");
            var old=Profile.Parse(File.ReadAllText(path));
            Assert(old.Format==4&&old.Current.Seed==202&&old.Current.AutoConnect&&old.Current.Trust==.75&&old.Theme==2&&old.Current.Speech==Talk.NonVerbose,"migrate active");
            foreach(string file in new[]{"telemetry-000000CA.bin","telemetry-0123ABCD.bin.new","telemetry-note.bin","profile.json.recovery-123","keep.txt"})
                File.WriteAllText(Path.Combine(folder,file),"placeholder");
            Assert(Profile.FreshStart(path),"reset");
            var reset=Profile.Parse(File.ReadAllText(path));
            Assert(reset.Current.Seed!=202&&!reset.Current.AutoConnect&&reset.Current.Shy&&reset.Current.Habits.Sum()==0&&reset.Current.Speech==Talk.Verbose&&
                Directory.GetFiles(folder).Length==3&&File.Exists(Path.Combine(folder,"keep.txt"))&&File.Exists(Path.Combine(folder,"telemetry-note.bin")),"safe scope");
        }finally{
            foreach(var f in Directory.GetFiles(folder))File.Delete(f);
            Directory.Delete(folder);
        }
    }
}
#endif
