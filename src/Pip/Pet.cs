using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;
using static System.Math;
using DPoint=System.Drawing.Point;
using Color=System.Drawing.Color;

namespace Pocket;

sealed class Palette : Forms.ProfessionalColorTable {
    static Color bg=Color.FromArgb(22,30,43),light=Color.FromArgb(48,68,83),border=Color.FromArgb(64,82,95);
    public override Color ToolStripDropDownBackground=>bg;
    public override Color ImageMarginGradientBegin=>bg;
    public override Color ImageMarginGradientMiddle=>bg;
    public override Color ImageMarginGradientEnd=>bg;
    public override Color MenuItemSelected=>light;
    public override Color MenuItemBorder=>light;
    public override Color MenuBorder=>border;
    public override Color SeparatorDark=>border;
    public override Color SeparatorLight=>bg;
    public override Color CheckBackground=>light;
    public override Color CheckSelectedBackground=>light;
    public override Color CheckPressedBackground=>light;
}
sealed class Renderer : Forms.ToolStripProfessionalRenderer{
    public Renderer():base(new Palette()){RoundedEdges=false;}
    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e){
        var r=e.ImageRectangle;
        using var b=new SolidBrush(Color.FromArgb(109,213,255));
        e.Graphics.FillEllipse(b,r.Left+4,r.Top+4,8,8);
    }
    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
        e.TextColor=e.Item.Enabled?Color.WhiteSmoke:Color.FromArgb(139,217,255);
        base.OnRenderItemText(e);
    }
}
sealed partial class Pet : Window {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Edges rect);
    [StructLayout(LayoutKind.Sequential)] struct Edges{public int L,T,R,B;}
    readonly Profile p;
    readonly Brain b;
    readonly Portrait art;
    readonly DispatcherTimer clock=new(DispatcherPriority.Background);
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly Forms.ContextMenuStrip menu=new();
    readonly Forms.NotifyIcon tray=new();
    readonly Forms.ToolStripProfessionalRenderer renderer=new Renderer();
    readonly EventWaitHandle? recall;
    readonly bool test;
    readonly Icon icon;
    readonly Font font=new("Segoe UI",10f);
    IntPtr hwnd;
    bool pressing,pass,dirty;
    DPoint anchor,origin,lastMouse;
    double saveDue,lastGaze=-99,lastHover=-99,lastMenuPoll;
    int originalFlags;
    string status="Pip";
    Installation? installation;
    readonly Usage? usage;
    public Pet(EventWaitHandle? signal,bool testing=false){
        recall=signal;test=testing;
        p=test?new Profile():Profile.Read();
        installation=test?new Installation(Guid.NewGuid()):Installation.Open(Profile.FileName);
        usage=test?null:Usage.Open(Profile.FileName);
        community=CommunityClient.Open(test);
        b=new Brain(p);
        art=new Portrait(b);
        Title="Pip";ShowInTaskbar=false;ShowActivated=false;
        WindowStyle=WindowStyle.None;AllowsTransparency=true;
        Background=System.Windows.Media.Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;Topmost=p.Top;
        Width=p.Size;Height=p.Size*Portrait.CanvasHeight(p.Current.Worn)/256;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Left=SystemParameters.WorkArea.Right-Width-8;Top=SystemParameters.WorkArea.Bottom-Height-7;
        Content=art;
        if(test)Opacity=0;
        icon=Brand.Tray();Icon=Brand.Face;
        menu.Renderer=renderer;menu.Font=font;
        menu.Items.Add(status);
        menu.Opening+=(_,e)=>{Populate();e.Cancel=false;};
        tray.Icon=icon;tray.Text=status;tray.ContextMenuStrip=menu;
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)Recall();};
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            originalFlags=(GetWindowLong(hwnd,-20)|0x08000080)&~0x20;
            SetPass(p.ClickThrough);
        };
        Loaded+=(_,_)=>{
            if(!test)tray.Visible=true;
            if(usage?.NeedsNotice==true&&installation!=null){
                tray.ShowBalloonTip(8000,"Pip usage counts","Pip shares a random ID and version once per active day. Turn this off in Settings under Memory.",Forms.ToolTipIcon.Info);
                usage.SetEnabled(true);
            }
            if(p.X!=int.MinValue && p.Y!=int.MinValue) Place(p.X,p.Y); else Corner(3);
            b.Step(watch.Elapsed.TotalSeconds);
            StartLink();
            ConfigureAudio();
            if(!test&&p.CheckUpdates&&!Updates.LocalBuild)CheckRelease(false);
            ScheduleAside();
            if(!test&&b.M.Greet&&b.M.Speech==Talk.Verbose)React(Event.Hello);
            clock.Interval=TimeSpan.FromMilliseconds(40);clock.Tick+=Tick;clock.Start();
        };
        b.OnCue=Cue;
        b.OnChange=Schedule;
        Closed+=(_,_)=>{
            compassWindow?.Close();usage?.Dispose();ShutdownCommunity();ShutdownTrade();listener?.Dispose();listener=null;talkback.Dispose();
            StopUpdates();clock.Stop();bubble?.Close();bubble=null;preferences?.Close();StopLink();if(!replacing)Save();
            tray.Visible=false;tray.Dispose();menu.Dispose();font.Dispose();icon.Dispose();
        };
        art.Cursor=Cursors.Hand;
        art.MouseLeftButtonDown+=(_,e)=>{
            if(pass)return;
            pressing=true;anchor=Forms.Cursor.Position;
            GetWindowRect(hwnd,out var r);origin=new DPoint(r.L,r.T);
            art.CaptureMouse();e.Handled=true;
        };
        art.MouseMove+=(_,e)=>{
            if(pass)return;
            var pt=Forms.Cursor.Position;
            lastHover=b.Now;
            if(pressing && e.LeftButton==MouseButtonState.Pressed){
                int x=pt.X-anchor.X,y=pt.Y-anchor.Y;
                if(art.Moving||Abs(x)+Abs(y)>5){
                    art.Moving=true;SetWindowPos(hwnd,IntPtr.Zero,origin.X+x,origin.Y+y,0,0,0x15);
                }
            }
        };
        art.MouseLeftButtonUp+=(_,e)=>{
            if(!pressing)return;
            bool dragged=art.Moving;
            pressing=art.Moving=false;art.ReleaseMouseCapture();
            if(dragged){GetWindowRect(hwnd,out var r);Place(r.L,r.T);b.Act(Event.Wake);}
            else React(Event.Pat);
            e.Handled=true;
        };
        art.LostMouseCapture+=(_,_)=>{art.Moving=pressing=false;};
        art.MouseRightButtonUp+=(_,e)=>{if(!pass){Dismiss();menu.Show(Forms.Cursor.Position);}e.Handled=true;};
        art.MouseWheel+=(_,e)=>{if(!pass)Resize(p.Size+(e.Delta>0?16:-16));e.Handled=true;};
    }
    IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x21){handled=true;return (IntPtr)3;}
        if(pass&&msg==0x84){handled=true;return (IntPtr)(-1);}
        if(msg==0x7e) Dispatcher.BeginInvoke(new Action(()=>Place(p.X,p.Y)));
        return IntPtr.Zero;
    }
    void Tick(object? sender,EventArgs args){
        double now=watch.Elapsed.TotalSeconds;
        if(now-lastMenuPoll>.35){
            lastMenuPoll=now;
            if(usage!=null)_=usage.Poll(installation,now);
            if(recall?.WaitOne(0)==true)Recall();
            if(dirty&&now>saveDue)Save();
        }
        b.Step(now,IsVisible&&!test);TickSpeech();TickCompass();TickTrade(now);TickCommunity(now);
        if(!IsVisible)return;
        if(!art.Moving && !pass && b.Expression==Face.Sleep && now-lastHover<.24)b.Act(Event.Wake);
        double x=0,y=0;
        if(p.FollowCursor&&b.Expression!=Face.Sleep&&!art.Moving){
            var pt=Forms.Cursor.Position;
            if(pt!=lastMouse){lastMouse=pt;lastGaze=now;}
            if(now-lastGaze<2.7 && b.Expression!=Face.Alarm){
                var pos=art.PointFromScreen(new System.Windows.Point(pt.X,pt.Y));
                x=Clamp((pos.X/Width-.5)*.77,-1,1);
                y=Clamp((pos.Y/Height-.5)*.7,-.8,.8);
            }
        }
        if(p.ShipMotion)MoveWithShip();else art.Bank=art.Heave=0;
        LookAround(ref x,ref y);
        if(b.Expression==Face.Peek){y=1.5;}
        if(b.Expression==Face.Wink){
            x=Clamp((b.Now-b.Since)/1.75-1,-1,1);y=-1;
        }
        art.LookX+=(x-art.LookX)*.21;art.LookY+=(y-art.LookY)*.21;
        art.InvalidateVisual();
        int delay=(b.Expression==Face.Sleep?90:b.Expression==Face.Calm?55:36);
        if(clock.Interval.TotalMilliseconds!=delay)clock.Interval=TimeSpan.FromMilliseconds(delay);
    }
    void SetPass(bool on){
        if(preferences!=null)preferences.Through.IsChecked=on;
        p.ClickThrough=pass=on;SetWindowLong(hwnd,-20,on?originalFlags|0x20:originalFlags);
        tray.Text=pass?"Click to unlock Pip":status;
    }
    void Recall(bool mainMonitor=false){
        SetPass(false);
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(!IsVisible)Show();
        Topmost=p.Top;
        b.Act(Event.Wake);
        if(mainMonitor){
            var area=(Forms.Screen.PrimaryScreen??Forms.Screen.FromHandle(hwnd)).WorkingArea;
            // A monitor change can resize the face on a desktop with mixed DPI.
            GetWindowRect(hwnd,out var before);
            PlaceOnMain(area,before);
            GetWindowRect(hwnd,out var after);
            if(after.R-after.L!=before.R-before.L||after.B-after.T!=before.B-before.T)
                PlaceOnMain(area,after);
            compassLayoutAt=0;
            TickCompass();
            RefreshHud(true);
            Save();
        }else{
            GetWindowRect(hwnd,out var r);Place(r.L,r.T);
        }
        SetWindowPos(hwnd,Topmost?(IntPtr)(-1):IntPtr.Zero,0,0,0,0,0x13);
    }
    void PlaceOnMain(Rectangle area,Edges face){
        int x=Max(area.Left,area.Right-(face.R-face.L)-40);
        int y=Max(area.Top,area.Bottom-(face.B-face.T)-40);
        Place(x,y);
    }
    void Resize(int size){
        GetWindowRect(hwnd,out var was);p.Size=Clamp(size,112,400);
        Width=p.Size;Height=p.Size*Portrait.CanvasHeight(p.Current.Worn)/256;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            GetWindowRect(hwnd,out var r);
            Place((was.L+was.R-r.R+r.L)/2,was.B-r.B+r.T);
        }));
        Schedule();
    }
    void Place(int x,int y){
        GetWindowRect(hwnd,out var r);int width=r.R-r.L,height=r.B-r.T;
        var screen=Forms.Screen.FromPoint(new DPoint(x+width/2,y+height/2)).WorkingArea;
        p.X=Clamp(x,screen.Left,Max(screen.Left,screen.Right-width));
        p.Y=Clamp(y,screen.Top,Max(screen.Top,screen.Bottom-height));
        SetWindowPos(hwnd,IntPtr.Zero,p.X,p.Y,0,0,0x15);Schedule();
    }
    void Corner(int i){
        var screen=Forms.Screen.FromHandle(hwnd).WorkingArea;
        GetWindowRect(hwnd,out var r);
        Place((i%2==0)?screen.Left+8:screen.Right-(r.R-r.L)-8,i<2?screen.Top+8:screen.Bottom-(r.B-r.T)-8);
    }
    void Schedule(){if(!dirty)saveDue=b.Now+1.3;dirty=true;}
    void Save(){
        dirty=false;
        if(!test&&!replacing&&!p.Save())tray.Text="Pip couldn’t save settings";
    }
    Forms.ToolStripMenuItem Item(string label,Action? action=null,bool check=false,Forms.ToolStripMenuItem? parent=null,bool heading=false){
        var m=new Forms.ToolStripMenuItem(label){Font=font,ForeColor=Color.WhiteSmoke,Checked=check,Enabled=!heading,Padding=new Forms.Padding(3,4,6,4)};
        if(action!=null)m.Click+=(_,_)=>{Dispatcher.BeginInvoke(new Action(()=>{action();Schedule();}));};
        if(parent==null)menu.Items.Add(m);
        else {parent.DropDown.Renderer=renderer;parent.DropDownItems.Add(m);}
        return m;
    }
    void Sub(Forms.ToolStripMenuItem parent,string[] labels,Action<int> action,int selected=-1){
        for(int j=0;j<labels.Length;j++){int i=j;Item(labels[j],()=>action(i),i==selected,parent);}
    }
    void Populate(){
        Dismiss();
        while(menu.Items.Count>0)menu.Items[0].Dispose();
        Item(status,heading:true);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("Feed Pip",()=>React(Event.Snack));
        Item("Trade desk…",ShowTrade);
        Item("Community…",ShowCommunity);
        Item("Settings…",ShowPreferences);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("Spoken voice",()=>{
            p.Spoken=!p.Spoken;
            if(!p.Spoken)talkback.Stop(true);
            if(preferences!=null)preferences.Spoken.IsChecked=p.Spoken;
            Save();
        },p.Spoken);
        ListeningMenu();
        Item("Click-through",()=>SetPass(!pass),pass);
        menu.Items.Add(new Forms.ToolStripSeparator());
        LinkMenu();
        Item("Bring to main monitor",()=>Recall(mainMonitor:true));
        var place=Item("Move to corner");
        Sub(place,new[]{"Upper left","Upper right","Lower left","Lower right"},Corner);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(IsVisible?"Hide Pip":"Show Pip",()=>{if(IsVisible){Dismiss();Hide();}else Recall();});
        Item("Quit Pip",Close);
    }
    void Instructions(){
        MessageBox.Show(preferences??(Window)this,"Click to pet Pip, drag to move or scroll to resize. Right-click the face or tray icon to feed Pip or open Settings. Open Trade desk to compare buyers. With the microphone enabled try “Pip, where’s the closest place to sell RMC?” Follow up for 35 seconds without the wake word. Click the tray icon to unlock mouse clicks.\n\nChoose Verbose for casual chatter or Non-verbose for short callouts. Alerts only keeps warnings and the final countdown. Face only hides text. Chirps are separate.\n\nOpen Star Citizen from the right-click menu to pair locally. Only Game Telemetry is needed. No game actions are sent.\n\nPip follows your tracked contract automatically. See Flight HUD for options or Memory for what he’s learned. Memory → Reset Pip erases memories, preferences and pairing.","Pip "+Updates.Current,MessageBoxButton.OK,MessageBoxImage.Information);
    }
    partial void LinkMenu();
    partial void StartLink();
    partial void StopLink();
