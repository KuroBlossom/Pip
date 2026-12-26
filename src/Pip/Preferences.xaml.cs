using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Pocket;

internal partial class Preferences : Window {
    public static readonly Talk[] TalkModes={Talk.Verbose,Talk.NonVerbose,Talk.Alerts,Talk.Off};
    public static readonly string[] TalkLabels={"Verbose","Non-verbose","Alerts only","Face only"};
    public static readonly string[] TravelLabels={"Live timer","Arrival calls only","Off"};
    static readonly string[] tones={"HUD blue","Sky","Lilac","Rose","Honey","Phosphor green"};
    readonly Profile portraitModel=new();
    readonly Portrait face;
    readonly FrameworkElement[] pages;
    readonly Profile live;
    readonly Mind pilot;
    public event Action? Saved,ResetRequested;
    readonly int[] sizes;
    readonly System.Windows.Threading.DispatcherTimer pulse=new();
    readonly Brain? brain;
    readonly Func<MissionView?>? getMission;
    internal Func<string>? ListenerText,UpdateText;
    internal Talkback? Speaker;
    (string,Delivery) PreviewText(){
        var name=Mind.CleanPilotName(CallMe.Text);
        var (line,mood)=Index(Moods) switch{
            1=>("So... you saved me a seat, {name}?",Delivery.Bashful),
            2=>("{name}. We talked about the landing gear.",Delivery.Grumpy),
            3=>("We're coming out of quantum. Eyes up, {name}!",Delivery.Warning),
            4=>("We’ve got "+HudText.Range(3.72e9)+" left, {name}.",Delivery.Normal),
            _=>("There you are, {name}! Ready for another flight?",Delivery.Happy)
        };
        return (Mind.Address(line,name),mood);
    }
    void UpdateSpeaker(){
        string state=Speaker?.Status??"";
        Audition.Content=Speaker?.Previewing==true?"Stop preview":"Hear Pip";
        int level=(int)Volume.Value;
        VolumeValue.Text=level+"%";
        Audition.IsEnabled=level>0||Speaker?.Previewing==true;
        SpeakerStatus.Text=state.Length>0?state:level==0?"Muted at 0%. Raise the slider to hear Pip.":TalkModes[Index(SpeechRow)]==Talk.Off?
            "Face only mutes spoken lines. You can still hear Pip here.":
            "Relay   /   Cockpit speaker   ·   Voice runs locally and needs no microphone.";
    }
    void PreviewSpeaker(){
        if(Speaker==null)return;
        if(Speaker.Previewing){Speaker.Stop(true);UpdateSpeaker();return;}
        if(Speaker.Active){SpeakerStatus.Text="Let Pip finish first.";return;}
        var (line,mood)=PreviewText();
        Speaker.Speak(line,mood,(int)Volume.Value,true);UpdateSpeaker();
    }
    void SetUpCommands(){
        Shortcuts.TextChanged+=(_,_)=>ValidateShortcuts();
        Mic.Checked+=(_,_)=>RefreshAudio();Mic.Unchecked+=(_,_)=>RefreshAudio();
    }
    string[] ShortcutLines()=>Shortcuts.Text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
    bool ValidateShortcuts(){
        bool valid=PhraseBook.Build(ShortcutLines(),out _,out string message);
        ShortcutHint.Foreground=valid?Brushes.LightSteelBlue:Brushes.LightSalmon;
        ShortcutHint.Text=valid?"Up to 32 phrases, one per line. Leave out “Pip”. Try    jump time = are we there yet":message;
        return valid;
    }
    void RefreshAudio(){
        if(VoicePage.Visibility==Visibility.Visible){
            UpdateSpeaker();
            PreviewLine.Text=PreviewText().Item1;
            MicState.Text=Mic.IsChecked!=live.VoiceCommands?(Mic.IsChecked==true?"Save to start listening.":"Save to stop listening."):
                ListenerText?.Invoke()??"Microphone off";
            MicState.ToolTip=MicState.Text;
        }
    }
    void RecallMemory(){
        RefreshAudio();
        UpdatesButton.Content=UpdateText?.Invoke()??"Check for updates…";
        static string Count(int n,string noun)=>n+" "+noun+(n==1?"":"s");
        PilotName.Text=pilot.Bond+"    /    "+Count(pilot.Jumps,"jump")+" together" + (pilot.Close?"    ♥":"");
        if(!MemoryPage.IsVisible){Briefing.Text="";return;}
        var m=pilot;
        BondNote.Text=m.Shy?"Pip is still getting to know you. Pet him, offer him a snack or take him along for a flight.":m.Close?"Pip trusts you completely. He remembers your habits and looks forward to your return.":"Pip is getting comfortable. Shared flights, kind gestures and time together help him open up.";
        int min=(int)(m.Together/60);
        Journey.Text=$"{min/60}h {min%60:00}m together    /    {Count(m.Jumps,"jump")}    /    {Count(m.Steps,"objective update")}";
        string favorite=m.Usual() switch{
            Activity.Cargo=>"We spend a lot of time hauling.",Activity.Mining=>"We spend a lot of time mining.",
            Activity.Flight=>"We spend a lot of time in the air.",Activity.Eva=>"We spend a lot of time in EVA.",
            Activity.OnFoot=>"We spend a lot of time on foot.",Activity.Combat=>"We’ve seen a lot of action.",
            Activity.Quantum=>"We’ve spent a lot of time in quantum.",_=>"I’m still learning your routine."
        };
        Habits.Text=$"{Count(m.Pets,"pet")}   ·   {Count(m.Meals,"snack")}\n"+favorite;
        string now=brain?.Memory.Context()??"Quiet";
        if(brain!=null){
            var memory=brain.Memory;
            string thought=memory.Tense(brain.Now)?"Keeping watch":memory.Recent(Event.Snack,brain.Now)?"Thinking about that snack":
                memory.Recent(Event.Pat,brain.Now)?"Feeling cared for":
                memory.Recent(Event.Objective,brain.Now)?"Keeping track of our progress":memory.Recent(Event.Recovered,brain.Now)?"Catching my breath":"";
            if(thought!="")now+="    /    "+thought;
        }
        Moment.Text=now;
        Briefing.Text=getMission?.Invoke() is MissionView job?
            job.Title+"\n"+job.Job.Objective+"\n"+job.Count+"     "+job.Clock+"     "+job.Forecast:
            "No active mission data. Pip follows the contract you track in Star Citizen.";
    }
    static void Select(Panel row,int index)=>((RadioButton)row.Children[index]).IsChecked=true;
    internal void SelectAudio()=>Select(Tabs,1);
    internal void SelectMic(){SelectAudio();Mic.Focus();Mic.BringIntoView();}
    internal void SetVoiceMode(Talk value)=>Select(SpeechRow,Array.IndexOf(TalkModes,value));
    static int Index(Panel row)=>row.Children.OfType<RadioButton>().Select((x,i)=>x.IsChecked==true?i:-1).FirstOrDefault(i=>i>=0,0);
    void Populate(UniformGrid row,string[] names,Action<int> action){
        for(int i=0;i<names.Length;i++){
            int n=i;
            var item=new RadioButton{Content=names[n],GroupName=row.Name,Style=(Style)FindResource(row==Tabs?"Nav":"Choice")};
            AutomationProperties.SetName(item,names[n]);
            item.Checked+=(_,_)=>action(n);
            row.Children.Add(item);
        }
    }
    public Preferences(Profile profile,Brain? brain=null,Func<MissionView?>? getMission=null){
        this.brain=brain;this.getMission=getMission;
        live=profile;pilot=profile.Current;
        InitializeComponent();Icon=Brand.Face;
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-16);Height=Math.Min(Height,SystemParameters.WorkArea.Height-16);
        pulse.Interval=TimeSpan.FromSeconds(1);pulse.Tick+=(_,_)=>RecallMemory();
        Closed+=(_,_)=>{pulse.Stop();if(Speaker?.Previewing==true)Speaker.Stop(true);};
        Loaded+=(_,_)=>{RecallMemory();pulse.Start();};
        pages=new FrameworkElement[]{Companion,VoicePage,Flight,Display,MemoryPage};
        SetUpCommands();
        face=new Portrait(new Brain(portraitModel)){Width=90,Height=62,IsHitTestVisible=false};
        IconFace.Content=face;
        Header.MouseLeftButtonDown+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed&&!CloseTop.IsMouseOver)DragMove();};
        Populate(Tabs,new[]{"Companion","Voice & Mic","Flight HUD","Appearance","Memory"},i=>{
            foreach(var page in pages)page.Visibility=page==pages[i]?Visibility.Visible:Visibility.Collapsed;
            Viewport.ScrollToTop();RecallMemory();
        });
        Populate(SpeechRow,TalkLabels,i=>Refresh());
        Populate(Moods,new[]{"Happy","Shy","Grumpy","Alert","Flight"},_=>PreviewLine.Text=PreviewText().Item1);
        Select(Moods,0);
        Volume.ValueChanged+=(_,_)=>{
            if(Speaker?.Previewing==true)Speaker.Stop(true);
            UpdateSpeaker();
        };
        VersionText.Text="Pip "+Updates.Current;
        UpdatesButton.Visibility=Updates.LocalBuild?Visibility.Collapsed:Visibility.Visible;
        foreach(var section in new[]{Sayings,Commands}){
            section.Expanded+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>section.BringIntoView()));
        }
        Audition.Click+=(_,_)=>PreviewSpeaker();
        Populate(RateRow,Enum.GetNames<Frequency>(),i=>Refresh());
        Populate(Voices,Enum.GetNames<Voice>(),i=>{
            portraitModel.Current.Voice=(Voice)i;
            VoiceHint.Text=portraitModel.Current.Description;
            face.B.Act(Event.CheckIn);face.B.Step(.55);face.InvalidateVisual();
        });
        Populate(MissionRow,new[]{"Automatic","Pinned","Off"},i=>Refresh());
        Populate(TravelRow,TravelLabels,i=>Refresh());
        Populate(StyleRow,new[]{"Floating face","Tinted backdrop","Solid light"},i=>{
            portraitModel.Style=i;face.InvalidateVisual();
        });
        Populate(ColorsRow,tones,i=>{portraitModel.Theme=i;ColorLabel.Text=tones[i];face.InvalidateVisual();});
        var colors=new[]{"#53B7FF","#47E4FF","#C494FF","#FF789E","#FFB955","#48FF89"};
        for(int i=0;i<colors.Length;i++){
            var cell=(RadioButton)ColorsRow.Children[i];cell.ToolTip=tones[i];
            cell.Content=new Ellipse{Width=22,Height=22,Fill=(Brush)new BrushConverter().ConvertFromString(colors[i])!};
        }
        sizes=new[]{112,152,184,232,304,400,profile.Size}.Distinct().OrderBy(x=>x).ToArray();
        Populate(Sizes,sizes.Select(x=>x.ToString()).ToArray(),i=>PixelLabel.Text=sizes[i]+" px");
        portraitModel.Current.Trust=pilot.Trust;
        CallMe.MaxLength=Mind.PilotNameLimit;
        CallMe.TextChanged+=(_,_)=>PreviewName();
        Lines.TextChanged+=(_,_)=>ValidateLines();
        Sounds.Checked+=(_,_)=>Refresh();Sounds.Unchecked+=(_,_)=>Refresh();
        CloseTop.Click+=(_,_)=>Close();Cancel.Click+=(_,_)=>Close();
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        Reset.ToolTip="Erase memories, settings and pairing and start over.";
        Reset.Click+=(_,_)=>ResetRequested?.Invoke();
        Apply.Click+=(_,_)=>Commit();
        Select(Tabs,0);LoadChoices(profile);
    }
    void Refresh(){
        var mode=TalkModes[Index(SpeechRow)];
        SpeechHint.Text=mode switch{
            Talk.Verbose=>"Full sentences, personal reactions and occasional comments when things are quiet.",
            Talk.NonVerbose=>"Short flight updates and warnings. No small talk or automatic greetings.",
            Talk.Alerts=>"Warnings and the final quantum countdown. Routine messages stay hidden.",
            _=>"Keep expressions and hide all messages and timers. Chirps are controlled separately."
        };
        RateRow.IsEnabled=Greet.IsEnabled=mode==Talk.Verbose;
        var rate=(Frequency)Index(RateRow);
        RateHint.Text=!RateRow.IsEnabled?"Choose Verbose to enable casual remarks.":rate switch{
            Frequency.Off=>"Pip will only speak in response to events or interactions.",
            Frequency.Rare=>"Roughly every 6–10 minutes of quiet time.",
            Frequency.Regular=>"Roughly every 3–5 minutes of quiet time.",
            _=>"Roughly every 1–2½ minutes of quiet time."
        };
        LineInfo.Text=RateRow.IsEnabled&&rate!=Frequency.Off?"These lines join Pip’s usual remarks.":"To see these lines, select Verbose and enable random remarks.";
        Arrival.IsEnabled=Sounds.IsChecked==true&&Index(TravelRow)!=2;
        Arrival.Opacity=Arrival.IsEnabled?1:.5;
        Greet.Opacity=Greet.IsEnabled?1:.5;
        MissionHint.Text=Index(MissionRow)==2?"Mission messages and timer reminders are off.":
            mode==Talk.Off?"Face only hides the mission HUD.":mode==Talk.Alerts?"Only deadline warnings appear.":
            Index(MissionRow)==1?"Keep the current objective and mission clock visible while tracking.":
            "Show updates at objective changes, on approach and near deadlines.";
        TravelHint.Text=mode==Talk.Off?"Face only hides the quantum HUD. Choose another speech mode to show it.":
            Index(TravelRow)==2?"The timer and arrival calls are off.":mode==Talk.Alerts?"Alerts only shows the last 10 seconds of a jump.":
            Index(TravelRow)==1?"See arrival cues and the final countdown without a constant timer.":
            "Watch calibration, destination, time and remaining distance as the game reports them.";
    }
    void PreviewName(){
        var name=Mind.CleanPilotName(CallMe.Text);
        NamePrompt.Visibility=CallMe.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        NameSample.Text=name.Length==0?"Leave blank for “pilot” in speech and text. Saved on this PC.":$"“Hey, {name}. Where to?”";
    }
    void LoadChoices(Profile profile){
        var m=profile.Current;
        CallMe.Text=m.PilotName;PreviewName();
        Select(SpeechRow,Array.IndexOf(TalkModes,m.Speech));
        Spoken.IsChecked=profile.Spoken;Volume.Value=profile.VoiceVolumePercent;UpdateSpeaker();
        Select(Voices,(int)m.Voice);Select(RateRow,(int)m.Remarks);
        Select(MissionRow,(int)m.Missions);Select(TravelRow,(int)m.Travel);Select(ColorsRow,profile.Theme);Select(StyleRow,profile.Style);
        Lines.Text=string.Join(Environment.NewLine,m.Sayings);
        Greet.IsChecked=m.Greet;Weapons.IsChecked=m.Alerts.Weapons;Shields.IsChecked=m.Alerts.Shields;
        Numbers.IsChecked=m.ShowReadings;Arrival.IsChecked=m.ArrivalChime;Sounds.IsChecked=profile.Chimes;
        Select(Sizes,Array.IndexOf(sizes,profile.Size));Always.IsChecked=profile.Top;Through.IsChecked=profile.ClickThrough;
        CursorLook.IsChecked=profile.FollowCursor;Motion.IsChecked=profile.ShipMotion;
        Mic.IsChecked=profile.VoiceCommands;
        Shortcuts.Text=string.Join(Environment.NewLine,profile.VoiceShortcuts);
        Refresh();ValidateLines();ValidateShortcuts();
    }
    string[] ReadLines()=>Lines.Text.Split('\n').Select(HudText.Clean).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    bool ValidateLines(){
        var lines=ReadLines();
        bool valid=lines.Length<=500&&lines.All(line=>line.Length<=80);
        Counter.Foreground=valid?Brushes.LightSteelBlue:Brushes.LightSalmon;
        Counter.Text=valid?$"{lines.Length} of 500 lines":"Use 500 lines or fewer, with a maximum of 80 characters each.";
        return valid;
    }
    void Commit(){
        if(!ValidateLines()){Select(Tabs,0);Sayings.IsExpanded=true;Lines.Focus();Lines.BringIntoView();return;}
        if(!ValidateShortcuts()){SelectAudio();Commands.IsExpanded=true;Shortcuts.Focus();Shortcuts.BringIntoView();return;}
        if(live.Current!=pilot){Close();return;}
        pilot.PilotName=Mind.CleanPilotName(CallMe.Text);
        live.VoiceCommands=Mic.IsChecked==true;
        live.Spoken=Spoken.IsChecked==true;live.VoiceVolumePercent=(int)Volume.Value;
        live.VoiceShortcuts=ShortcutLines();
        pilot.Speech=TalkModes[Index(SpeechRow)];
        pilot.Voice=(Voice)Index(Voices);pilot.Remarks=(Frequency)Index(RateRow);
        pilot.Missions=(MissionDisplay)Index(MissionRow);
        pilot.Travel=(TravelDisplay)Index(TravelRow);
        pilot.Sayings=ReadLines();pilot.Greet=Greet.IsChecked==true;
        pilot.Alerts.Weapons=Weapons.IsChecked==true;pilot.Alerts.Shields=Shields.IsChecked==true;
        pilot.ShowReadings=Numbers.IsChecked==true;pilot.ArrivalChime=Arrival.IsChecked==true;
        live.Theme=Index(ColorsRow);live.Style=Index(StyleRow);live.Size=sizes[Index(Sizes)];
        live.Top=Always.IsChecked==true;live.ClickThrough=Through.IsChecked==true;live.Chimes=Sounds.IsChecked==true;
        live.FollowCursor=CursorLook.IsChecked==true;live.ShipMotion=Motion.IsChecked==true;
        Saved?.Invoke();Close();
    }
}

