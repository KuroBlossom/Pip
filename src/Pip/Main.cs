using System;
using System.IO;
using System.Windows;
using System.Threading;
namespace Pocket;
static class Program {
    [STAThread]
    public static int Main(string[] args){
#if TESTING
        if(args.Length==3&&args[0]=="--community-check"){
            var runner=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var pilot=new Pet(null,true);runner.MainWindow=pilot;
            UsageChecks.BeforeRun(args[1]);
            pilot.Loaded+=async (_,_)=>{
                var result=Path.Combine(args[1],"result.txt");
                try{await pilot.CheckCommunity(args[1],int.Parse(args[2]));File.WriteAllText(result,"Passed");}
                catch(Exception ex){File.WriteAllText(result,ex.ToString());Environment.ExitCode=1;}
                finally{pilot.Close();}
            };
            runner.Run(pilot);return Environment.ExitCode;
        }
        if(args.Length==2&&args[0]=="--trade-desk-check"){
            var runner=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var pilot=new Pet(null,true);runner.MainWindow=pilot;
            pilot.Loaded+=async (_,_)=>{
                try{await pilot.CheckTradeDesk();File.WriteAllText(args[1],"Desk controls, HUD, UEX, follow-up context, price watch and reset passed.");}
                catch(Exception ex){File.WriteAllText(args[1],ex.ToString());Environment.ExitCode=1;}
                finally{pilot.Close();}
            };
            runner.Run(pilot);return Environment.ExitCode;
        }
        if(args.Length==2&&args[0]=="--market-fetch"){
            using var src=new MarketSource();
            var market=src.Load().GetAwaiter().GetResult();
            File.WriteAllText(args[1],market!=null?$"Market buyers {market.Buyers.Count} aliases {market.Goods.Count}":"Unavailable");
            return market==null?1:0;
        }
        if(args.Length==2&&args[0]=="--trade-check")return TradeChecks.Run(args[1]);
        if(args.Length==2&&args[0]=="--audition"){
            Directory.CreateDirectory(args[1]);
            try{
                var clock=System.Diagnostics.Stopwatch.StartNew();
                using var engine=new TinySpeaker();
                var initMs=clock.ElapsedMilliseconds;
                if(engine.Phonemes("Éli")!=engine.Phonemes("Eli"))throw new Exception("Accent folding");
                foreach(var (label,phrase,mood) in new[]{
                    ("Welcome","{name}! Hey. Come here a second.",Delivery.Happy),
                    ("Copilot","Welcome back, {name}. I missed flying with you.",Delivery.Happy),
                    ("Boarding","You fly, {name}. I’ll make the beeps.",Delivery.Happy),
                    ("Descent","I like speed, {name}. Just not straight down.",Delivery.Grumpy),
                    ("Cargo","Pickup next, {name}. Check the quantity.",Delivery.Normal),
                    ("Shields","Shields down, {name}!",Delivery.Warning),
                    ("Fallback","Shields down, {name}!",Delivery.Warning),
                    ("Landing","{name}, I’m supposed to be the reckless one!",Delivery.Grumpy),
                    ("Pet","I like you a ridiculous amount, {name}.",Delivery.Bashful)}){
                    if(!System.Linq.Enumerable.Any(Repertoire.All.Values,lines=>Array.IndexOf(lines,phrase)>=0))throw new Exception("Unknown sample "+label);
                    var personalized=Mind.Address(phrase,label=="Fallback"?"":"Kuro");
                    var audio=engine.Render(personalized,mood,72);
                    File.WriteAllBytes(Path.Combine(args[1],label+".wav"),audio);
                }
                var log=Path.Combine(args[1],"audition.txt");
                const string line="There you are, pilot! Ready for another flight?";
                File.WriteAllText(log,$"Init {initMs}ms. {engine.Phonemes(line)}\n");
                clock.Restart();
                var greeting=engine.Render(line,Delivery.Happy,72);
                File.WriteAllBytes(Path.Combine(args[1],"Relay.wav"),greeting);
                File.AppendAllText(log,$"Relay {greeting.Length/48000.0:F2}s rendered in {clock.ElapsedMilliseconds}ms\n");
                foreach(var (mood,phrase) in new[]{
                    (Delivery.Bashful,"So... you saved me a seat?"),
                    (Delivery.Warning,"We're coming out of quantum. Eyes up, pilot!"),
                    (Delivery.Grumpy,"Pilot. We talked about the landing gear."),
                    (Delivery.Normal,"Nyx I. ETA 02:07.")}){
                    clock.Restart();
                    var wav=engine.Render(phrase,mood,72);
                    File.AppendAllText(log,$"{mood} {wav.Length/48000.0:F2}s rendered in {clock.ElapsedMilliseconds}ms. {engine.Phonemes(phrase)}\n");
                    File.WriteAllBytes(Path.Combine(args[1],mood+".wav"),wav);
                }
                File.WriteAllBytes(Path.Combine(args[1],"Flight.wav"),engine.Render("About two minutes left. I’ll let you know when we’re close.",Delivery.Normal,72));
                File.WriteAllBytes(Path.Combine(args[1],"Range.wav"),engine.Render("We’ve got "+HudText.Range(3.72e9)+" left.",Delivery.Normal,72));
                File.WriteAllBytes(Path.Combine(args[1],"Approach.wav"),engine.Render("ArcCorp. ETA 01:23 · 55 MM left.",Delivery.Normal,72));
                File.WriteAllBytes(Path.Combine(args[1],"Fuel.wav"),engine.Render("Fuel check. H₂ 67% QT 32%",Delivery.Normal,72));
                return 0;
            }catch(Exception e){File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--upgrade-check"){
            try{UpdateChecks.Run(args[1],args[2]);return 0;}
            catch(Exception ex){File.WriteAllText("check-error.txt",ex.ToString());return 1;}
        }
        if(args.Length==2&&args[0]=="--live-check"){
            try{UpdateChecks.VerifyLive(args[1]).GetAwaiter().GetResult();return 0;}
            catch(Exception ex){File.WriteAllText("live-error.txt",ex.ToString());return 1;}
        }
        if(args.Length==4&&args[0]=="--test-auto"){
            try{ConnectionChecks.Verify(args[1],args[2],int.Parse(args[3])).GetAwaiter().GetResult();return 0;}
            catch(Exception e){File.WriteAllText(Path.Combine(args[2],"issue.txt"),e.ToString());return 1;}
        }
        if(args.Length==3 && args[0]=="--test-feed"){
            try{
                var react=new Reactions();var list=new System.Collections.Generic.List<Event>();
                LocalStream.Read(Environment.GetEnvironmentVariable("PIP_TEST_PHRASE") ?? throw new InvalidOperationException(),sample=>{
                    var ev=react.Read(sample,sample.Sequence/10d);
                    if(ev.HasValue)list.Add(ev.Value);
                    if(args[2].EndsWith("feed-quantum.txt"))HudChecks.Packet(sample,react);
                },CancellationToken.None,int.Parse(args[1])).GetAwaiter().GetResult();
                string result=string.Join(",",list);
                File.WriteAllText(args[2],result);return 0;
            }catch(Exception ex){
                File.WriteAllText(args[2],ex.GetType().Name+" "+ex.Message);return 2;
            }
        }
        if(args.Length==2 && args[0]=="--render"){
            try{Proof.Check();Proof.Review(args[1]);return 0;}
            catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"issue.txt"),ex.ToString());return 1;}
        }
        bool test=args.Length==2 && args[0]=="--smoke";
