#if TESTING
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Pocket;

sealed partial class Pet {
    void CheckUpdateWindow(){
        if(Icon==null||tray.Icon==null||Brand.Face.Width<=0)throw new Exception("App icons");
        var rel=new Release(new Version(0,5,2),75000000,"","");
        var model=new Profile{SkippedUpdate="0.5.2"};
        if(OfferToPilot(rel,model,false)||!OfferToPilot(rel,model,true)||!OfferToPilot(rel with{Version=new Version(0,5,3)},model,false))throw new Exception("Skip semantics");
        offered=rel;PresentUpdate(false,false);
        var w=updateWindow!;w.UpdateLayout();
        var view=(FrameworkElement)w.Content;
        var screen=new RenderTargetBitmap((int)w.Width,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
        screen.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(screen));
        using var file=File.Create("../hud-review/updater.png");png.Save(file);
        w.Close();offered=null;
        if(updateWindow!=null||installed)throw new Exception("Cancel behavior");
    }
}
static class UpdateChecks {
    static void Guard(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Reject(Action action){
        try{action();}catch(Exception ex)when(ex is InvalidDataException or CryptographicException or JsonException or OperationCanceledException or IOException or FormatException){return;}
        throw new Exception("Expected rejection");
    }
    static byte[] Feed(Release r,bool pre=false,bool draft=false,string asset=Updates.Asset)=>JsonSerializer.SerializeToUtf8Bytes(new{
        draft,prerelease=pre,tag_name="v"+r.Version,body=$"<!-- pip-update-v1 {r.Hash} {r.Signature} -->",assets=new[]{new{name=asset,size=r.Size,state="uploaded"}}});
    static string Hash(string f){using var stream=File.OpenRead(f);return Convert.ToHexStringLower(SHA256.HashData(stream));}
    public static void Run(string file,string metadata){
        string exe=Environment.ProcessPath!;
        if(Path.GetFileName(Path.GetDirectoryName(exe))!.StartsWith("upgrade-qa-")==false)throw new Exception("Use a disposable test folder.");
        var release=Updates.Parse(File.ReadAllBytes(metadata),new Version(0,5,0),Updates.Key)!;
        Guard(release!=null&&release.Hash==Hash(file),"Signed archive");
        Guard(Updates.Parse(Feed(release!),release!.Version,Updates.Key)==null,"No repeat");
        Guard(Updates.Parse(Feed(release),new Version(9,9,9),Updates.Key)==null,"Older release");
        var old=new Version(0,5,0);
        Guard(Updates.Parse(Feed(release,true),old,Updates.Key)==null&&Updates.Parse(Feed(release,false,true),old,Updates.Key)==null,"Preview or draft");
        Reject(()=>Updates.Parse(Feed(release with{Version=new Version(9,9,9)}),old,Updates.Key));
        Reject(()=>Updates.Parse(Feed(release with{Size=release.Size+1}),old,Updates.Key));
        Reject(()=>Updates.Parse(Feed(release with{Hash=new string('0',64)}),old,Updates.Key));
        Reject(()=>Updates.Parse(Feed(release,asset:"other.zip"),old,Updates.Key));
        Reject(()=>Updates.Parse(Feed(release with{Signature=""}),old,Updates.Key));
        Guard(!Updates.Allowed(new Uri("https://example.org/"))&&!Updates.Allowed(new Uri("http://github.com/"))&&!Updates.Allowed(new Uri("https://github.com:88/"))&&Updates.Allowed(new Uri("https://release-assets.githubusercontent.com/")),"Download rules");
        var sample=new Profile{Theme=4,SkippedUpdate="0.4.9",CheckUpdates=false,Current=new Mind{Trust=.678,AutoConnect=true,Jumps=93,Sayings=new[]{"This stays."}}};
        string path=Path.GetFullPath("profile.json");string memory=JsonSerializer.Serialize(sample);
        File.WriteAllText(path,memory);
        var pilot=Profile.Load(path);
        Guard(pilot.Current.Trust==.678&&pilot.Current.Jumps==93&&pilot.Current.AutoConnect&&pilot.Current.Sayings.Single()=="This stays."&&!pilot.CheckUpdates&&pilot.SkippedUpdate=="0.4.9","Save data");
        Guard(pilot.Write(path)&&File.ReadAllText(path+".previous")==memory,"Prior save");
        Guard(pilot.Write(path),"Repeat save");
        string broken=Path.GetFullPath("damaged.json");File.WriteAllText(broken,"{");
        Reject(()=>Profile.Load(broken));Guard(File.ReadAllText(broken)=="{","Corrupt save protection");
        Reject(()=>Profile.Parse("{\"Format\":99}"));
        string secret="telemetry-sample.bin";File.WriteAllBytes(secret,RandomNumberGenerator.GetBytes(42));
        string identity=Installation.FileFor(path),usageFile=Path.Combine(Path.GetDirectoryName(path)!,"usage.json");
        File.WriteAllBytes(identity,RandomNumberGenerator.GetBytes(42));
        File.WriteAllText(usageFile,"{\"Enabled\":false}");
        string before=Hash(exe),save=Hash(path),pair=Hash(secret),idHash=Hash(identity),settingsHash=Hash(usageFile);
        using(var tampered=new MemoryStream(File.ReadAllBytes(file))){
            tampered.WriteByte(0);
            Reject(()=>Updates.Install(tampered,release,exe,old,Updates.Key,CancellationToken.None));
        }
        using var zip=File.OpenRead(file);
        Reject(()=>Updates.Install(zip,release,exe,old,Updates.Key,new CancellationToken(true)));
        Guard(Hash(exe)==before&&!File.Exists(exe+".previous"),"Unchanged after cancellation");
        using(var lockFile=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read))
            Reject(()=>Updates.Install(zip,release,exe,old,Updates.Key,CancellationToken.None));
        Guard(Hash(exe)==before&&!Directory.EnumerateFiles(".","*.partial").Any(),"Locked update protection");
        Updates.Install(zip,release,exe,old,Updates.Key,CancellationToken.None);
        Guard(Hash(exe+".previous")==before&&Hash(exe)!=before&&Hash(path)==save&&Hash(secret)==pair,"Real swap + privacy");
        Guard(Hash(identity)==idHash&&Hash(usageFile)==settingsHash,"Preserve installation and usage choice");
        File.WriteAllText("passed.txt","Valid signature, tamper rejection, version checks, skip, canceled and locked installs, actual running EXE replacement, rollback copy and save preservation passed.");
    }
    public static async Task VerifyLive(string output){
        var r=await Updates.Check(CancellationToken.None);
        File.WriteAllText(output,r==null?"No newer release":r.Version.ToString());
    }
}
#endif