sealed partial class Pet{
    Preferences? preferences;
    void ShowPreferences(){
        if(preferences!=null){preferences.Activate();return;}
        var win=preferences=new Preferences(p,b,()=>mission);
        if(!test)win.Speaker=talkback;
        string previousName=b.M.PilotName;
        win.ListenerText=()=>listener==null?"Microphone off":listener.State+(heard.Length>0?"    /    "+heard:"");
        win.ResetRequested+=ResetCompanion;
        win.Help.Click+=(_,_)=>Instructions();
        win.Privacy.Click+=(_,_)=>Notices(win);
        win.UpdateText=()=>UpdateLabel;
        win.UpdatesButton.Click+=(_,_)=>CheckRelease(true);
        win.Saved+=()=>{
            bool busy=speech.Priority>=3&&b.Now<speech.Until;
            if(!busy||b.M.Speech==Talk.Off)Dismiss(true);
            ScheduleAside();Topmost=p.Top;SetPass(p.ClickThrough);
            if((int)Width!=p.Size)Resize(p.Size);
            ConfigureAudio();art.InvalidateVisual();Save();
            if(!busy&&b.M.PilotName.Length>0&&b.M.PilotName!=previousName&&b.M.Greet&&b.M.Speech==Talk.Verbose)
                React(Event.Hello);
        };
        win.Closed+=(_,_)=>preferences=null;
        if(test){win.Opacity=0;win.ShowInTaskbar=false;win.ShowActivated=false;}
        win.Show();
    }
}
