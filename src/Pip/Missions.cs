using System;
using System.Text.RegularExpressions;
using static System.Math;
namespace Pocket;

enum FreightTask { Unknown, Collect, Deliver }
enum MissionDisplay { Automatic, Pinned, Off }
readonly record struct Contract(string Key,int Done,int Total,long Ends,string Title="",string Objective="") {
    public bool HasCount=>Total>0&&Done>=0&&Done<=Total;
    public bool SameJob(Contract old)=>Key.Length>0&&Key==old.Key&&Ends==old.Ends;
    static readonly Regex freight=new(@"\b(cargo|hauling|haul|freight|shipment[s]?|parcel[s]?|boxes|crate[s]?|courier|packages?|deliveries|delivery|consignment[s]?)\b|(?:^|[^a-z])scu\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static readonly Regex action=new(@"\b(pick up|pickup|collect|load|retrieve|deliver|drop off|drop-off|unload)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    public FreightTask FreightAction(){
        var matches=action.Matches(Objective);
        if(matches.Count!=1)return FreightTask.Unknown;
        return matches[0].Value.ToLowerInvariant() switch{
            "deliver" or "drop off" or "drop-off" or "unload"=>FreightTask.Deliver,
            _=>FreightTask.Collect
        };
    }
    public bool Freight=>freight.IsMatch(Title)||freight.IsMatch(Objective);
}
readonly record struct MissionView(Contract Job,bool Cargo,int? Seconds,int? AfterJump,FreightTask Freight=FreightTask.Unknown){
    public bool Urgent=>Seconds is >0 and <=60;
    public string Title=>Job.Title.Length>0?Job.Title:"Tracked mission";
    public string Count=>Job.HasCount?$"{Job.Done} OF {Job.Total} STEPS":Cargo?"CARGO":"MISSION";
    public string Clock=>Seconds is int t?t>0?HudText.Time(t)+" LEFT":"TIME UP":"";
    public string Forecast=>AfterJump is int sec?sec<=0?"QT MAY EXCEED TIMER":"~"+HudText.Time(sec)+" AFTER QT":"";
}

// The feed reports one tracked contract. Revisions are deltas, not new accepts.
// Never interpret disappearing text, a balance delta or an empty track as a payout.
sealed class MissionTracker {
    public MissionView? View {get;private set;}
    public Contract? Current {get;private set;}
    public string? Info {get;private set;}
    long? remaining;
    bool five,one,cargo;
    FreightTask action;
    public Event? Read(Sample s){
        Info=null;
        if(!s.Tracked){
            Current=null;View=null;remaining=null;five=one=cargo=false;
            return null;
        }
        Event? cue=null;
        if(s.Job is Contract job&&Current!=job){
            if(Current is Contract old&&job.SameJob(old)){
                if(job.HasCount&&job.Done>old.Done){
                    Info=$"OBJECTIVES   {job.Done} of {job.Total}";cue=Event.Objective;
                }else if(job.Objective.Length>0&&job.Objective!=old.Objective)cue=Event.TaskChanged;
            }else{
                remaining=null;five=one=cargo=false;
                if(job.Title.Length>0||job.Objective.Length>0)cue=Event.Tracking;
            }
            cargo|=job.Freight;action=cargo?job.FreightAction():FreightTask.Unknown;Current=job;
        }
        if(Current is not Contract c)return null;
        int? seconds=null,slack=null;
        if(c.Ends>0&&s.GameTime>0){
            long left=c.Ends-s.GameTime;
            seconds=(int)Clamp(Ceiling(left/1000d),0,int.MaxValue);
            if(left>0&&s.Quantum&&s.Jump.Eta is float eta&&eta>0)
                slack=(int)Clamp(Floor(left/1000d-eta),-604800,int.MaxValue);
            if(!c.HasCount||c.Done<c.Total){
                if(left>0&&left<=60000&&!one){one=five=true;cue=Event.Deadline;}
                else if(left>60000&&left<=300000&&!five&&remaining>300000){five=true;cue=Event.Deadline;}
            }
            remaining=left;
            if(cue==Event.Deadline)Info="CONTRACT   "+HudText.Time(seconds.Value)+" LEFT";
        }
        View=new(c,cargo,seconds,slack,action);
        return cue;
    }
}
