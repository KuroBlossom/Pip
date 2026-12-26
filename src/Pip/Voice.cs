using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Pocket;

enum VoiceAction { Hello, Feed, Pet, Time, Mission, Status, Fuel, Conditions, Clear, Rain, Storm, Snow, Fog, Quiet, Resume, Stop }
static class PhraseBook {
    public static readonly (VoiceAction Command,string[] Lines)[] BuiltIn={
        (VoiceAction.Hello,new[]{"hello","how are you","hey buddy"}),
        (VoiceAction.Feed,new[]{"have a snack","snack time"}),
        (VoiceAction.Pet,new[]{"good boy","good job","head pats"}),
        (VoiceAction.Time,new[]{"how long until arrival","are we there yet","how much longer","time remaining"}),
        (VoiceAction.Mission,new[]{"mission report","what is my mission","what is next","next objective"}),
        (VoiceAction.Status,new[]{"status report","pilot status"}),
        (VoiceAction.Fuel,new[]{"fuel check","how much fuel"}),
        (VoiceAction.Conditions,new[]{"local conditions","weather report","check the weather"}),
        (VoiceAction.Clear,new[]{"mark clear","mark clear skies"}),
        (VoiceAction.Rain,new[]{"mark rain","mark the rain"}),
        (VoiceAction.Storm,new[]{"mark a storm","mark storm","storm starting"}),
        (VoiceAction.Snow,new[]{"mark snow"}),
        (VoiceAction.Fog,new[]{"mark fog"}),
        (VoiceAction.Quiet,new[]{"quiet mode","keep it short"}),
        (VoiceAction.Resume,new[]{"chatty mode","let's talk"}),
        (VoiceAction.Stop,new[]{"stop listening","microphone off"})
    };
    public static string Clean(string text)=>string.Join(" ",text.ToLowerInvariant().Replace('’','\'').Split(' ',StringSplitOptions.RemoveEmptyEntries));
    public static bool Build(string[]? aliases,out Dictionary<string,VoiceAction> map,out string error){
        map=new(StringComparer.OrdinalIgnoreCase);error="";
        foreach(var (command,lines) in BuiltIn)foreach(string phrase in lines)map.Add("pip "+phrase,command);
        if(aliases==null)return true;
        if(aliases.Length>32){error="Use up to 32 shortcuts.";return false;}
        foreach(string line in aliases){
            var parts=line.Split('=');
            if(parts.Length!=2||!map.TryGetValue("pip "+Clean(parts[1]),out var target)||
                !BuiltIn.Any(pair=>pair.Lines.Contains(Clean(parts[1])))){
                error="Use a phrase, an equals sign and a listed command.";return false;
            }
            string phrase=Clean(parts[0]);
            if(phrase.Length is <2 or >48||!char.IsAsciiLetter(phrase[0])||!char.IsAsciiLetter(phrase[^1])||
                phrase.Any(c=>!char.IsAsciiLetter(c)&&c!=' '&&c!='\'')||phrase.StartsWith("pip ")||phrase=="pip"||
                !map.TryAdd("pip "+phrase,target)){
                error="Use unique English words without the wake word, up to 48 characters.";return false;
            }
        }
        return true;
    }
    public static Grammar GrammarFor(Dictionary<string,VoiceAction> map,CultureInfo culture){
        var grammar=new GrammarBuilder{Culture=culture};
        grammar.Append("Pip");
        grammar.Append(new Choices(map.Keys.Select(x=>x[4..]).ToArray()));
        return new Grammar(grammar){Name="Pip local commands"};
    }
    public static VoiceAction? Match(Dictionary<string,VoiceAction> map,string text,float confidence){
        if(!float.IsFinite(confidence)||confidence<.72f||!map.TryGetValue(Clean(text),out var command))return null;
        if(command is >=VoiceAction.Clear and <=VoiceAction.Fog && confidence<.82f)return null;
        return command;
    }
}

