#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows.Threading;
namespace Pocket;

static partial class FieldChecks {
    static void Require(bool ok,string what){if(!ok)throw new InvalidDataException(what);}
    static string Speech(){
        Require(PhraseBook.Build(new[]{"jump time = are we there yet"},out var map,out _),"command aliases");
        Require(PhraseBook.Match(map,"Pip JUMP TIME",.9f)==VoiceAction.Time&&PhraseBook.Match(map,"jump time",1)==null&&
            PhraseBook.Match(map,"Pip mission report",.4f)==null&&PhraseBook.Match(map,"pip mark storm",.8f)==null&&
            PhraseBook.Match(map,"pip mark storm",.95f)==null&&PhraseBook.Match(map,"pip mark storm please",1)==null,"confidence, wake and grammar");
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
        synth.SetOutputToWaveStream(audio);synth.Speak("Pip mission report");synth.SetOutputToNull();
        audio.Position=0;engine.SetInputToWaveStream(audio);
        var result=engine.Recognize(TimeSpan.FromSeconds(4));
        var report=$"Windows {info.Culture} grammar passed for {map.Count} phrases. Synthesized audio result {result?.Text} ({result?.Confidence}).";
        Require(result!=null&&PhraseBook.Match(map,result.Text,result.Confidence)==VoiceAction.Mission,report);
        engine.SetInputToNull();
        engine.LoadGrammar(TradeSpeech.Build(info.Culture,false));
        engine.LoadGrammar(TradeSpeech.Build(info.Culture,true));
        engine.LoadGrammar(CommunitySpeech.Build(info.Culture,false));
        engine.LoadGrammar(CommunitySpeech.Build(info.Culture,true));
        foreach(var command in new[]{("Pip activate compass",VoiceAction.CompassOn),("Pip hide compass",VoiceAction.CompassOff)}){
            using var recording=new MemoryStream();
            synth.SetOutputToWaveStream(recording);synth.Speak(command.Item1);synth.SetOutputToNull();
            recording.Position=0;engine.SetInputToWaveStream(recording);
            var compass=engine.Recognize(TimeSpan.FromSeconds(4));
            report+=$" {compass?.Text} ({compass?.Confidence}).";
            Require(compass?.Grammar.Name=="Pip local commands"&&PhraseBook.Match(map,compass.Text,compass.Confidence)==command.Item2,report);
            engine.SetInputToNull();
        }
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
        File.WriteAllText("../hud-review/field-checks.txt",Speech());
    }
}
#endif
