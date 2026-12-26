#if TESTING
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
namespace Pocket;
static class ConnectionChecks {
    public static async Task Verify(string step,string dir,int port){
        var v=new Pairing(dir,482);
        string fake=Environment.GetEnvironmentVariable("PIP_TEST_PHRASE") ?? throw new InvalidOperationException();
        static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        if(step=="store"){
            Require(v.Save(fake)&&v.Exists,"Unable to protect test phrase");
            var serialized=File.ReadAllBytes(Directory.GetFiles(dir,"*.bin").Single());
            Require(!Encoding.ASCII.GetString(serialized).Contains(fake),"Plain phrase in file");
            Require(v.Load()==fake,"Round trip");
            var alternate=new Pairing(dir,861);
            Require(alternate.Load()==null,"Pilot isolation failed");
            var second=Guid.NewGuid().ToString("N");
            Require(alternate.Save(second)&&alternate.Load()==second&&v.Load()==fake,"Profiles collided");
            Require(alternate.Forget()&&!alternate.Exists,"Forget");
            return;
        }
        Require(v.Load()==fake,"Restart");
        var flow=new List<Stage>();int availableChecks=0,online=0;
        using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        void Record(LinkUpdate u){
            flow.Add(u.Stage);
            if(u.Stage==Stage.Online)online++;
            if(flow.Count>20)throw new InvalidOperationException("Polling indefinitely");
        }
        await LinkPump.Run(v,null,Record,cancel.Token,()=>++availableChecks>1,port,35);
        Require(flow.SequenceEqual(new[]{Stage.Waiting,Stage.Connecting,Stage.Online,Stage.Retry,Stage.Connecting,Stage.Online,Stage.Retry,Stage.Connecting,Stage.Denied}),"Stream restart and denial: "+string.Join(",",flow));
        Require(online==2,"Incorrect count");
        flow.Clear();
        using var pause=new CancellationTokenSource();
        try{await LinkPump.Run(v,null,u=>{Record(u);pause.Cancel();},pause.Token,()=>false,port,20);}
        catch(OperationCanceledException)when(pause.IsCancellationRequested){}
        Require(flow.Count==1&&flow[0]==Stage.Waiting,"Pause");
        flow.Clear();
        await LinkPump.Run(v,fake,Record,cancel.Token,()=>true,port,20);
        Require(flow.SequenceEqual(new[]{Stage.Connecting,Stage.Online,Stage.Ended}),"One time");
        var file=Directory.GetFiles(dir,"*.bin").Single();
        var blob=File.ReadAllBytes(file);blob[0]^=16;File.WriteAllBytes(file,blob);
        flow.Clear();
        await LinkPump.Run(v,null,Record,cancel.Token,()=>true,port,20);
        Require(flow.SequenceEqual(new[]{Stage.Unreadable}),"Unreadable pairing did not stop");
        Require(v.Forget()&&!v.Exists,"Deleting test pairing");
    }
}
#endif
