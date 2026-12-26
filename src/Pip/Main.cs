using System;
using System.IO;
using System.Windows;
using System.Threading;
namespace Pocket;
static class Program {
    [STAThread]
    public static int Main(string[] args){
#if TESTING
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
