using System;
using System.Globalization;
using static System.Math;
namespace Pocket;

enum TravelDisplay { Live, Calls, Off }
enum DriveState { Unknown, Off, Idle, Aligning, Traveling, Cooldown }
readonly record struct Drive(DriveState State, float Spool, float Calibration, string Name, float? Eta, double? Distance) {
    public static Drive Read(Proto p){
        string name=p.Child(4,out var target)?HudText.Clean(target.Text(2)):"";
        var eta=p.Scalar(5);
        var distance=p.Precise(6);
        return new((DriveState)p.UInt(1),Clamp(p.Real(2),0,1),Clamp(p.Real(3),0,1),name,
            eta is >=0 and <=604800?eta:null,distance is >=0 and <1e18?distance:null);
    }
}
static class HudText {
    static readonly CultureInfo en=CultureInfo.InvariantCulture;
    public static string Clean(string name){
        var buf=new System.Text.StringBuilder();
        foreach(var ch in name){
            if(char.IsControl(ch)||CharUnicodeInfo.GetUnicodeCategory(ch)==UnicodeCategory.Format||ch=='\u2028'||ch=='\u2029')continue;
            buf.Append(ch);
        }
        return buf.ToString().Trim();
    }
    public static string Time(int seconds)=>seconds>=3600?$"{seconds/3600}:{seconds/60%60:00}:{seconds%60:00}":$"{seconds/60:00}:{seconds%60:00}";
    // Match the flight HUD’s uppercase long-range labels. The feed stays in meters.
    static readonly string[] units={"m","km","MM","GM","TM","PM","EM"};
    public static string Range(double meters){
        int unit=0;
        double value=meters;
        while(unit<units.Length-1&&Round(value,unit==0?0:2,MidpointRounding.AwayFromZero)>=1000){
            value/=1000;
            unit++;
        }
        return value.ToString(unit==0?"0":"0.##",en)+" "+units[unit];
    }
    public static string Percent(float? x)=>x.HasValue?Round(Clamp(x.Value,0,1)*100)+"%":"N/A";
}

// No projected arrival on lost data. A partial jump can only report observed time.
readonly record struct Route(string Target,string Detail,string Label,string Value,int Progress,bool Final=false,bool Aligning=false){
    public string TimeReport => Label+"   "+Value+
        (!Aligning&&Detail.EndsWith(" left",StringComparison.Ordinal)?"   ·   "+Detail:"");
}
sealed class Navigator {
    double start,firstRange,readyAgain;
    bool flying,partial,aligned,called30,called10;
    DriveState last;
    float? priorEta;
    public Route? Panel {get;private set;}
    public string? Summary {get;private set;}
    public Event? Read(Drive d,double now){
        Summary=null;Panel=null;
        var before=last;last=d.State;
        Event? cue=null;
        if(d.State==DriveState.Traveling){
            aligned=false;
            bool entering=!flying;
            if(entering){
                flying=true;start=now;partial=before==DriveState.Unknown;
                firstRange=partial?0:d.Distance??0;
                called30=called10=false;priorEta=null;
            }
            if(d.Eta is float eta){
                if(eta<=10&&!called10){
                    called10=called30=true;
                    if(eta>0)cue=Event.Final;
                }else if(eta<=30&&!called30){
                    called30=true;
                    if(priorEta is >30||eta>=22)cue=Event.Near;
                }
                priorEta=eta;
            }
            bool final=d.Eta is >0 and <=10;
            int percent=firstRange>0&&d.Distance.HasValue?(int)Clamp(100-100*d.Distance.Value/firstRange,0,100):-1;
            int elapsed=(int)Max(0,now-start);
            Panel=new Route(!string.IsNullOrEmpty(d.Name)?d.Name:"Quantum travel",
                d.Distance is double meters?HudText.Range(meters)+" left":"In quantum",
                d.Eta.HasValue?"ETA":partial?"TRACKED":"ELAPSED",
                HudText.Time(d.Eta.HasValue?(int)Ceiling(d.Eta.Value):elapsed),percent,final);
            return cue;
        }
        if(flying){
            flying=false;
            if(d.State is DriveState.Cooldown or DriveState.Idle or DriveState.Off){
                Summary=(partial?"TRACKED   ":"TIME IN QUANTUM   ")+HudText.Time((int)Max(0,Round(now-start)));
                cue=Event.Drop;
            }
        }
        if(d.State==DriveState.Aligning&&(d.Calibration>0||!string.IsNullOrEmpty(d.Name))){
            bool ready=d.Spool>=.999f&&d.Calibration>=.999f;
            if(ready&&!aligned&&now>=readyAgain){cue=Event.Aligned;readyAgain=now+16;}
            aligned=ready;
            int spool=(int)Floor(d.Spool*100),cal=(int)Floor(d.Calibration*100);
            Panel=new Route(!string.IsNullOrEmpty(d.Name)?d.Name:"Quantum drive",ready?"Fully calibrated":"Spool "+spool+"%  ·  Cal "+cal+"%",
                "DRIVE",ready?"READY":Min(spool,cal)+"%",ready?100:Min(spool,cal),false,true);
        }else aligned=false;
        return cue;
    }
}
