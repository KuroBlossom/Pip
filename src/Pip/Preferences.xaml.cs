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
    static void Notice(TextBlock field,string? text){
        field.Text=text??"";
        field.Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
    }
    void UpdateSpeaker(){
        string state=Speaker?.Status??"";
        Audition.Content=Speaker?.Previewing==true?"Stop preview":"Hear Pip";
        int level=(int)Volume.Value;
        VolumeValue.Text=level+"%";
        Audition.IsEnabled=level>0||Speaker?.Previewing==true;
        Notice(SpeakerStatus,state.Length>0?state:TalkModes[Index(SpeechRow)]==Talk.Off?"Face only mutes speech.":null);
    }
    void PreviewSpeaker(){
        if(Speaker==null)return;
        if(Speaker.Previewing){Speaker.Stop(true);UpdateSpeaker();return;}
        if(Speaker.Active){Notice(SpeakerStatus,"Let Pip finish first.");return;}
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
        ShortcutHint.Text=valid?"One per line without “Pip”. Try “jump time = are we there yet”":message;
        return valid;
    }
    void RefreshAudio(){
        if(VoicePage.Visibility==Visibility.Visible){
            UpdateSpeaker();
            PreviewLine.Text=PreviewText().Item1;
            Notice(MicState,Mic.IsChecked!=live.VoiceCommands?(Mic.IsChecked==true?"Save to start listening.":"Save to stop listening."):
                ListenerText?.Invoke());
        }
    }
    void RecallMemory(){
        RefreshAudio();
        UpdatesButton.Content=UpdateText?.Invoke()??"Check for updates…";
        PilotName.Text=pilot.Bond;
        RefreshCollection();
        if(!MemoryPage.IsVisible){Notice(Briefing,null);return;}
        int min=(int)(pilot.CompanySeconds/60);
        Together.Text=$"{min/60}h {min%60:00}m";
        Jumps.Text=pilot.Jumps.ToString("N0");
        Steps.Text=pilot.Steps.ToString("N0");
        int remaining=pilot.PatWait(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Pets.Text=pilot.Pets.ToString("N0");
        NextPat.Text=remaining==0?"":"Next pat in "+remaining+"s";
        Snacks.Text=pilot.Meals.ToString("N0");
        Usual.Text=pilot.Usual() switch{
            Activity.Cargo=>"Hauling",Activity.Mining=>"Mining",Activity.Flight=>"Flying",
            Activity.Eva=>"EVA",Activity.OnFoot=>"On foot",Activity.Combat=>"Combat",
            Activity.Quantum=>"Quantum",_=>"None yet"
        };
        Moment.Text=brain?.Memory.Context()??"Quiet";
        Notice(Briefing,getMission?.Invoke() is MissionView job?
            job.Title+"\n"+job.Job.Objective+"\n"+job.Count+"     "+job.Clock+"     "+job.Forecast:null);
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
            if(i!=3)ViewCollection(false);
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
            face.B.Act(Event.CheckIn);face.B.Step(.55);face.InvalidateVisual();
        });
        for(int i=0;i<Voices.Children.Count;i++){
            portraitModel.Current.Voice=(Voice)i;
            ((RadioButton)Voices.Children[i]).ToolTip=portraitModel.Current.Description;
        }
        Populate(MissionRow,new[]{"Automatic","Pinned","Off"},i=>Refresh());
        Populate(TravelRow,TravelLabels,i=>Refresh());
        Populate(StyleRow,new[]{"Floating face","Tinted backdrop","Solid light"},i=>{
            portraitModel.Style=i;face.InvalidateVisual();RedrawGear();
        });
        Populate(ColorsRow,tones,i=>{portraitModel.Theme=i;ColorLabel.Text=tones[i];face.InvalidateVisual();RedrawGear();});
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
        BuildCollection();
        Select(Tabs,0);LoadChoices(profile);
    }
    void Refresh(){
        var mode=TalkModes[Index(SpeechRow)];
        RateRow.IsEnabled=Greet.IsEnabled=mode==Talk.Verbose;
        var rate=(Frequency)Index(RateRow);
        RateHint.Text=!RateRow.IsEnabled?"Requires Verbose":rate switch{
            Frequency.Rare=>"Every 6 to 10 min",
            Frequency.Regular=>"Every 3 to 5 min",
            Frequency.Often=>"Every 1 to 2½ min",
            _=>""
        };
        Notice(LineInfo,RateRow.IsEnabled&&rate!=Frequency.Off?null:"Enable Verbose and random remarks to use these.");
        Arrival.IsEnabled=Sounds.IsChecked==true&&Index(TravelRow)!=2;
        Arrival.Opacity=Arrival.IsEnabled?1:.5;
        Greet.Opacity=Greet.IsEnabled?1:.5;
        Notice(MissionHint,Index(MissionRow)==2?null:mode==Talk.Off?"Hidden in Face only mode.":
            mode==Talk.Alerts?"Deadline warnings only.":null);
        Notice(TravelHint,Index(TravelRow)==2?null:mode==Talk.Off?"Hidden in Face only mode.":
            mode==Talk.Alerts?"Final 10 seconds only.":null);
    }
    void PreviewName(){
        var name=Mind.CleanPilotName(CallMe.Text);
        NamePrompt.Visibility=CallMe.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        Notice(NameSample,name.Length==0?null:$"“Hey, {name}. Where to?”");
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
        if(pilot.Owns(draft))pilot.Worn=draft;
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
        win.SetUpIdentity(installation,usage,()=>test?installation:installation=Installation.Open(Profile.FileName,true));
        if(!test)win.Speaker=talkback;
        string previousName=b.M.PilotName;
        win.ListenerText=()=>listener?.State??"";
        win.ResetRequested+=ResetCompanion;
        win.Help.Click+=(_,_)=>Instructions();
        win.Privacy.Click+=(_,_)=>Notices(win);
        win.UpdateText=()=>UpdateLabel;
        win.UpdatesButton.Click+=(_,_)=>CheckRelease(true);
        win.Saved+=()=>{
            bool busy=speech.Priority>=3&&b.Now<speech.Until;
            if(!busy||b.M.Speech==Talk.Off)Dismiss(true);
            ScheduleAside();Topmost=p.Top;SetPass(p.ClickThrough);
            if((int)Width!=p.Size||Math.Abs(Height-p.Size*Portrait.CanvasHeight(p.Current.Worn)/256)>.1)Resize(p.Size);
            ConfigureAudio();art.InvalidateVisual();Save();
            if(!busy&&b.M.PilotName.Length>0&&b.M.PilotName!=previousName&&b.M.Greet&&b.M.Speech==Talk.Verbose)
                React(Event.Hello);
        };
        win.Closed+=(_,_)=>preferences=null;
        if(test){win.Opacity=0;win.ShowInTaskbar=false;win.ShowActivated=false;}
        win.Show();
    }
}
