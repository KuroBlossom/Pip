#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows.Threading;
namespace Pocket;

static class FieldChecks {
    sealed class Clock:TimeProvider {
        public long Seconds;
        public override DateTimeOffset GetUtcNow()=>DateTimeOffset.UnixEpoch.AddDays(1).AddSeconds(global::System.Threading.Interlocked.Read(ref Seconds));
    }
    static void Require(bool ok,string what){if(!ok)throw new InvalidDataException(what);}
    static byte[] Cat(params byte[][] parts)=>parts.SelectMany(p=>p).ToArray();
    static byte[] V(int i)=>i<128?new[]{(byte)i}:Cat(new[]{(byte)(i|128)},V(i>>7));
    static byte[] U(int i,int n)=>Cat(V(i*8),V(n));
    static byte[] F(int i,float value)=>Cat(V(i*8+5),BitConverter.GetBytes(value));
    static byte[] M(int i,params byte[][] a){var b=Cat(a);return Cat(V(i*8+2),V(b.Length),b);}
    static byte[] Place(string name)=>M(1,M(1,Encoding.UTF8.GetBytes(name)));
    static Sample Packet(string system,string planet,int state=3){
        var path=M(6,Place(system),Place(planet),Place("Base, One"));
        var actor=M(6,M(1,F(9,.89f),M(5,F(1,36.9f))),M(2,U(1,3),path),M(3,F(1,-7.2f),F(2,.002f),U(3,1)));
        var flight=M(8,M(1,U(1,1)),M(2,M(16,U(1,1),U(2,1))),M(3,F(6,301),F(7,3),F(8,-1),F(9,.91f),F(1,2)));
        return Sample.Read(Cat(M(1,U(1,1),U(2,222)),M(3,M(2,flight)),actor,M(9,U(1,state),M(5,U(9,777)))));
    }
    static void Weather(){
        var r=NyxPoint.Read(Packet("NyxSystem","Nyx1"))!.Value;
        Require(r is {Server:222,Universe:777,Temp:-7.2f,Pressure:.89f,Density:.91f,ASL:301,AGL:3,Vertical:-1,Speed:2,Core:36.9f,
            Air:true,Radiation:.002f,Compensation:true,Mode:"landed"}&&!r.Area.Contains(','),"sensor fields");
        Require(NyxPoint.Read(Packet("Nyx","Nyx I"))!=null&&NyxPoint.Read(Packet("Nyx","Nyx-1"))!=null,"Nyx name variants");
        foreach(var s in new[]{Packet("Nyx","Nyx II"),Packet("Pyro","Nyx1"),Packet("Nyx","Nyx10"),Packet("Nyx","Nyx1a"),
              Packet("Nyx","Nyx1",2),Packet("Nyx","Nyx1",1),Packet("Nyx","Nyx1") with{Quantum=true},default(Sample)})
            Require(NyxPoint.Read(s)==null,"other location/current jump/menus");
        var dir=Directory.CreateTempSubdirectory("PipFieldChecks-");
        string samples=Path.Combine(dir.FullName,"readings.csv"),labels=Path.Combine(dir.FullName,"observations.csv");
        try{
            using(var log=new NyxStation(true,dir.FullName)){
                Require(!log.Mark(SkyMark.Storm,0).Contains("marked"),"off-planet mark");
                for(int t=0;t<=200;t++)log.Observe(r with {Temp=5-t*.01f,Pressure=1-t*.0001f},t*1000,t*1000);
                Require(log.Mark(SkyMark.Storm,200000)=="Storm marked.","mark");
                Require(!log.Mark(SkyMark.Clear,200100).Contains("marked")&&log.Current(203000)==null,"stale/duplicate");
                log.Observe(r,210000,210000);
                Require(log.Mark(SkyMark.Clear,210000)=="Clear marked.","gap");
                log.Enable(false);log.Observe(r,215000,215000);
                Require(log.Current(215000)==null,"pause");
                log.Enable(true);log.Observe(r,216000,220000);
                Require(log.Current(220000)==null,"old queued frame");
            }
            var data=File.ReadAllLines(samples);var marks=File.ReadAllLines(labels);
            Require(data.Length==43&&data.All(x=>x.Split(',').Length==25)&&marks.Length==3,"cadence");
            Require(marks[1].Split(',')[20].StartsWith("-1.")&&marks[2].Split(',')[20]==""&&
                marks[1].Split(',')[6]!=marks[2].Split(',')[6],"pre-event only, gap reset");
            using(var reopen=new NyxStation(true,dir.FullName)){
                reopen.Dispose();Require(reopen.Summary.StartsWith("2 marks")&&reopen.Summary.Contains("1 storm"),"reload");
            }
            var model=new SkyStudy();
            File.WriteAllText(labels,SkyRow.Header+Environment.NewLine);
            void Teach(int minute,bool rain,string mode="landed",string area="Base"){
                var reading=r with{Mode=mode,Area=area};
                var drift=rain?new Drift(-3,-.01f,0):new Drift(0,0,0);
                var row=new SkyRow(DateTimeOffset.UnixEpoch.AddMinutes(minute),reading,rain?SkyMark.Storm:SkyMark.Clear,drift,"visit",200,model.Compare(reading,drift),65);
                model.Learn(row.Csv());
                if(minute<=50)File.AppendAllText(labels,row.Csv()+Environment.NewLine);
            }
            for(int n=0;n<6;n++)Teach(10*n,n%2==0);
            Teach(51,false);Teach(60,true,"flying");Teach(60,true,"foot");Teach(60,true,"landed","Other");
            Require(model.TestClear+model.TestStorm==0&&model.Clear==3,"insufficient examples, movement and site split");
            Teach(60,false);Teach(70,true);
            Require(model.CorrectClear==1&&model.CorrectStorm==1&&model.TestClear+model.TestStorm==2,"unseen label scoring");
            var clock=new Clock();
            using(var run=new NyxStation(true,dir.FullName,time:clock)){
                for(int t=0;t<=205;t++){
                    System.Threading.Interlocked.Exchange(ref clock.Seconds,t);
                    run.Observe(r with{Area="Base",Temp=10-t*.03f,Pressure=1-t*.0001f},t*1000,t*1000);
                    if(t%5==0)Require(System.Threading.SpinWait.SpinUntil(()=>run.Count==t/5+1,2000),"log write timeout");
                }
                run.Mark(SkyMark.Clear,205000);
                run.Dispose();
                Require(run.Summary.Contains("Clear matched 0/1"),"stale, missing or retrospective comparison");
                var last=File.ReadLines(labels).Last().Split(',');
                Require(last[19]=="Clear"&&last[23]=="Storm"&&last[24]=="60","record a genuine miss");
            }
            using(var reopened=new NyxStation(false,dir.FullName)){
                reopened.Dispose();
                Require(reopened.Summary.Contains("Clear matched 0/1")&&reopened.Summary.Contains("False alarms 1"),"preserve misses through restart");
            }
        }finally{NyxStation.ClearFiles(dir.FullName);dir.Delete();}
    }
    static string Speech(){
        Require(PhraseBook.Build(new[]{"jump time = are we there yet"},out var map,out _),"command aliases");
        Require(PhraseBook.Match(map,"Pip JUMP TIME",.9f)==VoiceAction.Time&&PhraseBook.Match(map,"jump time",1)==null&&
            PhraseBook.Match(map,"Pip mission report",.4f)==null&&PhraseBook.Match(map,"pip mark storm",.8f)==null&&
            PhraseBook.Match(map,"pip mark storm",.95f)==VoiceAction.Storm&&PhraseBook.Match(map,"pip mark storm please",1)==null,"confidence, wake and grammar");
        Require(!PhraseBook.Build(new[]{"hello = mark clear"},out _,out _)&&!PhraseBook.Build(new[]{"now = launch"},out _,out _),"bad aliases");
        var info=VoiceListener.English();
        if(info==null)return "No Windows English recognizer installed. Phrase matching passed.";
        using var engine=new SpeechRecognitionEngine(info);
        engine.LoadGrammar(PhraseBook.GrammarFor(map,info.Culture));
        foreach(var phrase in map.Keys){
            var match=engine.EmulateRecognize(phrase);
            Require(match!=null&&PhraseBook.Match(map,match.Text,1)==map[phrase],"speech grammar for "+phrase);
        }
        using var synth=new SpeechSynthesizer();
        synth.SetOutputToNull();
        using var audio=new MemoryStream();
        synth.SetOutputToWaveStream(audio);synth.Speak("Pip mark a storm");synth.SetOutputToNull();
        audio.Position=0;engine.SetInputToWaveStream(audio);
        var result=engine.Recognize(TimeSpan.FromSeconds(4));
        var report=$"Windows {info.Culture} grammar passed for {map.Count} phrases. Synthesized audio result {result?.Text} ({result?.Confidence}).";
        Require(result!=null&&PhraseBook.Match(map,result.Text,result.Confidence)==VoiceAction.Storm,report);
        using var second=new MemoryStream();
        synth.SetOutputToWaveStream(second);synth.Speak("Pip jump time");synth.SetOutputToNull();
        second.Position=0;
        var frame=new DispatcherFrame();VoiceAction? heard=null;
        var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
        timeout.Tick+=(_,_)=>frame.Continue=false;
        using var listener=new VoiceListener(Dispatcher.CurrentDispatcher,new[]{"jump time = are we there yet"},
            x=>{heard=x;frame.Continue=false;},second);
        timeout.Start();Dispatcher.PushFrame(frame);timeout.Stop();
        Require(heard==VoiceAction.Time,"Async speech alias failure "+listener.State+" "+heard);
        return report+" Asynchronous custom phrase passed.";
    }
    public static void Check(){
        Weather();
        File.WriteAllText("../hud-review/field-checks.txt","Nyx I telemetry, filtering, persistence and scoring passed. "+Speech());
    }
}
#endif