// In-process Windows recognizer. Only complete, whitelisted phrases reach the UI.
// No dictation, microphone files, keystrokes, or game requests.
sealed class VoiceListener:IDisposable {
    readonly Dispatcher ui;
    readonly Action<VoiceAction> dispatch;
    readonly CancellationTokenSource stop=new();
    readonly Task run;
    public string State {get;private set;}="Opening the Windows speech engine…";
    public bool Active {get;private set;}
    public static RecognizerInfo? English()=>SpeechRecognitionEngine.InstalledRecognizers()
        .Where(r=>r.Culture.TwoLetterISOLanguageName=="en")
        .OrderByDescending(r=>r.Culture.Name=="en-US").FirstOrDefault();
#if TESTING
    readonly System.IO.Stream? waveform;
#endif
    public VoiceListener(Dispatcher ui,string[] shortcuts,Action<VoiceAction> command
#if TESTING
        ,System.IO.Stream? input=null
#endif
    ){
        this.ui=ui;dispatch=command;
#if TESTING
        waveform=input;
#endif
        run=Task.Run(()=>Listen(shortcuts,stop.Token));
    }
    void Listen(string[] shortcuts,CancellationToken cancel){
        void Post(Action a){
            if(cancel.IsCancellationRequested||ui.HasShutdownStarted)return;
            ui.BeginInvoke(new Action(()=>{if(!cancel.IsCancellationRequested)a();}));
        }
        void Status(string message,bool active=false)=>Post(()=>{State=message;Active=active;});
        try{
            if(!PhraseBook.Build(shortcuts,out var map,out string error)){Status(error);return;}
            var language=English();
            if(language==null){Status("Install English speech recognition in Windows, then save again.");return;}
            using var done=new ManualResetEventSlim();
            using var engine=new SpeechRecognitionEngine(language);
            engine.LoadGrammar(PhraseBook.GrammarFor(map,language.Culture));
            engine.BabbleTimeout=TimeSpan.FromSeconds(2);
            engine.EndSilenceTimeout=TimeSpan.FromMilliseconds(360);
            long last=-10000;
            engine.SpeechRecognized+=(_,e)=>{
                if(PhraseBook.Match(map,e.Result.Text,e.Result.Confidence) is not VoiceAction cmd)return;
                long now=Environment.TickCount64;
                if(now-Interlocked.Read(ref last)<1000)return;
                Interlocked.Exchange(ref last,now);
                Post(()=>{if(Environment.TickCount64-now<2000)dispatch(cmd);});
            };
            engine.RecognizeCompleted+=(_,_)=>{try{done.Set();}catch(ObjectDisposedException){}};
            if(cancel.IsCancellationRequested)return;
#if TESTING
            engine.SetInputToWaveStream(waveform??throw new InvalidOperationException("No sample audio"));
#else
            engine.SetInputToDefaultAudioDevice();
#endif
            if(cancel.IsCancellationRequested)return;
            engine.RecognizeAsync(RecognizeMode.Multiple);
            Status("Listening on the default microphone   ·   "+language.Culture.Name,true);
            if(WaitHandle.WaitAny(new[]{cancel.WaitHandle,done.WaitHandle})==0){
                engine.RecognizeAsyncCancel();done.Wait(900);
            }else Status("Listening stopped. Check the microphone and save again.");
        }catch(Exception){Status("Can’t listen. Check Windows microphone access and English speech, then save again.");}
    }
    int disposed;
    public void Dispose(){
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        stop.Cancel();Active=false;
        _=run.ContinueWith(_=>stop.Dispose(),TaskScheduler.Default);
    }
}

