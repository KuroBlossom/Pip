#if TESTING
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
namespace Pocket;

static class PreferenceChecks {
    internal static void Check(){
        var p=new Profile();var m=p.Current;
        var b=new Brain(p);
        if(Profile.Parse("{\"Pilots\":[{\"Speech\":3}]}").Current.Remarks!=Frequency.Often)throw new Exception("Migration");
        foreach(Voice voice in Enum.GetValues<Voice>()){
            m.Voice=voice;
            var q=new Remarks();string? last=null;
            for(int round=0;round<4;round++){
                var set=new HashSet<string>();
                for(int i=0;i<12;i++){
                    var x=q.Pick(m);
                    if(x==last||!set.Add(x))throw new Exception("Repeated line");
                    last=x;
                }
            }
        }
        m.Speech=Talk.NonVerbose;
        foreach(Event ev in Enum.GetValues<Event>()){
            var line=new Speech().Choose(b,ev);
            if(Dialogue.Priority(ev)>=3&&line==null)throw new Exception("Unmapped warning "+ev);
        }
        if(new Speech().Choose(b,Event.CheckIn,true)!=null||new Speech().Choose(b,Event.Pat)!=null)throw new Exception("Quiet chatter");
        m.Speech=Talk.Verbose;m.Remarks=Frequency.Off;
        if(new Speech().Choose(b,Event.CheckIn,true)!=null)throw new Exception("Disabled chatter");
        m.Remarks=Frequency.Often;
        if(new Speech().Choose(b,Event.CheckIn,true)==null)throw new Exception("No chatter");
        var flow=new Speech();flow.Choose(b,Event.Missile);
        if(flow.Choose(b,Event.CheckIn,true)!=null)throw new Exception("Overrode warning");
        m.Sayings=new[]{"My first line","Another line"};m.Speech=Talk.NonVerbose;
        var copy=Profile.Parse(JsonSerializer.Serialize(p));
        if(copy.Current.Speech!=Talk.NonVerbose||copy.Current.Sayings.Length!=2)throw new Exception("Roundtrip");
        var lines=new Remarks();
        if(Enumerable.Range(1,14).Select(_=>lines.Pick(m)).Distinct().Count()!=14)throw new Exception("Custom lines");
    }
}
sealed partial class Pet {
    void CheckPreferences(){
        if(p.RecordNyx||station.Enabled||Profile.Parse("{\"Size\":184}").RecordNyx)throw new Exception("Weather recording must be opt-in");
        if(Preferences.EyewitnessForm!="https://github.com/KuroBlossom/Pip/issues/new?template=nyx-weather.yml")throw new Exception("Public form destination");
        station.Enable(true);
        var oldStage=phase;var oldFlight=b.InFlight;var oldTalk=b.M.Speech;
        phase=Stage.Online;b.InFlight=true;b.M.Speech=Talk.Verbose;
        var live=new Sample{HasHeader=true,HasPilot=true,HasLocation=true,NyxOne=true,World=3,Temperature=17,Pressure=.94f,Movement=1};
        long stamp=Environment.TickCount64;
        ApplyTelemetry(new(Stage.Online,"",Playing:true,Weather:NyxPoint.Read(live),Received:stamp));
        if(station.Current(stamp)==null||message!=null)throw new Exception("Background collection should be quiet");
        Respond(VoiceAction.Storm);
        if(heard!="Storm marked."||message!=null)throw new Exception("Weather mark triggered speech");
        Respond(VoiceAction.Conditions);
        if(detail?.Contains("17 °C")!=true||detail.Contains("Storm"))throw new Exception("Voice requested live readings only");
        ApplyTelemetry(new(Stage.Online,"",Playing:true,Panel:new Route("Destination","","ETA","01:23",40)));
        Respond(VoiceAction.Time);
        if(detail?.Contains("01:23")!=true||station.Current(stamp)!=null)throw new Exception("Voice ETA or leaving Nyx I");
        speech.Priority=3;speech.Until=b.Now+4;Respond(VoiceAction.Fuel);
        if(detail?.Contains("01:23")!=true)throw new Exception("Voice displaced a warning");
        ClearTelemetry();Dismiss(true);
        Respond(VoiceAction.Quiet);if(b.M.Speech!=Talk.NonVerbose)throw new Exception("Voice quiet mode");
        Respond(VoiceAction.Resume);if(b.M.Speech!=Talk.Verbose)throw new Exception("Voice chatty mode");
        phase=oldStage;b.InFlight=oldFlight;b.M.Speech=oldTalk;
        station.Enable(false);
        ShowPreferences();
        var ui=preferences!;
        if(menu.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(i=>i.Text is "Play" or "Pilot" or "Take a nap" or "How are you?"))throw new Exception("Simulation visible");
        ui.RunReview();
        if(p.Current.PilotName!="Nova"||message!=null)throw new Exception("Save name in quiet mode");
        if(!p.RecordNyx||!station.Enabled||!Profile.Parse(JsonSerializer.Serialize(p)).RecordNyx||p.VoiceCommands||listener!=null||p.VoiceShortcuts.Length!=1)throw new Exception("Weather and voice preferences");
        if(p.Current.Speech!=Talk.NonVerbose||p.Current.Sayings.Length!=2||!p.ClickThrough||p.Size!=152||p.FollowCursor)throw new Exception("Save preferences");
        ShowPreferences();preferences!.CancelReview();
        if(p.Current.Speech!=Talk.NonVerbose||p.Current.Sayings.Length!=2||p.Current.PilotName!="Nova")throw new Exception("Cancel preferences");
        ShowPreferences();preferences!.SaveName("Sol");
        if(message?.Contains("Sol")!=true||p.Current.PilotName!="Sol")throw new Exception("Greet with new name");
        ShowPreferences();preferences!.SaveName("Ari",false);
        if(message!=null||p.Current.PilotName!="Ari")throw new Exception("Respect disabled greetings");
        speech.Priority=4;speech.Until=b.Now+4;Say("Incoming missile",null);
        ShowPreferences();preferences!.SaveName("Ren");
        if(message!="Incoming missile"||p.Current.PilotName!="Ren")throw new Exception("Name displaced a warning");
        Dismiss(true);
        ShowPreferences();preferences!.SaveName(" ");
        if(message!=null||p.Current.PilotName!="")throw new Exception("Clear name");
        SetPass(false);p.Current.Speech=Talk.Verbose;Dismiss(true);
    }
}
internal partial class Preferences {
    internal void RunReview(){
        Select(Voices,1);
        for(int i=0;i<pages.Length;i++){
            Select(Tabs,i);UpdateLayout();
            var view=(FrameworkElement)Content;
            var bitmap=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
            bitmap.Render(view);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create("../hud-review/settings-"+i+".png"))png.Save(output);
            if(Viewport.ScrollableHeight>1&&Height==664)throw new Exception("Page overflow "+i+" by "+Viewport.ScrollableHeight);
        }
        Lines.Text=string.Join("\r\n",Enumerable.Range(1,500).Select(i=>"My line "+i));
        if(!ValidateLines())throw new Exception("Custom library size");
        Lines.Text+="\r\nOne too many";
        if(ValidateLines())throw new Exception("Custom library limit");
        Lines.Text=new string('Z',81);Commit();
        if(!IsVisible||Index(Tabs)!=1)throw new Exception("Long line validation");
        Lines.Text="First\r\n\r\nSecond\r\nfirst";
        if(CallMe.Text!=""||NamePrompt.Visibility!=Visibility.Visible)throw new Exception("No implicit pilot name");
        CallMe.Text=" Nova ";
        if(!NameSample.Text.Contains("Nova")||live.Current.PilotName!="")throw new Exception("Name preview");
        if(Mic.IsChecked!=false||TrackSky.IsChecked!=false||SkyButtons.IsEnabled||!ReportSky.IsEnabled)throw new Exception("Field defaults");
        Shortcuts.Text="bad phrase";Commit();
        if(!IsVisible||Index(Tabs)!=6)throw new Exception("Shortcut validation");
        TrackSky.IsChecked=true;Shortcuts.Text="jump time = are we there yet";
        Select(SpeechRow,1);Through.IsChecked=true;CursorLook.IsChecked=false;
        if(RateRow.IsEnabled)throw new Exception("Non-verbose frequency");
        Commit();
    }
    internal void CancelReview(){
        if(Index(SpeechRow)!=1||CallMe.Text!="Nova")throw new Exception("Reload choice");
        CallMe.Text="Changed";
        Select(SpeechRow,0);Lines.Text="";Close();
    }
    internal void SaveName(string name,bool greet=true){
        Select(SpeechRow,0);Greet.IsChecked=greet;CallMe.Text=name;Commit();
    }
}
#endif