#else
        bool test=false;
#endif
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,test?null:@"Local\PipFace54D96B8B",out var first);
        if(!first && !test){signal.Set();return 0;}
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var pet=new Pet(signal,test);app.MainWindow=pet;
            if(!test)pet.ReviewPrivacy();
            if(!test&&args.Length==1&&args[0]=="--community"){
                void OpenCommunity(object? sender,EventArgs e){pet.ContentRendered-=OpenCommunity;pet.ShowCommunity();}
                pet.ContentRendered+=OpenCommunity;
            }
            if(!test&&args.Length==1&&args[0]=="--trade"){
                void OpenDesk(object? sender,EventArgs e){pet.ContentRendered-=OpenDesk;pet.ShowTrade();}
                pet.ContentRendered+=OpenDesk;
            }
            if(!test&&args.Length==1&&args[0]=="--voice"){
                void ShowVoice(object? sender,EventArgs e){pet.ContentRendered-=ShowVoice;pet.VoiceSettings();}
                pet.ContentRendered+=ShowVoice;
            }
#if TESTING
            if(test)pet.CheckWindow(args[1]);
#endif
            if(!test && args.Length==1 && args[0]=="--pair"){
                void PairOnce(object? sender,EventArgs e){pet.ContentRendered-=PairOnce;pet.ShowLink();}
                pet.ContentRendered+=PairOnce;
            }
            return app.Run(pet);
        }catch(Exception ex){
#if TESTING
            if(test)File.WriteAllText(args[1],ex.ToString());
            else
#endif
            MessageBox.Show(ex.Message,"Pip",MessageBoxButton.OK,MessageBoxImage.Warning);
            return 1;
        }
    }
}