#if TESTING
    public void CheckWindow(string path){
        int phase=0;
        var clockTest=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(230)};
        clockTest.Tick+=(_,_)=>{
            try{
                switch(++phase){
                    case 1:Populate();SetPass(true);ShowLink();break;
                    case 2:
                        if((GetWindowLong(hwnd,-20)&0x20)==0)throw new InvalidOperationException("Click-through failed");
                        if(entry==null||settings==null||!entry.IsEnabled||pairButton?.Content?.ToString()!="Save & connect"||remember?.IsChecked!=true)throw new InvalidOperationException("Connection panel failed");
                        settings.UpdateLayout();
                        var view=(System.Windows.FrameworkElement)settings.Content;
                        var preview=new System.Windows.Media.Imaging.RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                        preview.Render(view);var dump=new System.Windows.Media.Imaging.PngBitmapEncoder();
                        dump.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(preview));
                        using(var snap=System.IO.File.Create("pair-test.png"))dump.Save(snap);
                        remember.IsChecked=false;
                        if(pairButton.Content.ToString()!="Connect once")throw new Exception("One-time button");
                        saved=true;SetState(Stage.Offline,"Auto-connect paused");
                        if(entry.IsEnabled||forgetButton?.Visibility!=Visibility.Visible||pairButton.Content.ToString()!="Resume auto-connect")throw new Exception("Paused UI");
                        Forget();if(saved||!entry.IsEnabled)throw new Exception("Forget UI");
                        settings.Close();Populate();SetPass(false);Resize(152);break;
                    case 3: Corner(0);b.Act(Event.Pat);break;
                    case 4: if((GetWindowLong(hwnd,-20)&0x20)!=0||b.Expression!=Face.Shy||Width!=152)throw new InvalidOperationException("Unlock or pat failed");p.Style=1;break;
                    case 5: p.Style=2;b.Act(Event.Shields);StartMonitorCheck();break;
                    case 6: FinishMonitorCheck();Corner(3);Dismiss(true);React(Event.Bump);break;
                    case 7:
                        GetWindowRect(hwnd,out var rect);
                        var area=Forms.Screen.FromHandle(hwnd).WorkingArea;
                        if(!IsVisible||rect.R>area.Right||rect.B>area.Bottom||rect.L<area.Left||rect.T<area.Top||!Topmost)throw new InvalidOperationException("Corner or restore failed");
                        if(bubble==null||!bubble.IsVisible||bubble.Content is not Balloon balloon||balloon.Below)throw new InvalidOperationException("Lower speech placement");
                        if((GetWindowLong(new WindowInteropHelper(bubble).Handle,-20)&0x08000020)!=0x08000020)throw new InvalidOperationException("Bubble click through");
                        Corner(0);React(Event.Missile);break;
                    case 8:
                        if(bubble?.Content is not Balloon upper||!upper.Below)throw new InvalidOperationException("Upper speech placement");
                        Dismiss(true);
                        if(bubble.IsVisible)throw new InvalidOperationException("Speech still visible");
                        p.Style=0;Corner(3);CheckPreferences();
                        break;
                    case 9:
                        var demoNav=new Route("ArcCorp",HudText.Range(55e6)+" left","ETA","00:09",95,true);
                        ApplyTelemetry(new LinkUpdate(Stage.Online,"Connected",Event.Final,true,demoNav));
                        TickSpeech();
                        if(shownRoute!=demoNav||message==null)throw new Exception("Live route priority");
                        ApplyTelemetry(new LinkUpdate(Stage.Online,"Connected",Event.Missile,true,demoNav,"DECOYS   2"));
                        TickSpeech();
                        if(detail!="DECOYS   2"||speaking!=Event.Missile||shownRoute==null)throw new Exception("Emergency while flying");
                        ApplyTelemetry(new LinkUpdate(Stage.Retry,"Waiting"));
                        TickSpeech();
                        if(bubble?.IsVisible==true||ShowTimer)throw new Exception("Stale on disconnect");
                        b.M.Speech=Talk.Off;
                        ApplyTelemetry(new LinkUpdate(Stage.Online,"Connected",Event.Final,true,demoNav));
                        TickSpeech();
                        if(bubble?.IsVisible==true)throw new Exception("Muted route");
                        b.M.Speech=Talk.Verbose;lastRoute=b.Now-6;TickSpeech();
                        if(route!=null||ShowTimer)throw new Exception("Stale frames");
                        Dismiss(true);
                        var job=new MissionView(new Contract("ABC",2,4,0,"Hauling","Deliver 2/8 boxes"),true,null,null);
                        ApplyTelemetry(new(Stage.Online,"Connected",Event.Tracking,true,Mission:job));TickSpeech();
                        if(!ShowMission||shownMission!=job||bubble?.IsVisible!=true)throw new Exception("Mission HUD");
                        missionUntil=-1;TickSpeech();if(ShowMission)throw new Exception("auto timeout");
                        b.M.Missions=MissionDisplay.Pinned;TickSpeech();if(!ShowMission)throw new Exception("pinned");
                        ApplyTelemetry(new(Stage.Online,"Connected",Event.Missile,true,Mission:job));TickSpeech();
                        if(ShowMission||speaking!=Event.Missile)throw new Exception("mission priority");
                        var advanced=job with{Job=job.Job with{Done=3}};
                        ApplyTelemetry(new(Stage.Online,"Connected",null,true,Mission:advanced));TickSpeech();
                        if(b.M.Steps!=1||speaking!=Event.Missile)throw new Exception("silent mission progress");
                        ApplyTelemetry(new(Stage.Retry,"Disconnected"));TickSpeech();
                        if(shownMission.HasValue||bubble?.IsVisible==true||b.Memory.Count!=0)throw new Exception("Mission stale");
                        CheckUpdateWindow();
                        System.IO.File.WriteAllText(path,"Updates and icon, mission HUD, quantum HUD, stale frames, mute, settings, interrupt, layered window, connection panel, tray menu, care options, speech in both corners, bubble click-through, styles, placement, reaction, resize, hide/recall and click-through passed. Star Citizen listener check = "+GameListener.Ready());clockTest.Stop();Close();break;
                }
            }catch(Exception e){System.IO.File.WriteAllText(path,e.ToString());clockTest.Stop();Close();}
        };
        clockTest.Start();
    }
#endif
}
