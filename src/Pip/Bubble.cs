using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using static System.Math;
namespace Pocket;

sealed partial class Pet {
    readonly Speech speech=new();
    Window? bubble;
    bool spontaneous;
    Route? route,shownRoute;
    MissionView? mission,shownMission;
    double missionUntil;
    bool ShowMission=>mission.HasValue&&b.M.Missions!=MissionDisplay.Off&&
        b.M.Speech is Talk.Verbose or Talk.NonVerbose&&
        (b.M.Missions==MissionDisplay.Pinned||b.Now<missionUntil)&&
        (message==null||speech.Priority<3||speaking==Event.Deadline);
    static bool MissionCue(Event? e)=>e is Event.Tracking or Event.TaskChanged or Event.Objective or Event.Deadline;
    void UpdateMission(LinkUpdate update){
        var old=mission;
        mission=update.Playing?update.Mission:null;
        if(old?.Job!=mission?.Job){
            if(old is MissionView prior&&mission is MissionView current&&current.Job.SameJob(prior.Job)
               &&current.Job.HasCount&&current.Job.Done>prior.Job.Done)b.Progress();
            if(MissionCue(speaking))Dismiss();
            missionUntil=mission.HasValue?b.Now+12:0;
        }
        if(mission.HasValue&&(update.Cue is Event.Approach or Event.Land or Event.Bump or Event.Final or Event.Drop or Event.Deadline
             ||mission.Value.AfterJump.HasValue&&old?.AfterJump==null||mission.Value.Urgent&&old?.Urgent!=true))
            missionUntil=b.Now+10;
        if(update.Playing)b.Memory.Observe(update.Senses,mission,update.Panel,b.Now);
        else b.Memory.Clear();
    }
    string? message,detail,sensor;
    bool tradeMessage;
    Event? speaking;
    double lastRoute=-100;
    int drawnSize;
    double quietUntil,fadeAt;
    double glanceAt,gazeUntil,aimX,aimY;
    bool ShowTimer=>route is Route r&&b.M.Speech!=Talk.Off&&b.M.Travel!=TravelDisplay.Off&&
        (r.Final||b.M.Speech!=Talk.Alerts&&b.M.Travel==TravelDisplay.Live);
    void ClearTelemetry(){
        bool active=route.HasValue||senses.HasValue||mission.HasValue||b.Memory.ConnectedUntil>=0;
        mission=null;missionUntil=0;b.Memory.Clear();gunUntil=0;
        route=null;senses=null;tradingFix=null;
        if(active)Dismiss(true);
    }
    void ApplyTelemetry(LinkUpdate update){
        if(update.Stage!=Stage.Online){ClearTelemetry();return;}
        if(!update.Playing&&(senses!=null||mission!=null||b.Memory.ConnectedUntil>=0))ClearTelemetry();
        tradingFix=update.Playing?update.TradingFix:null;
        UpdateMission(update);
        senses=update.Senses;sensedAt=b.Now;
        if(senses?.Shooting==true)gunUntil=b.Now+.24;
        if(update.Started&&(update.Cue!=Event.Jump||!speech.Allowed(Event.Jump,b.Now))){
            b.M.Jumps=Min(9999999,b.M.Jumps+1);Schedule();
        }
        var previousRoute=route;
        route=update.Panel;lastRoute=b.Now;
        if((!route.HasValue&&previousRoute.HasValue||route?.Aligning!=previousRoute?.Aligning)&&
            speaking is Event.Jump or Event.Aligned or Event.Cruise or Event.Final or Event.Near)Dismiss();
        if(update.Cue is Event cue){
            if(MissionCue(cue)&&b.M.Missions==MissionDisplay.Off){
                if(cue!=Event.Deadline)React(cue);
                return;
            }
            if(Speech.Timing(cue)&&b.M.Travel==TravelDisplay.Off){React(cue);return;}
            if(cue==Event.Aligned&&b.M.Travel==TravelDisplay.Calls)return;
            sensor=ShowMission&&MissionCue(cue)?null:update.Detail;
            if(cue==Event.Near&&!ShowTimer&&route.HasValue)sensor="ETA   "+route.Value.Value;
            if(Dialogue.Priority(cue)>=3)quietUntil=b.Now+14;
            try{React(cue);}finally{sensor=null;}
        }
    }
    void ScheduleAside()=>nextAside=b.Now+Remarks.Delay(b.M.Remarks);
    // Look toward the actual speech panel, then let the gaze drift around the cockpit.
    void LookAround(ref double x,ref double y){
        if(b.Expression is Face.Alarm or Face.Sleep or Face.Flinch||art.Moving)return;
        if(bubble?.IsVisible==true&&bubble.Content is Balloon box&&
            (b.Now-shownAt<1.15||ShowTimer&&(route?.Final==true||b.Now%9<1.5))){
            x=Clamp((box.Width/2-box.Tail)/100,-1,1);
            y=box.Below?.92:-.94;
            return;
        }
        if(x!=0||y!=0||b.Expression is not (Face.Calm or Face.Curious or Face.Snug))return;
        if(b.Now>=glanceAt){
            aimX=(Random.Shared.NextDouble()-.5)*1.65;aimY=(Random.Shared.NextDouble()-.5)*1.25;
            gazeUntil=b.Now+.44+.87*Random.Shared.NextDouble();
            glanceAt=gazeUntil+1.9+Random.Shared.NextDouble()*(7-b.M.Curiosity*4);
        }
        if(b.Now<gazeUntil){x=aimX;y=aimY;}
    }
    double shownAt;
    double nextAside;
    public static (int x,int y,double tip,bool below) Anchor(System.Drawing.Rectangle area,System.Drawing.Rectangle face,int width,int height,bool dressed=false){
        int center=face.Left+face.Width/2;
        int x=Clamp(center-width/2,area.Left+4,Max(area.Left+4,area.Right-width-4));
        int overlap=dressed?0:face.Height/6;
        int top=face.Top+overlap-height;
        bool below=top<area.Top+4;
        int y=Clamp(below?face.Bottom-overlap:top,area.Top+4,Max(area.Top+4,area.Bottom-height-4));
        return (x,y,(center-x)/(double)width,below);
    }
    void Dismiss(bool clear=false){
        if(message!=null||clear||!IsVisible||art.Moving)talkback.Stop();
        if(bubble!=null&&bubble.IsVisible)bubble.Hide();
        message=detail=null;speaking=null;tradeMessage=false;shownRoute=null;shownMission=null;
        if(bubble!=null)bubble.Content=null;
        if(clear)speech.Clear();
    }
    void React(Event e){
        if(LinkLocked&&!speech.Allowed(e,b.Now)){
            if(e is Event.Bump or Event.Land)b.ObserveLanding(e==Event.Land);
            return;
        }
        b.Act(e);
    }
    void Cue(Event e){
        if(!IsVisible||MissionCue(e)&&b.M.Missions==MissionDisplay.Off||Speech.Timing(e)&&b.M.Travel==TravelDisplay.Off)return;
        bool arrival=e is Event.Near or Event.Final or Event.Drop;
        if(p.Chimes&&!test&&!talkback.Active&&!spontaneous&&e!=Event.Hello&&(!arrival||b.M.ArrivalChime)&&
            (b.M.Speech is Talk.Off or Talk.Verbose||Dialogue.Priority(e)>=3||e==Event.Final))Chirps.Play(e,b.M.Furious);
        string? line=speech.Choose(b,e,spontaneous);
        ScheduleAside();
        if(line!=null){
            string? custom=null;
            if(e==Event.CheckIn&&spontaneous&&b.M.Speech==Talk.Verbose&&!b.Memory.Cargo&&!b.M.Shy&&!b.M.Annoyed&&b.Now-lastThought>420&&route==null&&senses?.Thought(b.M.Voice,thoughtIndex++) is { } note){
                lastThought=b.Now;line=note.line;custom=note.value;
            }
            bool essential=e is Event.SystemFault or Event.Deadline or Event.Drop or Event.Near;
            speaking=e;Say(line,essential||b.M.ShowReadings?custom??sensor:null);
            ReadLine(line,e);
        }
        else if(b.Now>=speech.Until&&e!=Event.Pat)Dismiss();
    }
    void Say(string text,string? value,bool trade=false){
        message=text;detail=value;tradeMessage=trade;
        RefreshHud(true);
    }
    void RefreshHud(bool changed=false){
        var nav=ShowTimer?route:null;
        var job=ShowMission?mission:null;
        if(message==null&&nav==null&&job==null){Dismiss();return;}
        if(!changed&&bubble?.IsVisible==true&&shownRoute==nav&&shownMission==job&&drawnSize==p.Size)return;
        if(!IsVisible||art.Moving||hwnd==IntPtr.Zero)return;
        if(bubble==null){
            var win=bubble=new Window{
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false,
                AllowsTransparency=true,Background=Brushes.Transparent,Topmost=Topmost,IsHitTestVisible=false,
                Focusable=false,Title="Pip speech",Opacity=0
            };
            win.SourceInitialized+=(_,_)=>{
                IntPtr w=new WindowInteropHelper(win).Handle;
                SetWindowLong(w,-20,GetWindowLong(w,-20)|0x080000A0);
            };
        }
        var area=Forms.Screen.FromHandle(hwnd).WorkingArea;
        var scale=VisualTreeHelper.GetDpi(this);
        double font=Clamp(15.6+(p.Size-112)/82.0,15.6,19);
        double ideal=tradeMessage?400:job.HasValue?Clamp(p.Size+184,352,418):nav.HasValue?Clamp(p.Size+149,322,386):Clamp(p.Size+118,270,368);
        var drawing=new Balloon(message??"",message==null?0:speech.Priority,font,scale.PixelsPerDip,
            Min(area.Width/scale.DpiScaleX-12,ideal),nav,detail,job,tradeMessage);
        bool visible=bubble.IsVisible;
        drawnSize=p.Size;shownRoute=nav;shownMission=job;
        bubble.Topmost=Topmost;
        bubble.Width=drawing.Width;bubble.Height=drawing.Height;bubble.Content=drawing;
        if(!visible){fadeAt=b.Now;bubble.Opacity=0;bubble.Show();}
        var w=new WindowInteropHelper(bubble).Handle;
        GetWindowRect(hwnd,out var f);
        var face=System.Drawing.Rectangle.FromLTRB(f.L,f.T,f.R,f.B);
        int width=(int)Ceiling(drawing.Width*scale.DpiScaleX),height=(int)Ceiling(drawing.Height*scale.DpiScaleY);
        var pos=Anchor(area,face,width,height,b.M.Worn!=Accessory.None);
        drawing.Tail=pos.tip*drawing.Width;drawing.Below=pos.below;drawing.InvalidateVisual();
        SetWindowPos(w,Topmost?(IntPtr)(-1):(IntPtr)0,pos.x,pos.y,width,height,0x0010);
        if(!visible||changed)shownAt=b.Now;
    }
    void TickSpeech(){
        if((route!=null||mission!=null||senses!=null)&&b.Now-lastRoute>2.5)ClearTelemetry();
        if(!IsVisible||art.Moving||menu.Visible){Dismiss();return;}
        if(message!=null&&b.Now>=speech.Until){
            message=detail=null;speaking=null;tradeMessage=false;
            if(ShowTimer||ShowMission)RefreshHud(true);
        }
        if(ShowTimer||ShowMission||message!=null||bubble?.IsVisible==true)RefreshHud();
        if(bubble?.IsVisible==true&&!test){
            double remaining=ShowTimer||ShowMission?1:(speech.Until-b.Now)/.34;
            bubble.Opacity=Clamp(Min((b.Now-fadeAt)/.14,remaining),0,1);
        }
        if(b.Now>quietUntil&&route==null&&b.Now>=nextAside&&b.M.Speech==Talk.Verbose&&
           b.M.Remarks!=Frequency.Off&&b.Expression==Face.Calm&&b.Now>=speech.Until&&
           !b.Memory.Tense(b.Now)&&b.Memory.Activity!=Activity.Combat&&settings==null&&preferences==null&&b.Now-b.LastEvent>25&&
           senses?.Shooting!=true&&senses?.Oxygen is not <.75f&&senses?.Health is not <.5f&&
           (!LinkLocked||b.InFlight)){
            spontaneous=true;
            try{b.Act(Event.CheckIn);}finally{spontaneous=false;}
        }
    }
}
