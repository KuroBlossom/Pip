using System;
using static System.Math;

namespace Pocket;

enum Event { Launch, Jump, Shields, Bump, Land, Missile, Danger, Down, Lost, Safe, Pat, Snack, Wake,
    Hit, Barrage, Critical, Refill, Repair, Strain, Low, Cruise, Pyro, Crime, Gain, Spend, Hungry, Thirsty, Tipsy, Home,
    Recovered, LowFuel, Health, Approach, CheckIn, Hello,
    Aligned, Near, Final, Drop, Restored, Doors, Stall, Close, Boost, Flares, Air, Rads, Extreme, Unsafe, Zone, Eva, Gravity, Board, Mining, Drift, Pulse, Healed, Drink, Eat, Objective, Deadline, SystemFault, Tracking, TaskChanged }
enum Face { Calm, Curious, Brave, Wonder, Alarm, Dazed, Grin, Worried, Teary, Kiss, Snug, Sleep, Nibble, Wink, Focus, Judge,
    Flinch, Squash, Sip, Rich, Woozy, Peek, Shy, Tally, Brace, Relief, Fuming, Sulk }

sealed class Brain {
    public readonly Profile P;
    public Mind M=>P.Current;
    public readonly WorkingMemory Memory=new();
    public readonly Repertoire Words=new();
    public bool WasAnnoyed {get;private set;}
    public bool MakePeace;
    public readonly long DaysAway;
    public bool RecordLanding {get;private set;}
    public bool Comforted {get;private set;}
    public bool CareLanded {get;private set;}
    double savedAt;
    public Brain(Profile p){
        P=p;
        M.RestoreAccessories();
        if(M.LastSeen>0)M.Cool((double)DateTimeOffset.UtcNow.ToUnixTimeSeconds()-M.LastSeen);
        if(M.Annoyed)Expression=Face.Sulk;
        else if(M.Shy)Expression=Face.Shy;
        DaysAway=M.LastSeen>0?Max(0,(DateTimeOffset.UtcNow.ToUnixTimeSeconds()-M.LastSeen)/86400):0;
    }
    public Face Expression=Face.Curious;
    public double Since,Until=2.7;
    public bool InFlight;
    public double LastEvent,LastContact,Now;
    int last=-1;
    double prediction,affect,previousTime,idleAt=9;
    bool follow;
    Face? after;
    readonly Random rnd=new();
    static readonly double[] reward={.36,.55,-1,-.83,1,-.87,-.8,-.9,-1,.94};
    public Action<Event>? OnCue;
    public Action? OnChange;
    static double Unit(double x)=>Clamp(x,0,1);
    void Express(Face face,double duration){
        Expression=face; Since=Now; Until=Now+duration;
    }
    public void ClearSequence(){after=null;last=-1;prediction=0;follow=false;}
    public bool Anticipating=>prediction<-.64;
    public void Progress(){M.Steps=Min(9999999,M.Steps+1);M.BondBy(.005);OnChange?.Invoke();}
    public void ObserveLanding(bool gentle){
        M.LearnLanding(Memory.Cargo,gentle);MakePeace=false;
        if(gentle){
            M.SmoothStreak=Min(99999,M.SmoothStreak+1);
            RecordLanding=M.SmoothStreak>M.BestStreak;
            M.BestStreak=Max(M.SmoothStreak,M.BestStreak);
            M.Landing+=.26*(1-M.Landing);M.BondBy(.012);
        }else{
            M.SmoothStreak=0;M.Landing=Unit(M.Landing*.68);
        }
        OnChange?.Invoke();
    }
    public void Act(Event e){
        // Mouse and voice both enter here. A repeated pat must not interrupt an
        // alert, queue dialogue, refresh a memory or change the mood.
        if(e==Event.Pat){
            CareLanded=M.Care(false,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if(!CareLanded)return;
        }
        WasAnnoyed=M.Annoyed;
        LastContact=Now;
        bool flight=(int)e<reward.Length;
        Comforted=Memory.Tense(Now)||Memory.Recent(Event.Bump,Now,75)||Memory.Recent(Event.Missile,Now,45);
        Memory.Remember(e,Now);
        if(e is Event.Land or Event.Bump)ObserveLanding(e==Event.Land);
        follow=false;
        if(flight){
            int i=(int)e;
            if(last>=0 && last!=i && Now-LastEvent<180){
                double[] w=M.Associations;
                w[last]+=.5*(reward[i]-w[last]);
            }
            affect=Clamp(affect*.45*Exp(-(Now-LastEvent)/30)+reward[i],-1,1);
            last=i;LastEvent=Now;prediction=M.Associations[i];follow=true;
            M.Energy=Unit(M.Energy-.012);
            if(e==Event.Jump)M.Jumps=Min(9999999,M.Jumps+1);
            if(e==Event.Jump)M.Curiosity=Unit(M.Curiosity+.035);
            if(e==Event.Lost||e==Event.Down)M.Nerve*=.77;
            if(e==Event.Missile||e==Event.Shields)M.Nerve*=.97;
        }else if(e==Event.Pat||e==Event.Snack){
            if(e==Event.Snack)CareLanded=M.Care(true,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if(CareLanded)M.Settle(e==Event.Snack);
            if(CareLanded&&Comforted)M.Nerve+=.035*(1-M.Nerve);
            affect=Unit(affect+.5+M.Trust*.35);
        }else if(e==Event.Recovered){
            M.Nerve+=.23*(1-M.Nerve);M.BondBy(.012);
        }else if(e==Event.Critical)M.Nerve*=.84;
        else if(e==Event.Home)M.BondBy(.007);
        after=e switch{
            Event.Snack or Event.Pat when WasAnnoyed=>M.Annoyed?Face.Sulk:Face.Relief,
            Event.Land when WasAnnoyed=>M.Annoyed?Face.Judge:Face.Snug,
            Event.Pat when M.Shy=>Face.Snug,
            Event.Pat when Comforted=>Face.Relief,
            Event.Snack=>M.Shy?Face.Shy:M.Close?Face.Kiss:Face.Snug,
            Event.Hello when M.Shy=>Face.Curious,
            Event.Land when Comforted=>Face.Grin,
            Event.Recovered when Comforted=>Face.Snug,
            Event.Tracking or Event.TaskChanged=>Memory.Cargo?Face.Wink:Face.Focus,
            Event.Approach when M.LandingConfidence(Memory.Cargo)<.43=>Face.Peek,
            Event.Final=>Face.Focus,
            Event.Hit or Event.Close=>M.Courage>.66?Face.Brave:Face.Worried,
            Event.Healed or Event.Restored=>M.Trust>.52?Face.Wink:Face.Grin,
            Event.Eva=>Face.Curious,
            Event.Objective=>M.Voice==Voice.Deadpan?Face.Judge:Face.Grin,
            Event.Cruise=>Face.Snug,
            _=>(Face?)null
        };
        var pose=e switch{
            Event.Bump when M.Furious => (Face.Fuming,3.0),
            Event.Bump when M.Annoyed => (Face.Flinch,1.1),
            Event.Pat when WasAnnoyed => (Face.Sulk,1.9),
            Event.CheckIn or Event.Hello when M.Annoyed => (Face.Sulk,3.1),
            Event.Land when WasAnnoyed => (Face.Relief,2.2),
            Event.Launch when M.Annoyed => (Face.Judge,2.3),
            Event.Hello when M.Shy => (Face.Shy,2.8),
            Event.Hello when DaysAway>=1 => (M.Close?Face.Kiss:Face.Grin,3.3),
            Event.Tracking or Event.TaskChanged => (Face.Tally,2.5),
            Event.Land when Comforted => (Face.Relief,2.2),
            Event.Recovered when Comforted => (Face.Relief,2.4),
            Event.Aligned or Event.Unsafe or Event.Mining or Event.Deadline => (Face.Focus,3.6),
            Event.Near or Event.Board => (Face.Curious,3.6),
            Event.Final or Event.Drift => (Face.Brave,3.6),
            Event.Drop or Event.Gravity => (Face.Grin,3.6),
            Event.Restored or Event.Zone or Event.Healed => (Face.Snug,3.6),
            Event.Doors or Event.Flares or Event.Air or Event.Pulse => (Face.Worried,3.6),
            Event.Stall or Event.Rads or Event.SystemFault => (Face.Alarm,3.1),
            Event.Close => (Face.Flinch,3.6),
            Event.Boost => (Face.Squash,3.6),
            Event.Extreme => (Face.Dazed,3.6),
            Event.Eva => (Face.Wonder,3.6),
            Event.Drink => (Face.Sip,3.6),
            Event.Eat => (Face.Nibble,3.6),
            Event.Objective => (Face.Wink,3.6),
            Event.Launch => (M.Landing<.38?Face.Worried:Face.Brave,1.4),
            Event.Jump => (Face.Wonder,3.6),
            Event.Shields or Event.Missile => (Face.Alarm,2.3+(1-M.Courage)*.8),
            Event.Bump => (Face.Dazed,2.1),
            Event.Land or Event.Safe or Event.Repair => (Face.Grin,2.8),
            Event.Health or Event.Danger or Event.LowFuel => (Face.Worried,4.2),
            Event.Down or Event.Lost or Event.Critical => (Face.Teary,5.4),
            Event.Pat => (M.Shy?Face.Shy:Face.Kiss,2.4+M.Trust),
            Event.Hungry or Event.Snack => (Face.Nibble,3.6),
            Event.Hit => (Face.Flinch,1.3),
            Event.Barrage => (M.Courage>.75?Face.Brave:Face.Alarm,3.5),
            Event.Refill or Event.Thirsty => (Face.Sip,3.3),
            Event.Strain => (Face.Squash,2.6),
            Event.Low => (Face.Peek,3.5),
            Event.Cruise => (Face.Sleep,8.5),
            Event.Pyro => (M.Voice==Voice.Daredevil?Face.Grin:Face.Judge,4.1),
            Event.Crime => (Face.Judge,4.4),
            Event.Gain => (Face.Rich,3.5),
            Event.Spend => (Face.Alarm,3.2),
            Event.Tipsy => (Face.Woozy,5),
            Event.Home => (M.Trust>.55?Face.Kiss:Face.Grin,3.9),
            Event.Recovered => (M.Courage>.65?Face.Wink:Face.Snug,3.8),
            Event.Approach => (M.LandingConfidence(Memory.Cargo)<.43?Face.Brace:M.LandingConfidence(Memory.Cargo)>.81?Face.Snug:Face.Focus,3.6),
            Event.CheckIn when M.Shy => (Face.Shy,3.1),
            Event.CheckIn when Memory.Cargo => (Face.Tally,2.7),
            Event.CheckIn => (M.Voice switch{Voice.Deadpan=>Face.Judge,Voice.Guardian=>Face.Snug,Voice.Daredevil=>Face.Brave,Voice.Dreamer=>Face.Wonder,_=>Face.Grin},3.6),
            _ => (Face.Curious,2.3)
        };
        Express(pose.Item1,pose.Item2);
        idleAt=Until+5+rnd.NextDouble()*9;
        OnChange?.Invoke(); OnCue?.Invoke(e);
    }
    public Face AfterBump=>M.Landing<.25?Face.Worried:M.Voice switch {
        Voice.Guardian=>Face.Worried,Voice.Daredevil=>Face.Wink,Voice.Dreamer=>Face.Wonder,
        Voice.Cheerleader=>Face.Grin,_=>Face.Judge
    };
    public void Step(double time,bool visibleDesktop=false){
        Now=time;
        bool upset=M.Annoyed;
        M.Cool(time-previousTime);
        if(upset&&!M.Annoyed)MakePeace=true;
        double dt=Clamp(time-previousTime,0,.5); previousTime=time;
        M.Energy=Unit(M.Energy+dt*(Expression==Face.Sleep?.0035:-.000085));
        Memory.Prune(time);
        bool playing=InFlight&&time<=Memory.ConnectedUntil;
        bool desktop=!InFlight&&visibleDesktop&&Expression!=Face.Sleep;
        if(playing||desktop){
            if(playing)M.SpendTime(Memory.Activity,dt);
            else{
                // Keep desktop companionship separate from flight and activity statistics.
                M.DesktopSeconds=Min(1e10,M.DesktopSeconds+dt);
                M.BondBy(dt/44000);
            }
            if(time-savedAt>=60){savedAt=time;OnChange?.Invoke();}
        }
        int earned=M.EarnRewards();
        if(earned!=0)OnChange?.Invoke();
        if(time<Until)return;
        if(after is Face next){after=null;Express(next,next==Face.Focus?5.8:1.9);return;}
        if(follow){
            follow=false;
            if(Expression==Face.Fuming){Express(Face.Sulk,6.5);return;}
            if(Expression==Face.Flinch&&M.Annoyed){Express(Face.Judge,4);return;}
            if(Expression==Face.Dazed){Express(AfterBump,3.9);return;}
            if(prediction<-.64){Express(Face.Worried,3.9);return;}
            if(prediction>.64){Express(Face.Grin,3.3);return;}
            if(affect<-.3){Express(Face.Worried,2.7+(1-M.Courage)*2);return;}
            if(affect>.27){Express(Face.Snug,2.3);return;}
        }
        if(Expression is Face.Kiss or Face.Nibble or Face.Sip){Express(Face.Snug,1.7);return;}
        if(!InFlight && time-LastContact>65+M.Energy*63){
            if(Expression!=Face.Sleep)Express(Face.Sleep,0);
            else if(time-Since>33 && M.Energy>.32){LastContact=time;idleAt=time+7;Express(Face.Curious,3.5);}
            return;
        }
        if(time>=idleAt){
            idleAt=time+10+rnd.NextDouble()*16-M.Curiosity*5-M.Spunk*2;
            double roll=rnd.NextDouble();
            Face? idea=Memory.Activity switch{
                Activity.Combat=>M.Courage>.56?Face.Brave:Face.Focus,
                _ when M.Annoyed&&roll<.65=>Face.Sulk,
                Activity.Cargo when roll<.36=>Face.Tally,
                Activity.Eva when roll<.45=>Face.Wonder,
                Activity.Mining when roll<.52=>Face.Focus,
                _ when Memory.Tense(time)=>Face.Worried,
                _ when M.Shy&&roll<.43=>Face.Shy,
                _ when M.Close&&roll<.12=>Face.Grin,
                _=>null
            };
            if(idea.HasValue){Express(idea.Value,1.9+rnd.NextDouble());return;}
            Express(roll<.38+M.Curiosity*.25?Face.Curious:roll<.81?Face.Snug:M.Trust>.52?Face.Wink:Face.Focus,1.2+rnd.NextDouble()*1.7);
        }else if(Expression!=Face.Calm) Express(Face.Calm,0);
    }
}