sealed partial class Pet {
    VoiceListener? listener;
    NyxStation station;
    string heard="";
    void ConfigureFieldKit(){
        station.Enable(p.RecordNyx);
        listener?.Dispose();listener=null;heard="";
        if(!test&&p.VoiceCommands)listener=new VoiceListener(Dispatcher,p.VoiceShortcuts,Hear);
    }
    void StopListening(){
        p.VoiceCommands=false;listener?.Dispose();listener=null;
        if(preferences!=null)preferences.Mic.IsChecked=false;
        Save();
    }
    void FieldMenu(){
        if(listener!=null)Item(listener.Active?"Stop listening":"Turn voice off",StopListening);
        if(station.Current(Environment.TickCount64)!=null){
            var group=Item("Mark weather on Nyx I");
            foreach(var mark in Enum.GetValues<SkyMark>())Item(mark.ToString(),()=>station.Mark(mark,Environment.TickCount64),false,group);
        }
    }
    void Hear(VoiceAction command){
        if(!p.VoiceCommands||listener==null||replacing)return;
        Respond(command);
    }
    void Respond(VoiceAction command){
        heard="Pip, "+PhraseBook.BuiltIn.First(x=>x.Command==command).Lines[0];
        if(command==VoiceAction.Stop){StopListening();return;}
        if(command is >=VoiceAction.Clear and <=VoiceAction.Fog){
            var mark=Enum.Parse<SkyMark>(command.ToString());
            heard=station.Mark(mark,Environment.TickCount64);return;
        }
        if(command is VoiceAction.Quiet or VoiceAction.Resume){
            b.M.Speech=command==VoiceAction.Quiet?Talk.NonVerbose:Talk.Verbose;
            if(speech.Priority<3)Dismiss(true);
            if(preferences!=null)preferences.SetVoiceMode(b.M.Speech);
            ScheduleAside();Save();return;
        }
        if(!IsVisible||art.Moving||menu.Visible||speech.Priority>=3&&b.Now<speech.Until)return;
        if(command is VoiceAction.Hello or VoiceAction.Feed or VoiceAction.Pet){
            React(command==VoiceAction.Feed?Event.Snack:command==VoiceAction.Pet?Event.Pat:Event.CheckIn);return;
        }
        if(b.M.Speech==Talk.Off)return;
        bool fresh=phase==Stage.Online&&b.InFlight&&b.Now-lastRoute<2.5;
        string answer="I don’t have a live reading.",value="";
        if(command==VoiceAction.Conditions){
            if(station.Current(Environment.TickCount64) is NyxPoint weather){
                answer=weather.Area.Length>0?"Nyx I   ·   "+weather.Area:"Here’s what I can measure.";
                value=weather.Reading;
            }else answer=station.Enabled?"No recent Nyx I readings.":"Nyx I logging is off.";
        }else if(fresh){
            switch(command){
                case VoiceAction.Time:
                    if(route is Route trip){
                        answer=trip.Target.Length>0?trip.Target:"Quantum travel";
                        value=trip.Label+"   "+trip.Value;
                    }else answer="I don’t see an active jump.";
                    break;
                case VoiceAction.Mission:
                    if(mission is MissionView job){
                        answer=job.Job.Objective.Length>0?job.Job.Objective:job.Title;
                        value=(job.Count+"   "+job.Clock).Trim();
                    }else answer="I don’t see a tracked mission.";
                    break;
                case VoiceAction.Status:
                    if(senses is Impression health){
                        answer="Pilot status";value="HEALTH   "+HudText.Percent(health.Health)+"    O₂   "+HudText.Percent(health.Oxygen);
                    }
                    break;
                case VoiceAction.Fuel:
                    if(senses is Impression fuel&&(fuel.Fuel!=null||fuel.QuantumFuel!=null)){
                        answer="Fuel check";value="H₂   "+HudText.Percent(fuel.Fuel)+"    QT   "+HudText.Percent(fuel.QuantumFuel);
                    }
                    break;
            }
        }
        speaking=null;speech.Priority=1;speech.Until=b.Now+5.5;ScheduleAside();
        Say(answer.Length>112?answer[..110]+"…":answer,value.Length>0?value:null);
    }
}
