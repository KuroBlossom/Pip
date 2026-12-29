using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pocket;

static class UsageChecks {
    static void Require(bool ok,string name){
        if(!ok)throw new Exception("Privacy setup: "+name);
    }

    internal static void BeforeRun(string dir){
        // Exercise startup before Application.Run. Never poll the public endpoint.
        string profile=Path.Combine(dir,Guid.NewGuid().ToString("N"),"profile.json");
        using var startup=Usage.Open(profile);
        var policy=Pet.PrivacyText();
        Require(policy.Contains(startup.Host)&&policy.Contains("Sharing starts off")&&policy.Contains("Settings → Memory")&&
            policy.Contains("GitHub")&&policy.Contains("For removal"),"offline privacy policy");
        Answer(startup,null,Path.Combine(dir,"privacy.png"));
        Require(!startup.Enabled,"no report at startup");
    }

    internal static void Answer(Usage usage,bool? answer,string? preview=null){
        var profile=new Profile{CheckUpdates=answer!=true};
        bool saved=false;
        var window=new PrivacySetup(usage,true,profile.CheckUpdates){Opacity=0,ShowInTaskbar=false,ShowActivated=false};
        window.ContentRendered+=(_,_)=>{
            Require(!usage.Enabled&&window.Decline.IsDefault&&window.Decline.IsCancel&&!window.Share.IsDefault,"safe defaults");
            Require(window.AutoUpdate.IsChecked==profile.CheckUpdates,"respect update choice");
            if(preview!=null){
                var content=(FrameworkElement)window.Content;
                var bmp=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);
                bmp.Render(content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using var file=File.Create(preview);png.Save(file);
            }
            window.AutoUpdate.IsChecked=false;
            if(answer==null)window.Close();
            else (answer.Value?window.Share:window.Decline).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Require(window.Ask(profile,()=>saved=true),"save choice");
        Require(!profile.CheckUpdates&&saved==(answer!=true),"independent update choice");
        Require(usage.Enabled==(answer==true)&&!usage.NeedsChoice,"dialog choice");
    }

    // The loopback server counts every request, including failed ones. None of these cases may send.
    internal static async Task BeforeOptIn(string dir,Installation id,Uri server,DateTime today){
        var folder=Directory.CreateDirectory(Path.Combine(dir,Guid.NewGuid().ToString("N"))).FullName;
        string profile=Path.Combine(folder,"profile.json"),settings=Path.Combine(folder,"usage.json");
        string endpoint=new Uri(server,"/v1/activations").AbsoluteUri;
        using(var fresh=new Usage(profile,server)){
            await fresh.Poll(id,3600,today);
            Require(fresh.NeedsChoice&&!fresh.Enabled&&!File.Exists(settings),"no decision after waiting");
            Answer(fresh,null);
        }
        using(var restart=new Usage(profile,server)){
            Require(!restart.Enabled&&!restart.NeedsChoice,"closing keeps counts off");
            await restart.Poll(id,55,today);
        }
        File.WriteAllText(settings,"{\"Enabled\":false}");
        using(var oldOff=new Usage(profile,server)){
            Require(!oldOff.NeedsChoice&&!oldOff.Enabled,"preserve legacy opt out");
            await oldOff.Poll(id,3600,today);
        }
        foreach(string data in new[]{"{","null","{}",JsonSerializer.Serialize(new {Enabled=true,Server=endpoint,Day="2026-12-27",Stamp="prior"})}){
            File.WriteAllText(settings,data);
            using var previous=new Usage(profile,server);
            Require(previous.NeedsChoice&&!previous.Enabled,"no implicit consent");
            await previous.Poll(id,35,today);
        }
        using(var oldOn=new Usage(profile,server)){
            Answer(oldOn,false);
            await oldOn.Poll(id,60,today);
        }
        using(var declined=new Usage(profile,server)){
            Require(!declined.Enabled&&!declined.NeedsChoice,"remember decline");
            var preferences=new Preferences(new Profile()){Opacity=0,ShowActivated=false,ShowInTaskbar=false};
            preferences.SetUpIdentity(id,declined,()=>id);
            Require(preferences.CountUsage.IsChecked==false,"Settings reflects decline");
            preferences.CountUsage.IsChecked=true;
            preferences.CountUsage.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Require(declined.Enabled,"opt in later from Settings");
            preferences.Close();
        }
        using(var changed=new Usage(profile,new Uri("https://example.invalid/")))
            Require(!changed.Enabled&&changed.NeedsChoice,"no transfer to a different service");
        using(var accepted=new Usage(profile,server)){
            Require(accepted.Enabled&&!accepted.NeedsChoice,"remember explicit Settings grant");
            using var locked=File.Open(settings,FileMode.Open,FileAccess.Read,FileShare.None);
            Require(!accepted.SetEnabled(false)&&!accepted.Enabled,"failed opt out still stops session");
            Require(!accepted.SetEnabled(true)&&!accepted.Enabled,"failed opt in stays off");
            await accepted.Poll(id,90,today);
        }
    }
}
