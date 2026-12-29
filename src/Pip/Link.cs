using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Pocket;

sealed partial class Pet {
    CancellationTokenSource? session;
    Window? settings;
    string state="Offline";
    TextBlock? stateLine,description,entryTitle;
    Button? pairButton,forgetButton;
    CheckBox? remember;
    PasswordBox? entry;
    Stage phase=Stage.Offline;
    bool saved;
    bool LinkLocked=>session!=null&&phase is Stage.Connecting or Stage.Online;
    Pairing Vault=>Pairing.For(p.Current);
    partial void LinkMenu(){
        var link=Item("Star Citizen");
        string caption=phase switch{
            Stage.Denied=>"Update telemetry passphrase…",
            Stage.Online=>"Connection settings…",
            _=>saved||session!=null?"Pairing settings…":"Connect to Star Citizen…"
        };
        Item(caption,ShowLink,parent:link);
        if(session!=null)Item(saved?"Pause auto-connect":"Disconnect",Disconnect,parent:link);
        else if(saved)Item("Resume auto-connect",StartSession,parent:link);
        Item("Compass",()=>SetCompass(!compassEnabled),compassEnabled,link);
    }
    partial void StartLink(){
        saved=!test&&Vault.Exists;
        if(saved&&p.Current.AutoConnect)Begin(null);
        else SetState(Stage.Offline,saved?"Auto-connect paused":"Ready to pair");
    }
    partial void StopLink(){StopRun();settings?.Close();}
    void SetState(Stage next,string text){
        phase=next;state=text;
        status="Pip    "+(phase switch{
            Stage.Online=>text,Stage.Waiting=>"Waiting for Star Citizen",Stage.Retry=>"Reconnecting",
            Stage.Connecting=>"Connecting…",Stage.Denied=>"Update passphrase",
            _=>saved?"Auto-connect paused":"Local"
        });
        if(!pass)tray.Text=status;
        if(stateLine!=null){
            stateLine.Text=text;
            stateLine.Foreground=ColorOf(next is Stage.Denied or Stage.Incompatible or Stage.Unreadable or Stage.Ended?"FFBC95":"88F5BA");
        }
        RefreshLinkControls();
    }
    void RefreshLinkControls(){
        if(entry==null||remember==null||pairButton==null||forgetButton==null||entryTitle==null||description==null)return;
        bool editing=session==null&&!saved;
        entry.IsEnabled=editing;
        entry.Visibility=remember.Visibility=entryTitle.Visibility=editing?Visibility.Visible:Visibility.Collapsed;
        forgetButton.Visibility=saved?Visibility.Visible:Visibility.Collapsed;
        description.Text=saved?"A Windows-protected passphrase is saved on this PC. Forget it to pair again.":
            session!=null?"This is a one-time connection. Disconnect to set up automatic pairing.":
            "Use the in-game telemetry phrase only. Keep your account password private.";
        pairButton.Content=session!=null?(saved?"Pause auto-connect":"Disconnect"):
            saved?"Resume auto-connect":remember.IsChecked==true?"Save & connect":"Connect once";
    }
    void StopRun(){
        var old=session;session=null;old?.Cancel();
        b.InFlight=false;b.ClearSequence();ClearTelemetry();
    }
    void Disconnect(){
        StopRun();p.Current.AutoConnect=false;
        if(!test&&!p.Save()){SetState(Stage.Ended,"Paused for now. Could not save your preference.");return;}
        SetState(Stage.Offline,saved?"Auto-connect paused":"Offline");
    }
    void Forget(){
        StopRun();p.Current.AutoConnect=false;
        saved=!test&&!Vault.Forget();
        if(!test)Save();
        entry?.Clear();
        SetState(saved?Stage.Ended:Stage.Offline,saved?"Could not remove the saved phrase. Try again.":"Passphrase forgotten. Ready to pair.");
        if(!saved)entry?.Focus();
    }
    void StartSession(){
        if(session!=null){Disconnect();return;}
        if(saved){
            p.Current.AutoConnect=true;Save();Begin(null);return;
        }
        string value=entry?.Password.Trim()??"";
        if(!Pairing.Valid(value)){
            SetState(Stage.Ended,"Enter the Game Telemetry Passphrase");entry?.Focus();return;
        }
        if(remember?.IsChecked==true){
            if(test||!Vault.Save(value)){
                SetState(Stage.Ended,"Windows could not save the phrase. Try Connect once.");return;
            }
            p.Current.AutoConnect=true;saved=true;
            if(!p.Save()){
                p.Current.AutoConnect=false;
                saved=!Vault.Forget();
                SetState(Stage.Ended,"Could not save pairing settings.");return;
            }
        }
        entry?.Clear();
        Begin(saved?null:value);
    }
    void Begin(string? once){
        if(session!=null||test)return;
        var vault=Vault;
        var alerts=p.Current.Alerts;
        var source=session=new CancellationTokenSource();
        b.ClearSequence();Dismiss(true);SetState(Stage.Connecting,"Looking for Star Citizen…");
        void Post(LinkUpdate update){
            if(Dispatcher.HasShutdownStarted||source.IsCancellationRequested)return;
            _=Dispatcher.BeginInvoke(new Action(()=>{
                if(session!=source)return;
                bool terminal=update.Stage is Stage.Denied or Stage.Incompatible or Stage.Ended or Stage.Unreadable;
                string msg=update.Text;
                if(terminal){
                    session=null;
                    if(saved){
                        p.Current.AutoConnect=false;
                        if(update.Stage==Stage.Denied){
                            saved=!vault.Forget();
                            if(saved)msg="Phrase rejected. Forget the saved phrase to pair again.";
                        }
                        Save();
                    }
                    if(settings==null)tray.ShowBalloonTip(4500,"Pip needs your attention",msg,System.Windows.Forms.ToolTipIcon.Info);
                }
                if(update.Stage!=Stage.Online)b.ClearSequence();
                b.InFlight=update.Playing;
                if(phase!=update.Stage||state!=msg)SetState(update.Stage,msg);
                ApplyTelemetry(update);
            }));
        }
        _=Task.Run(async ()=>{
            try{await LinkPump.Run(vault,once,Post,source.Token,alerts:alerts);}
            catch(OperationCanceledException)when(source.IsCancellationRequested){}
            catch{Post(new(Stage.Ended,"Connection paused. Check game settings."));}
            finally{
                once=null;
                if(!Dispatcher.HasShutdownStarted)_=Dispatcher.BeginInvoke(new Action(source.Dispose));
            }
        });
    }
    static SolidColorBrush ColorOf(string hex)=>new((Color)ColorConverter.ConvertFromString("#"+hex));
    static TextBlock Label(string text,int size,string color,bool bold=false)=>new(){
        Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=ColorOf(color),
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,LineHeight=size*1.42};
    internal void ShowLink(){
        if(settings!=null){settings.Activate();return;}
        var dialog=settings=new Window{
            Icon=Brand.Face,Title="Star Citizen connection",Width=470,SizeToContent=SizeToContent.Height,MaxHeight=Math.Max(340,SystemParameters.WorkArea.Height-36),
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,
            Background=ColorOf("0B121A"),ShowInTaskbar=true,Topmost=true,FontFamily=new FontFamily("Segoe UI")
        };
        var stack=new StackPanel{Margin=new Thickness(26,22,26,22)};
        dialog.Content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        StackPanel heading=new(){Orientation=Orientation.Horizontal};
        var glyph=new Portrait(new Brain(new Profile{Theme=0})){Width=65,Height=45,Margin=new Thickness(0,0,12,0)};
        heading.Children.Add(glyph);
        heading.Children.Add(new TextBlock{Text="Cockpit connection",FontSize=22,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White});
        stack.Children.Add(heading);
        var pilot=Label("Read-only telemetry",13,"87D8FF",true);
        pilot.Margin=new Thickness(0,8,0,0);stack.Children.Add(pilot);
        var help=Label("In Star Citizen, go to Options → Comms, FOIP, VR & Head Tracking. Enable Game Telemetry and copy the passphrase. Keep Local Services Access on Local Only. Game Telemetry Actions can stay off.",14,"C6D1DF");
        help.Margin=new Thickness(0,12,0,17);stack.Children.Add(help);
        entryTitle=Label("Game Telemetry Passphrase",14,"FFFFFF",true);stack.Children.Add(entryTitle);
        entry=new PasswordBox{Background=ColorOf("152435"),Foreground=Brushes.White,CaretBrush=Brushes.White,
            MaxLength=128,FontSize=17,Padding=new Thickness(10,8,10,8),Margin=new Thickness(0,7,0,10),
            BorderBrush=ColorOf("536983"),PasswordChar='●'};
        entry.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&session==null&&!saved){StartSession();e.Handled=true;}};
        stack.Children.Add(entry);
        remember=new CheckBox{IsChecked=true,Foreground=Brushes.White,VerticalContentAlignment=VerticalAlignment.Center,
            FontSize=14,Content="Remember on this PC and connect automatically",Margin=new Thickness(0,1,0,8)};
        remember.Checked+=(_,_)=>RefreshLinkControls();remember.Unchecked+=(_,_)=>RefreshLinkControls();
        stack.Children.Add(remember);
        description=Label("",12,"A8BDCE");stack.Children.Add(description);
        stateLine=Label(state,14,"74FBA7",true);
        stateLine.Margin=new Thickness(0,18,0,11);stack.Children.Add(stateLine);
        var buttons=new Grid();
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        pairButton=new Button{Content=session==null?"Connect":"Disconnect",Background=ColorOf("7EDAFF"),Foreground=ColorOf("092014"),
            BorderThickness=new Thickness(0),FontWeight=FontWeights.SemiBold,FontSize=15,Padding=new Thickness(12,10,12,10),Cursor=Cursors.Hand};
        pairButton.Click+=(_,_)=>StartSession();buttons.Children.Add(pairButton);
        var close=new Button{Content="Close",Margin=new Thickness(10,0,0,0),Padding=new Thickness(18,9,18,9),FontSize=14,
            Background=ColorOf("26394A"),BorderBrush=ColorOf("536983"),Foreground=Brushes.White,Cursor=Cursors.Hand};
        close.Click+=(_,_)=>dialog.Close();Grid.SetColumn(close,1);buttons.Children.Add(close);stack.Children.Add(buttons);
        forgetButton=new Button{Content="Forget passphrase",HorizontalAlignment=HorizontalAlignment.Left,FontSize=13,
            Margin=new Thickness(0,11,0,0),BorderThickness=new Thickness(0),Padding=new Thickness(0),Background=Brushes.Transparent,Foreground=ColorOf("FFBE9C"),Cursor=Cursors.Hand};
        forgetButton.Click+=(_,_)=>Forget();stack.Children.Add(forgetButton);
        var notice=Label("Read-only on this PC. Windows protects saved phrases under your user account. While Pip is open, auto-connect waits for Star Citizen, connects and retries after interruptions. Closing this panel keeps Pip running.",12,"A8BACA");
        notice.Margin=new Thickness(0,18,0,8);stack.Children.Add(notice);
        stack.Children.Add(Label("Unofficial. Independent of RSI and Cloud Imperium Games.",12,"A8BACA"));
        var terms=new Button{Content="Privacy and SDK notices",Foreground=ColorOf("88D9FF"),HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),FontSize=12,Margin=new Thickness(0,9,0,0),Padding=new Thickness(0),Cursor=Cursors.Hand};
        terms.Click+=(_,_)=>Notices(dialog);stack.Children.Add(terms);
        dialog.KeyDown+=(_,e)=>{if(e.Key==Key.Escape)dialog.Close();};
        dialog.Closed+=(_,_)=>{entry?.Clear();entry=null;settings=null;stateLine=null;pairButton=null;
            remember=null;description=null;entryTitle=null;forgetButton=null;};
        SetState(phase,state);
        if(test){dialog.Opacity=0;dialog.ShowInTaskbar=false;dialog.ShowActivated=false;}
        dialog.Show();if(!test&&entry?.IsEnabled==true)entry.Focus();
    }
    internal static void Notices(Window dialog){
        var w=new Window{Icon=Brand.Face,Title="Privacy and SDK notices",Owner=dialog,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=610,Height=560,
            MaxHeight=SystemParameters.WorkArea.Height,MaxWidth=SystemParameters.WorkArea.Width};
        w.Content=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(20),FontSize=14,
            Text=PrivacyText()};
        w.ShowDialog();
    }
    internal static string PrivacyText(){
        string Read(string name){
            using var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("RSI."+name)!;
            using var reader=new StreamReader(file);return reader.ReadToEnd();
        }
        return """
            Pip privacy policy

            Usage counts
            Sharing starts off. Choose Share counts at first launch or enable Share usage counts in Settings → Memory. No thanks, Escape or closing the prompt leaves sharing off. Pip asks again if an older build enabled sharing without a recorded opt-in or if the destination changes.

            Pip creates a random ID for this Windows account on this PC. If you opt in, Pip sends just that ID and app version over HTTPS to https://15bfqxei6q.apps.bot-hosting.cloud/v1/activations to count installations and active days. Pip waits at least 30 seconds after launch and reports once per active UTC day, retrying failures. Bot-Hosting sees your IP address. The counter keeps the ID, first version, first registration date and latest active date until removed. It receives no game data, name, audio or check-ins.

            Switch sharing off in Memory to stop future reports. The change takes effect immediately, even if you cancel Settings. Updates and Reset Pip keep your ID and choice. Turning sharing off or uninstalling won't remove past reports. For removal, ask @KuroBlossom for a private contact channel and send the ID there. Copy for support copies your ID and version. Never post your ID publicly.

            Updates
            Check GitHub when Pip opens is a separate choice during setup and in Settings → Check for updates. GitHub sees your IP address and Pip version. No game data or Pip ID is included. Local builds skip startup checks. Pip verifies updates and installs them only when you choose Install. GitHub's privacy statement is at https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement.

            On this PC
            Pip reads local Star Citizen telemetry for reactions, including ship status, vitals, location and mission progress. Pip never uploads telemetry or sends game actions. Mission text and recent events stay in memory during the connection. Optional glances use your mouse position. Your pilot name, settings, sayings, bond, care and visit times and learned habits stay under %LOCALAPPDATA%\PipFace. Your name can appear in speech bubbles. Speech runs on this PC. Voice commands start off. When enabled, Windows speech recognition uses your default microphone. Pip saves custom phrases but no audio or transcripts.

            Windows protects a saved telemetry passphrase for your account. Use Forget passphrase to remove it or Pause auto-connect to stop automatic connections. A one-time connection does not store the phrase. Quit to end the connection. Settings → Memory → Reset Pip clears local memories, preferences, pairing and previous Pip saves.

            Trading
            Requests for public UEX tables use HTTPS. UEX receives your IP address and Pip version. Your origin, cargo, questions and price watch stay in memory here. Clear them with New trip or quit Pip. A watch requests public data every 30 minutes while Pip runs.

            Community
            Community starts off. When enabled it regularly requests all visit counts. Confirming a visit sends a catalog ID and random retry code. A private server also gets a shared access code and sees the connection IP. No location reading or Pip ID is sent. Recent visits expire after 30 minutes. Hourly counts persist. Turn it off from Community. Reset does not erase server totals or CommunityServer.txt.

            Contact
            Ask @KuroBlossom for help at https://github.com/KuroBlossom/Pip/issues. Issues and optional survey submissions are public. Leave out personal details, telemetry, IDs, settings and passphrases.

            SDK notices
            Pip is a free, independent companion. It is neither endorsed nor supported by RSI or Cloud Imperium Games. Pip uses the published v1 telemetry field numbers with its own reader. It includes no game artwork or viewer code. The upstream terms and notice follow unmodified.
            """+"\n\n"+Read("NOTICE")+"\n\n"+Read("LICENSE");
    }
}
