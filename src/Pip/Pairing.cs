using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Pocket;

// Only an encrypted value is persisted. Bind the data to the current Windows
// user and this pilot. Neither a nickname nor a secret is a path component.
sealed class Pairing {
    readonly string file;
    readonly byte[] purpose;
    public Pairing(string directory,int seed){
        string tag=seed.ToString("X8");
        file=Path.Combine(directory,"telemetry-"+tag+".bin");
        purpose=Encoding.ASCII.GetBytes("PipFace/StarCitizen/1/"+tag);
    }
    public static Pairing For(Mind pilot)=>new(Path.GetDirectoryName(Profile.FileName)!,pilot.Seed);
    public bool Exists=>File.Exists(file);
    public static bool Valid(string s){
        if(s.Length<1||s.Length>128||s.Trim().Length==0)return false;
        foreach(char c in s)if(c<32||c>126)return false;
        return true;
    }
    public bool Save(string value){
        if(!Valid(value))return false;
        byte[] input=Encoding.ASCII.GetBytes(value);
        string pending=file+".new";
        try{
            var cipher=ProtectedData.Protect(input,purpose,DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(pending,cipher);
            File.Move(pending,file,true);
            return true;
        }catch{return false;}
        finally{
            CryptographicOperations.ZeroMemory(input);
            try{File.Delete(pending);}catch{}
        }
    }
    public string? Load(){
        try{
            if(new FileInfo(file).Length is <1 or >4096)return null;
            var value=ProtectedData.Unprotect(File.ReadAllBytes(file),purpose,DataProtectionScope.CurrentUser);
            try{
                string phrase=Encoding.ASCII.GetString(value);
                return Valid(phrase)?phrase:null;
            }finally{CryptographicOperations.ZeroMemory(value);}
        }catch{return null;}
    }
    public bool Forget(){
        try{
            if(!Directory.Exists(Path.GetDirectoryName(file)))return true;
            File.Delete(file);File.Delete(file+".new");return !Exists;
        }catch{return false;}
    }
}

// A saved phrase should only be sent to the local game's own listener.
// This never opens the game process or reads its files.
static class GameListener {
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int kind,uint reserved);
    public static bool Ready(){
        const int ipv4=2,ownerListeners=3;
        IntPtr table=IntPtr.Zero;
        try{
            int bytes=0;
            GetExtendedTcpTable(IntPtr.Zero,ref bytes,false,ipv4,ownerListeners,0);
            if(bytes<4||bytes>4194304)return false;
            int capacity=bytes;
            table=Marshal.AllocHGlobal(bytes);
            if(GetExtendedTcpTable(table,ref bytes,false,ipv4,ownerListeners,0)!=0)return false;
            int count=Marshal.ReadInt32(table);
            const int stride=24;
            if(count<0||count>(capacity-4)/stride)return false;
            int owner=0;
            for(int i=0;i<count;i++){
                int row=4+i*stride;
                if((Marshal.ReadByte(table,row+8)*256+Marshal.ReadByte(table,row+9))!=2942)continue;
                int address=Marshal.ReadInt32(table,row+4);
                if(address!=0&&address!=0x0100007f)continue;
                int pid=Marshal.ReadInt32(table,row+20);
                if(owner!=0&&owner!=pid)return false;
                owner=pid;
            }
            if(owner<=0)return false;
            using var proc=Process.GetProcessById(owner);
            return string.Equals(proc.ProcessName,"StarCitizen",StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
        finally{if(table!=IntPtr.Zero)Marshal.FreeHGlobal(table);}
    }
}

enum Stage { Offline, Waiting, Connecting, Online, Retry, Denied, Unreadable, Incompatible, Ended }
readonly record struct LinkUpdate(Stage Stage,string Text,Event? Cue=null,bool Playing=false,Route? Panel=null,string? Detail=null,Impression? Senses=null,bool Started=false,MissionView? Mission=null,LocalFix? TradingFix=null);

static class LinkPump {
    public static async Task Run(Pairing vault,string? once,Action<LinkUpdate> post,CancellationToken stop
#if TESTING
        ,Func<bool>? ready=null,int port=2942,int delayForTests=0
#endif
        ,ShipAlerts? alerts=null
    ){
        bool auto=once==null;
        int failures=0;
        Stage last=Stage.Offline;
        void Report(Stage stage,string text){
            if(!stop.IsCancellationRequested && last!=stage){post(new(stage,text));last=stage;}
        }
        Task Wait(int ms){
#if TESTING
            if(delayForTests>0)ms=delayForTests;
#endif
            return Task.Delay(ms,stop);
        }
        while(!stop.IsCancellationRequested){
#if TESTING
            bool available=ready?.Invoke()??GameListener.Ready();
#else
            bool available=GameListener.Ready();
#endif
            if(!available){
                if(!auto){Report(Stage.Ended,"Enable Game Telemetry in Star Citizen first.");return;}
                failures=0;
                Report(Stage.Waiting,"Waiting for Star Citizen telemetry");
                await Wait(4500).ConfigureAwait(false);
                continue;
            }
            string? phrase=once??vault.Load();
            if(phrase==null){
                Report(Stage.Unreadable,"Can’t open saved phrase. Forget it and pair again.");return;
            }
            stop.ThrowIfCancellationRequested();
            Report(Stage.Connecting,"Connecting to Star Citizen…");
            bool? inGame=null;
            var reactions=new Reactions(alerts);
            double shown=-1;
            bool hasPanel=false,hasHeading=false;
            Contract? lastJob=null;
            var timer=Stopwatch.StartNew();
            string reason="Game stream closed.";
            bool throttled=false;
            try{
                await LocalStream.Read(phrase,s=>{
                    if(stop.IsCancellationRequested)return;
                    double now=timer.Elapsed.TotalSeconds;
                    var e=reactions.Read(s,now);
                    bool nextPanel=reactions.Panel.HasValue;
                    bool nextHeading=reactions.Senses?.Heading!=null;
                    double interval=nextHeading?.125:nextPanel?.25:s.HasFlight?.125:1;
                    if(hasHeading==nextHeading&&lastJob==reactions.Mission?.Job&&inGame==s.HasPilot&&!e.HasValue&&nextPanel==hasPanel&&(now-shown<interval||(!nextPanel&&!s.HasPilot)))return;
                    hasHeading=nextHeading;
                    lastJob=reactions.Mission?.Job;hasPanel=nextPanel;shown=now;
                    inGame=s.HasPilot;
                    last=Stage.Online;
                    post(new(Stage.Online,s.HasPilot?"Connected":"Waiting for pilot",e,s.HasPilot,reactions.Panel,reactions.Detail,reactions.Senses,reactions.Started,reactions.Mission,s.TradingFix));
                },stop
#if TESTING
                 ,port
#endif
                ).ConfigureAwait(false);
            }catch(SessionError ex) when(ex.Code is "16" or "7"){
                Report(Stage.Denied,"Phrase rejected. Paste the current one from the game.");return;
            }catch(SessionError ex) when(ex.Code=="12"){
                Report(Stage.Incompatible,"Unsupported game version. Auto-connect paused.");return;
            }catch(SessionError ex){
                throttled=ex.Code=="8";reason=ex.Message;
            }catch(OperationCanceledException)when(!stop.IsCancellationRequested){reason="No new frames.";}
            catch(InvalidDataException){Report(Stage.Incompatible,"Unrecognized stream. Check your game version.");return;}
            catch(HttpRequestException){reason="Telemetry unavailable.";}
            catch(IOException){reason="The connection was interrupted.";}
            finally{phrase=null;}
            if(stop.IsCancellationRequested)return;
            if(!auto){Report(Stage.Ended,reason);return;}
            if(timer.Elapsed.TotalSeconds>=12&&inGame.HasValue)failures=0;
            int ms=throttled?30000:Math.Min(30000,3000<<Math.Min(4,failures++));
            Report(Stage.Retry,"Reconnecting in "+(ms/1000)+" seconds…");
            await Wait(ms).ConfigureAwait(false);
        }
    }
}
