using System;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PipCommunity;

namespace Pocket;
sealed partial class Pet {
    internal async Task CheckCommunity(string dir,int port){
        void Check(bool condition,string message){
            if(!condition)throw new Exception(message);
        }
        void Click(Button button){
            Check(button.IsEnabled,"Disabled button "+button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Capture(string name){
            var w=communityWindow!;w.UpdateLayout();
            var content=(FrameworkElement)w.Content;
            var bitmap=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using var output=File.Create(Path.Combine(dir,name+".png"));png.Save(output);
        }
        async Task Settle(){
            for(int i=0;i<500&&community.Busy;i++)await Task.Delay(20);
            Check(community.Current,community.Problem??"No fresh snapshot.");
        }
        Check(Places.List.Length>=120,"Catalog");
        Check(Places.Resolve("Grim hecks").Single().Id=="s11","Spoken alias");
        Check(Places.Resolve("EvruS harbor").Single().Id=="s10","Spelling");
        Check(Places.Around(new LocalFix("Stanton","Crusader|Yela|Green Imperial Housing Exchange"))?.Id=="s11","Local read");
        Check(Places.Around(new LocalFix("Stanton","Grim hecks"))==null,"No fuzzy auto match");
        Check(Places.Around(new LocalFix("Pyro","Grim HEX"))==null,"Same system");
        foreach(string host in new[]{"http://example.com","https://name:pass@invalid.com","https://example.org/places","https://example.org?query=here"}){
            bool rejected=false;
            try{CommunityClient.ParseServer(host);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Rejected host "+host);
        }
        var command=new CommunitySpeech();
        Check(command.Parse("Pip check in")!.Action==CommunityAction.Say,"Ask a place");
        Check(command.Parse("confirm",true)!.Action==CommunityAction.Say,"No implicit place");
        Check(command.Parse("Grim hex",true)!.Action==CommunityAction.Say,"Require approval");
        Check(command.Parse("cancel",true)!.Action==CommunityAction.Say&&command.Parse("confirm",true)==null,"Cancel");
        Check(command.Parse("Pip check in at Nyx gateway")!.Place==null,"Ambiguous");
        Check(command.Parse("second",true)!.Place!=null,"Choose one");
        Check(command.Parse("Pip check in at Grim hacks")!.Place?.Id=="s11","Read back");
        var post=command.Parse("confirm",true)!;
        Check(post.Action==CommunityAction.Submit&&post.Place?.Id=="s11"&&!command.Pending,"Only explicit approval");
        Check(command.Parse("confirm",true)==null,"No replay");
        var demo=new Snapshot(1800000000,[new("s10",3,0,0,1799998500),new("s11",1,1,1,1799999940),new("c2",5,4,5,1799999940)],
            [new("s10",2,12,20,80),new("s11",3,4,9,12)],[]);
        string Answer(string phrase,LocalFix? fix=null)=>AnswerCommunity(command.Parse(phrase)!,demo,fix);
        Check(Answer("Pip what's the busiest station right now").Contains("Grim HEX"),"Recency");
        Check(Answer("Pip busiest station in the last thirty minutes").Contains("Everus"),"Raw count");
        Check(Answer("Pip what's the busiest station of all time").Contains("80 visits"),"All time");
        Check(Answer("Pip busiest station over the last seven days").Contains("12 visits"),"Week");
        Check(Answer("Pip any Pippers around Hurston").Contains("3 visits"),"Region");
        Check(Answer("Pip any Pippers nearby",new LocalFix("Nyx","Levski")).Contains("5 visits"),"Nearby");
        Check(Answer("Pip any Pippers nearby").Contains("can’t place"),"Unknown location");
        Check(Answer("Pip where's everyone hanging out").Contains("Levski"),"Any location");
        Check(ActivityReport.Busiest(demo with {Rows=[new("s10",1,1,1,0),new("s11",1,1,1,0)]}).Contains("tied"),"Tie");
        var english=VoiceListener.English()??throw new Exception("No Windows English");
        using(var engine=new SpeechRecognitionEngine(english)){
            PhraseBook.Build(null,out var map,out _);
            engine.LoadGrammar(PhraseBook.GrammarFor(map,english.Culture));
            engine.LoadGrammar(TradeSpeech.Build(english.Culture,false));
            engine.LoadGrammar(TradeSpeech.Build(english.Culture,true));
            engine.LoadGrammar(CommunitySpeech.Build(english.Culture,false));
            engine.LoadGrammar(CommunitySpeech.Build(english.Culture,true));
            foreach(string phrase in new[]{"Pip check in","Pip check in at Grim Hex","Pip what's the busiest station right now",
                "Pip any pippers around Hurston","Pip busiest city today","Pip check in at area eighteen","Pip check in at Levski","confirm","cancel",
                "Pip mission report","Pip where can I sell R M C","the second one"}){
                var hit=engine.EmulateRecognize(phrase);
                Check(hit!=null,"Speech grammar "+phrase);
            }
            using var synth=new SpeechSynthesizer();
            using var wav=new MemoryStream();synth.SetOutputToWaveStream(wav);synth.Speak("Pip, what's the busiest station right now?");
            synth.SetOutputToNull();wav.Position=0;engine.SetInputToWaveStream(wav);
            var heard=engine.Recognize(TimeSpan.FromSeconds(8));engine.SetInputToNull();
            File.WriteAllText(Path.Combine(dir,"voice.txt"),heard?.Text+" "+heard?.Confidence);
            Check(heard?.Grammar.Name=="Community question"&&command.Parse(heard.Text)?.Action==CommunityAction.Rank,"Synthetic station question");
        }
        var uri=new Uri("http://127.0.0.1:"+port+"/");
        await community.DisposeAsync();community=new CommunityClient(uri);
        var identity=InstallationChecks.Run(dir);
        var counterUri=new Uri("http://127.0.0.1:"+int.Parse(Environment.GetEnvironmentVariable("PIP_TEST_USAGE_PORT")!)+"/");
        string scratch=Path.Combine(dir,Guid.NewGuid().ToString("N"),"profile.json");
        var today=new DateTime(2026,12,28,23,59,0,DateTimeKind.Utc);
        await UsageChecks.BeforeOptIn(dir,identity,counterUri,today);
        using(var first=new Usage(scratch,counterUri)){
            Check(first.NeedsChoice&&!first.Enabled,"First launch private");
            await first.Poll(identity,30,today);
            UsageChecks.Answer(first,true);
            Check(!first.NeedsChoice&&first.Enabled,"Explicit opt in");
            await first.Poll(identity,1,today);
            await Task.WhenAll(first.Poll(identity,30,today),first.Poll(identity,31,today));
            await first.Poll(identity,89,today);
            Check(!File.ReadAllText(Path.Combine(Path.GetDirectoryName(scratch)!,"usage.json")).Contains("2026-12-28"),"Offline retry delay");
            await first.Poll(identity,90,today);
            Check(File.ReadAllText(Path.Combine(Path.GetDirectoryName(scratch)!,"usage.json")).Contains("2026-12-28"),"First activation");
        }
        using(var again=new Usage(scratch,counterUri)){
            Check(!again.NeedsChoice&&again.Enabled,"Remember opt in");
            await again.Poll(identity,31,today);
            await again.Poll(identity,100,today.AddDays(1));
            Check(again.SetEnabled(false),"Disable reporting");
        }
        using(var off=new Usage(scratch,counterUri)){
            Check(!off.Enabled&&!off.NeedsChoice,"Respect saved opt out");
            await off.Poll(identity,50,today.AddDays(2));
        }
        Check(!community.Enabled&&community.Board==null,"Registration must not enable or populate visits");
        Check(!community.Enabled&&!await community.Sync(post.Place),"Off by default");
        ShowCommunity();
        var w=communityWindow!;
        Capture("welcome");
        Click(w.Enable);await Settle();
        Check(community.Board!.Rows.Length==0,"Clean test server");
        w.Search.Text="grim hecks";Check(w.Matches.Children.Count>0,"Search");
        Click((Button)w.Matches.Children[0]);
        Check(w.Search.Text=="Grim HEX"&&community.Board.Rows.Length==0,"Manual preview");
        Click(w.Submit);await Settle();
        Check(community.Board.Rows.Single().Visits==1,"Visit button");
        Check(await RequestCommunity(post.Place)&&community.Board.Duplicate&&community.Board.Rows.Single().Visits==1,"Retry");
        await using var other=new CommunityClient(uri);
        other.Enable();
        foreach(string name in new[]{"Grim HEX","Port Tressler","New Babbage"})
            Check(await other.Sync(Places.Resolve(name).Single()),"Second client "+name);
        tradingFix=new LocalFix("Stanton","Grim HEX");phase=Stage.Online;b.InFlight=true;lastRoute=b.Now;
        Check(await RequestCommunity()&&community.Board.Rows.Sum(r=>r.Visits)==4,"Shared results");
        Check(w.Rows.Children.Count==3,"Ranked table");
        Capture("recent");
        Click(w.History);
        Check(w.Rows.Children.Count==3&&w.Days.Children.Count==30,"Activity history");
        Capture("history");
        Click((Button)w.Category.Children[1]);Check(w.Rows.Children.Count==2,"Station filter");
        Click(w.Disconnect);Check(!community.Enabled&&community.Board==null&&!community.Recent("s11"),"Turn off");
        w.Close();
    }
}
