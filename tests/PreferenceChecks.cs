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
        TinySpeaker.VerifyGain();
        var shortcuts=Profile.Parse("{\"Size\":184,\"VoiceCommands\":true,\"VoiceShortcuts\":[\"activate compass = fuel check\",\"jump time = are we there yet\"]}");
        if(!shortcuts.VoiceCommands||shortcuts.VoiceShortcuts.Length!=1||shortcuts.VoiceShortcuts[0]!="jump time = are we there yet")throw new Exception("Compass shortcut migration");
        var migrated=Profile.Parse("{\"Size\":184,\"Tone\":2,\"Spoken\":false,\"VoiceVolume\":2,\"VoiceShortcuts\":[\"check now = weather report\",\"jump time = are we there yet\"]}");
        if(migrated.Spoken||migrated.VoiceVolumePercent!=100||migrated.VoiceShortcuts.Length!=1||migrated.VoiceShortcuts[0]!="jump time = are we there yet")throw new Exception("Voice migration");
        foreach(int n in new[]{0,1,2,19,43,71,72,99,100}){
            var profile=new Profile{VoiceVolumePercent=n};
            var back=Profile.Parse(JsonSerializer.Serialize(profile));
            if(back.VoiceVolumePercent!=n)throw new Exception("Exact volume roundtrip "+n);
        }
        if(Profile.Parse("{\"Size\":184,\"VoiceVolume\":1}").VoiceVolumePercent!=72||
           Profile.Parse("{\"Size\":184,\"VoiceVolumePercent\":155}").VoiceVolumePercent!=100||
           Profile.Parse("{\"Size\":184,\"VoiceVolumePercent\":-5}").VoiceVolumePercent!=0)throw new Exception("Volume migration");
        foreach(int oldTone in new[]{0,1,2}){
            var old=Profile.Parse("{\"Size\":184,\"RadioTone\":"+oldTone+",\"CockpitVoice\":false,\"VoiceVolume\":0,\"Spoken\":false}");
            var save=JsonSerializer.Serialize(old);
            if(old.Spoken||old.VoiceVolumePercent!=43||save.Contains("RadioTone")||save.Contains("CockpitVoice"))throw new Exception("Retired voice settings");
        }
        var older=Profile.Parse("{\"Size\":184}");
        if(!older.Spoken||older.VoiceVolumePercent!=72||older.VoiceCommands)throw new Exception("Existing profile voice defaults");
        if(!TinySpeaker.Expand("QT 02:07").Contains("two minutes, seven seconds")||
           !TinySpeaker.Expand("01:01:01").Contains("one hour, one minute, one second"))throw new Exception("Speak time");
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
    void StartMonitorCheck(){
        var other=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(x=>!x.Primary);
        var start=(other??System.Windows.Forms.Screen.PrimaryScreen!).WorkingArea;
        Place(start.Left+16,start.Top+16);
        if(other!=null&&System.Windows.Forms.Screen.FromHandle(hwnd).Primary)throw new Exception("Secondary monitor setup");
        SetPass(true);Hide();Populate();
        tray.ContextMenuStrip!.Items.OfType<System.Windows.Forms.ToolStripMenuItem>()
            .Single(x=>x.Text=="Bring to main monitor").PerformClick();
    }
    void FinishMonitorCheck(){
        GetWindowRect(hwnd,out var box);
        var area=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var face=System.Drawing.Rectangle.FromLTRB(box.L,box.T,box.R,box.B);
        if(!IsVisible||pass||p.ClickThrough||(GetWindowLong(hwnd,-20)&0x20)!=0||
           !System.Windows.Forms.Screen.FromHandle(hwnd).Primary||!area.Contains(face)||
           p.X!=box.L||p.Y!=box.T||Math.Abs(area.Right-box.R-40)>1||Math.Abs(area.Bottom-box.B-40)>1)
            throw new Exception("Tray recovery failed "+face+" on "+area);
        File.WriteAllText("../hud-review/monitor-check.txt",System.Windows.Forms.Screen.AllScreens.Length+" screens, face "+face+" on "+area);
    }
    void CheckPreferences(){
        CheckCompass();
        var oldStage=phase;var oldFlight=b.InFlight;var oldTalk=b.M.Speech;
        phase=Stage.Online;b.InFlight=true;b.M.Speech=Talk.Verbose;
        ApplyTelemetry(new(Stage.Online,"",Playing:true,Panel:new Route("Destination","3.72 GM left","ETA","01:23",40)));
        Respond(VoiceAction.Time);
        if(detail?.Contains("01:23")!=true||!detail.Contains("3.72 GM left"))throw new Exception("Voice ETA");
        speech.Priority=3;speech.Until=b.Now+4;Respond(VoiceAction.Fuel);
        if(detail?.Contains("01:23")!=true||!detail.Contains("3.72 GM left"))throw new Exception("Voice displaced a warning");
        ClearTelemetry();Dismiss(true);
        Respond(VoiceAction.Quiet);if(b.M.Speech!=Talk.NonVerbose)throw new Exception("Voice quiet mode");
        Respond(VoiceAction.Resume);if(b.M.Speech!=Talk.Verbose)throw new Exception("Voice chatty mode");
        phase=oldStage;b.InFlight=oldFlight;b.M.Speech=oldTalk;
        ShowPreferences();
        var ui=preferences!;
        if(installation==null||ui.IdentityText.Text!=installation.Id||!ui.CopyId.IsEnabled||!ui.CopySupport.IsEnabled)
            throw new Exception("Missing Pip ID controls");
        if(menu.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(i=>i.Text is "Play" or "Pilot" or "Take a nap" or "How are you?"))throw new Exception("Simulation visible");
        Populate();
        var labels=menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Select(x=>x.Text).Skip(1);
        if(!labels.SequenceEqual(new[]{"Feed Pip","Trade desk…","Community…","Settings…","Spoken voice","Microphone","Click-through","Star Citizen","Bring to main monitor","Move to corner","Hide Pip","Quit Pip"}))throw new Exception("Unexpected right-click layout: "+string.Join(",",labels));
        var link=menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(m=>m.Text=="Star Citizen");
        if(!link.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Any(x=>x.Text=="Compass"))throw new Exception("Compass toggle");
        if(link.DropDownItems.Count==0||ui.UpdatesButton.Visibility!=(Updates.LocalBuild?Visibility.Collapsed:Visibility.Visible)||ui.VersionText.Text!="Pip "+Updates.Current)throw new Exception("Settings shortcuts");
        VoiceSettings();if(!ui.VoicePage.IsVisible)throw new Exception("Audio tab shortcut");
        ui.RunReview();
        if(p.Current.PilotName!="Nova"||message!=null)throw new Exception("Save name in quiet mode");
        if(p.VoiceCommands||listener!=null||p.VoiceShortcuts.Length!=1)throw new Exception("Command preferences");
        if(p.Current.Speech!=Talk.NonVerbose||p.Current.Sayings.Length!=2||!p.ClickThrough||p.Size!=152||p.FollowCursor)throw new Exception("Save preferences");
        ShowPreferences();preferences!.CancelReview();
        if(p.VoiceVolumePercent!=57||p.Current.Speech!=Talk.NonVerbose||p.Current.Sayings.Length!=2||p.Current.PilotName!="Nova")throw new Exception("Cancel preferences");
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
        CheckPicker();
        if(pages.Length!=5||Tabs.Children.Count!=5||Sayings.IsExpanded||Commands.IsExpanded)throw new Exception("Settings navigation");
        Select(Voices,1);
        for(int i=0;i<pages.Length;i++){
            Select(Tabs,i);UpdateLayout();
            if(i==1&&(MicState.IsVisible||SpeakerStatus.IsVisible))throw new Exception("Idle audio labels");
            if(i==4&&(PilotName.Text!=pilot.Bond||Jumps.Text!=pilot.Jumps.ToString("N0")||Briefing.IsVisible))
                throw new Exception("Memory summary");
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
        if(!IsVisible||Index(Tabs)!=0||!Sayings.IsExpanded)throw new Exception("Long line validation");
        Lines.Text="First\r\n\r\nSecond\r\nfirst";
        if(CallMe.Text!=""||NamePrompt.Visibility!=Visibility.Visible)throw new Exception("No implicit pilot name");
        CallMe.Text=" Nova ";
        if(!NameSample.Text.Contains("Nova")||live.Current.PilotName!="")throw new Exception("Name preview");
        for(int i=0;i<Moods.Children.Count;i++){
            Select(Moods,i);
            if(!PreviewText().Item1.Contains("Nova"))throw new Exception("Preview name "+i);
            CallMe.Text=" ";
            if(!PreviewText().Item1.Contains("pilot",StringComparison.OrdinalIgnoreCase))throw new Exception("Preview fallback "+i);
            CallMe.Text=" Nova ";
        }
        Select(Moods,0);
        if(Mic.IsChecked!=false)throw new Exception("Field defaults");

        if(Spoken.IsChecked!=true||Volume.Value!=72)throw new Exception("Voice defaults");
        SelectMic();UpdateLayout();
        Mic.IsChecked=true;
        if(!MicState.IsVisible||!MicState.Text.Contains("Save"))throw new Exception("Pending mic change");
        Mic.IsChecked=false;
        Volume.Value=0;
        if(Index(Tabs)!=1||Audition.IsEnabled||VolumeValue.Text!="0%")throw new Exception("Zero volume");
        Volume.Value=57;
        if(!Audition.IsEnabled||VolumeValue.Text!="57%")throw new Exception("Adjust volume");
        Spoken.IsChecked=false;

        Shortcuts.Text="bad phrase";Commit();
        if(!IsVisible||Index(Tabs)!=1||!Commands.IsExpanded)throw new Exception("Shortcut validation");
        Shortcuts.Text="jump time = are we there yet";
        Select(SpeechRow,1);Through.IsChecked=true;CursorLook.IsChecked=false;
        if(RateRow.IsEnabled)throw new Exception("Non-verbose frequency");
        Commit();
    }
    internal void CancelReview(){
        if(Spoken.IsChecked!=false||Volume.Value!=57)throw new Exception("Saved spoken voice");
        if(Index(SpeechRow)!=1||CallMe.Text!="Nova")throw new Exception("Reload choice");
        Volume.Value=13;CallMe.Text="Changed";
        Select(SpeechRow,0);Lines.Text="";Close();
    }
    internal void SaveName(string name,bool greet=true){
        Select(SpeechRow,0);Greet.IsChecked=greet;CallMe.Text=name;Commit();
    }
}
#endif
