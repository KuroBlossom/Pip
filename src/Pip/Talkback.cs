using System;
using System.IO;
using System.Media;
using System.Threading;
using System.Threading.Tasks;

namespace Pocket;

// A single background worker owns the neural session. Only the newest eligible
// line can play. A late synthesis never queues up behind a newer HUD message.
sealed class Talkback:IDisposable {
    sealed record Line(string Text,Delivery Mood,int Volume,bool Preview,long Sent);
    readonly object sync=new();
    Line? next,current;
    TinySpeaker? engine;
    SoundPlayer? playing;
    bool worker,closed;
    long quietThrough;
    string fault="";
    public string Status {get{lock(sync)return fault!=""?fault:current!=null||next!=null?
        playing!=null?"Speaking":"Preparing voice…":"";}}
    public bool Active{get{lock(sync)return current!=null||next!=null;}}
    public bool IgnoreEcho{get{lock(sync)return playing!=null||Environment.TickCount64<quietThrough;}}
    public bool Previewing{get{lock(sync)return next?.Preview==true||current?.Preview==true;}}
    public void Speak(string text,Delivery mood,int volume,bool preview=false){
        if(volume<=0||string.IsNullOrWhiteSpace(text))return;
        lock(sync){
            if(closed)return;
            if(!preview&&Previewing&&mood!=Delivery.Warning)return;
            Cancel();
            fault="";
            next=new(text.Length>200?text[..200]:text,mood,volume,preview,Environment.TickCount64);
            if(worker)return;
            worker=true;
            _=Task.Run(Pump);
        }
    }
    void Cancel(){
        next=current=null;
        if(playing!=null){
            try{playing.Stop();}catch(Exception){}
            quietThrough=Environment.TickCount64+500;
        }
    }
    public void Stop(bool includePreview=false){
        lock(sync){if(includePreview||!Previewing)Cancel();}
    }
    void Pump(){
        while(true){
            Line line;
            lock(sync){
                if(next==null||closed){worker=false;if(closed){engine?.Dispose();engine=null;}return;}
                line=next;current=line;next=null;
            }
            try{
                engine??=new TinySpeaker();
                lock(sync)if(!ReferenceEquals(current,line))continue;
                var audio=engine.Render(line.Text,line.Mood,line.Volume);
                using var stream=new MemoryStream(audio,false);
                using var player=new SoundPlayer(stream);
                player.Load();
                lock(sync){
                    if(closed||!ReferenceEquals(line,current)||(!line.Preview&&Environment.TickCount64-line.Sent>4200))continue;
                    playing=player;
                }
                player.PlaySync();
            }catch(Exception){
                lock(sync)if(ReferenceEquals(current,line))fault="Couldn’t play Pip’s voice. Check the Windows sound output.";
            }finally{
                lock(sync){
                    if(playing!=null)quietThrough=Environment.TickCount64+550;
                    playing=null;current=null;
                }
            }
        }
    }
    public void Dispose(){
        lock(sync){
            closed=true;Cancel();
            if(!worker){engine?.Dispose();engine=null;}
        }
    }
}

sealed partial class Pet {
    readonly Talkback talkback=new();
    void ReadLine(string text,Event? cue=null){
        if(test||!p.Spoken||b.M.Speech==Talk.Off||!IsVisible||art.Moving||replacing)return;
        var mood=cue is Event e&&Dialogue.Priority(e)>=3?Delivery.Warning:
            b.M.Furious||b.Expression is Face.Fuming or Face.Sulk?Delivery.Grumpy:
            b.Expression is Face.Shy or Face.Sleep or Face.Teary||b.M.Shy&&cue is Event.Hello or Event.Pat?Delivery.Bashful:
            b.Expression is Face.Grin or Face.Wink or Face.Kiss or Face.Nibble||cue is Event.Snack or Event.Hello or Event.Home or Event.Objective?Delivery.Happy:Delivery.Normal;
        talkback.Speak(text,mood,p.VoiceVolumePercent);
    }
}
