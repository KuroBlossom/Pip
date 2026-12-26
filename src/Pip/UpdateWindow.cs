using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Pocket;
static class Brand {
    static Stream Logo()=>typeof(Brand).Assembly.GetManifestResourceStream("Pip.Face")??throw new InvalidDataException();
    public static readonly ImageSource Face=ReadFace();
    static ImageSource ReadFace(){
        using var source=Logo();
        var frames=new IconBitmapDecoder(source,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
        var result=frames[^1];result.Freeze();return result;
    }
    public static System.Drawing.Icon Tray(){
        using var source=Logo();using var ico=new System.Drawing.Icon(source,System.Windows.Forms.SystemInformation.SmallIconSize);
        return (System.Drawing.Icon)ico.Clone();
    }
}
sealed partial class Pet {
    Release? offered;
    Window? updateWindow;
    CancellationTokenSource? updateRequest;
    bool installed,showResult;
    static bool OfferToPilot(Release? next,Profile profile,bool manual)=>
        next!=null&&(manual||next.Version.ToString()!=profile.SkippedUpdate);
    string UpdateLabel=>installed?"Update ready • Restart Pip":updateRequest!=null?"Checking for updates…":
        offered!=null?"Update to "+offered.Version+"…":"Check for updates…";
    void StopUpdates(){
        updateRequest?.Cancel();updateWindow?.Close();updateWindow=null;
    }
    async void CheckRelease(bool manual){
        if(Updates.LocalBuild)return;
        if(updateWindow!=null){updateWindow.Activate();return;}
        if(updateRequest!=null){showResult|=manual;return;}
        if(installed||offered!=null){PresentUpdate(false,true);return;}
        showResult=manual;
        using var request=updateRequest=new CancellationTokenSource();
        bool error=false;
        try{
            var next=await Updates.Check(request.Token);
            if(!request.IsCancellationRequested&&OfferToPilot(next,p,showResult))offered=next;
        }catch(Exception){error=true;}
        finally{updateRequest=null;}
        if(!request.IsCancellationRequested&&(showResult||offered!=null))PresentUpdate(error,showResult);
    }
    void PresentUpdate(bool error,bool manual){
        var release=offered;
        var win=updateWindow=new Window{
            Title="Pip updates",Icon=Brand.Face,Width=462,SizeToContent=SizeToContent.Height,
            ShowActivated=manual,Topmost=manual,WindowStartupLocation=WindowStartupLocation.CenterScreen,
            ResizeMode=ResizeMode.NoResize,Background=ColorOf("0A1623"),FontFamily=new FontFamily("Segoe UI")
        };
        var layout=new StackPanel{Margin=new Thickness(24,18,24,22)};
        win.Content=layout;
        var header=new StackPanel{Orientation=Orientation.Horizontal};
        header.Children.Add(new Image{Source=Brand.Face,Width=68,Height=68,Margin=new Thickness(0,0,14,0)});
        var titles=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        titles.Children.Add(Label("PIP   /   WINDOWS    "+Updates.Current,12,"7FCBF2",true));
        var heading=Label(installed?"Update installed":error?"Can’t check for updates":release==null?"You’re up to date":"Pip "+release.Version+" is ready",21,"F3FAFF",true);
        titles.Children.Add(heading);header.Children.Add(titles);layout.Children.Add(header);
        var body=Label(installed?"Quit Pip and reopen it when you’re ready.":error?
            "GitHub may be offline or the release could not be verified. Nothing changed. Try again later.":
            release==null?"You have the latest stable version.":$"Download {release.Size/1048576d:0.#} MB from GitHub? I’ll verify the signature and update Pip.exe. The new version starts the next time you open Pip.",15,"D4ECFF",false);
        body.Margin=new Thickness(0,12,0,8);layout.Children.Add(body);
        var bar=new ProgressBar{Height=5,Minimum=0,Maximum=100,Visibility=Visibility.Collapsed,Foreground=ColorOf("8BD9FF"),Background=ColorOf("25405A"),BorderThickness=new Thickness(0)};
        layout.Children.Add(bar);
        layout.Children.Add(Label("Your memories, settings and game pairing stay on this PC. Update checks send no flight data.",13,"9BB9D2",false));
        var auto=new CheckBox{Content="Check GitHub when Pip opens",IsChecked=p.CheckUpdates,Foreground=Brushes.White,
            Margin=new Thickness(0,17,0,16),FontSize=14};
        auto.Click+=(_,_)=>{p.CheckUpdates=auto.IsChecked==true;Save();};
        layout.Children.Add(auto);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};layout.Children.Add(actions);
        Button ActionButton(string text,bool primary=false){
            var button=new Button{Content=text,Background=ColorOf(primary?"8BD9FF":"183249"),Foreground=ColorOf(primary?"071B2D":"D4ECFF"),
                FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(12,9,12,9),Margin=new Thickness(6,4,0,0),BorderThickness=new Thickness(0)};
            actions.Children.Add(button);return button;
        }
        bool busy=false;
        win.Closing+=(_,args)=>{if(busy){args.Cancel=!replacing;updateRequest?.Cancel();}};
        win.Closed+=(_,_)=>updateWindow=null;
        if(release==null||installed)ActionButton("Close",true).Click+=(_,_)=>win.Close();
        else{
            var skip=ActionButton("Skip this version");
            skip.Click+=(_,_)=>{
                p.SkippedUpdate=release.Version.ToString();
                if(!p.Save()){body.Text="Can’t save this choice. Check your profile folder.";return;}
                offered=null;win.Close();
            };
            var later=ActionButton("Remind me later");
            later.Click+=(_,_)=>{if(!busy)win.Close();else updateRequest?.Cancel();};
            var go=ActionButton("Install",true);
            go.Click+=async(_,_)=>{
                if(busy||updateRequest!=null)return;
                busy=true;auto.IsEnabled=false;skip.Visibility=go.Visibility=Visibility.Collapsed;
                later.Content="Cancel";bar.Visibility=Visibility.Visible;
                heading.Text="Downloading Pip "+release.Version;
                body.Text="You can keep flying. I’ll check the download before installing.";
                var progress=new Progress<int>(n=>{if(busy){bar.Value=n;if(n==100)heading.Text="Verifying update";}});
                using var request=updateRequest=new CancellationTokenSource();
                try{
                    await Task.Run(()=>Updates.Download(release,progress,request.Token));
                    installed=true;offered=null;
                    heading.Text="Update installed";
                    body.Text="Quit Pip and reopen it when you’re ready. Your current flight won’t be interrupted.";
                }catch(OperationCanceledException){
                    heading.Text=request.IsCancellationRequested?"Download canceled":"Download timed out";
                    body.Text="Open Settings → Check for updates to try again.";
                }catch(Exception err){
                    heading.Text="Update stopped";
                    body.Text=err is UnauthorizedAccessException or IOException?
                        "Use a writable folder and check your free space. You can also get the portable ZIP from github.com/KuroBlossom/Pip.":
                        "I couldn’t download or verify this release. Try again later.";
                }finally{
                    busy=false;updateRequest=null;bar.Visibility=Visibility.Collapsed;auto.IsEnabled=true;
                    later.Content="Close";
                }
            };
        }
        win.Show();
    }
}
