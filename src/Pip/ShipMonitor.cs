namespace Pocket;

// Menu changes apply to the running telemetry reader, separately for each pilot.
sealed class ShipAlerts {
    volatile bool weapons=true,shields=true;
    public bool Weapons {get=>weapons;set=>weapons=value;}
    public bool Shields {get=>shields;set=>shields=value;}
}

// A missing power message means unknown. A present but empty protobuf means all off.
readonly record struct ShipPower(bool Reactor,bool Engines,bool Weapons,bool Cooling,bool Radar,bool Generators,bool Emitters){
    public static ShipPower Read(Proto p)=>new(p.UInt(1)!=0,p.UInt(2)!=0,p.UInt(3)!=0,
        p.UInt(4)!=0,p.UInt(7)!=0,p.UInt(8)!=0,p.UInt(9)!=0);
}

[System.Flags]
enum SystemGroup { Power=1,Weapons=2,Thrusters=4,Shields=8,Cooling=16,Drive=32,Radar=64,All=127 }

// A separate latch for each indicator prevents both a stale warning after a switch
// and one disabled group masking a new problem in another. Flash/steady are one state.
sealed class Lamp {
    double? healthySince,majorSince;
    public void Reset(){healthySince=majorSince=null;}
    public bool Check(Sample s,SystemGroup group,double t,bool eligible,bool evidence,bool maySpeak){
        if(!eligible||(s.Offline&group)!=0){Reset();return false;}
        if((s.Major&group)==0){
            majorSince=null;
            if((s.Normal&group)!=0)healthySince??=t;
            else if((s.Minor&group)==0)healthySince=null;
            return false;
        }
        if(healthySince is double good){
            healthySince=null;
            if(t-good>=.75)majorSince=t;
        }
        if(majorSince is not double since||!maySpeak||t-since<(group==SystemGroup.Thrusters?2:1.2))return false;
        // A warning without supporting evidence must not come back later on an unrelated hit.
        majorSince=null;return evidence;
    }
}

sealed class ShipMonitor {
    readonly ShipAlerts alerts;
    public ShipMonitor(ShipAlerts alerts){this.alerts=alerts;}
    public bool ControlsStable {get;private set;}
    public bool PodsStable {get;private set;}
    public string? Warning {get;private set;}
    readonly Lamp[] lamps={new(),new(),new(),new(),new(),new(),new()};
    static readonly string[] names={"POWER","WEAPONS","THRUSTERS","SHIELDS","COOLING","QUANTUM DRIVE","RADAR"};
    double settleUntil,weaponUntil,shieldUntil,hitUntil=-1,impactUntil=-1,nextReport;
    double? lowSince,lostAt;
    bool armed;
    static bool Powered(Sample s)=>s.HasFlight&&(s.Offline&SystemGroup.Power)==0&&s.Operator!=1&&s.Power?.Reactor!=false&&s.Life==null;
    static bool InJump(Sample s)=>s.Quantum||s.Operator==8||s.Jump.State is DriveState.Aligning or DriveState.Traveling or DriveState.Cooldown;
    static bool WeaponsUp(Sample s)=>s.Power?.Weapons!=false&&s.Operator is null or 0 or 3 or 4 or 5;
    static bool ShieldsUp(Sample s)=>(s.Offline&SystemGroup.Shields)==0&&s.Power?.Generators!=false&&s.Power?.Emitters!=false;
    static bool Switched(Sample a,Sample b)=>a.Craft!=b.Craft||a.Master!=b.Master||a.Power?.Reactor!=b.Power?.Reactor;
    void ClearShields(){armed=false;lowSince=lostAt=null;}
    public Event? Read(Sample s,Sample? previous,double t){
        Warning=null;
        var old=previous??s;
        ControlsStable=Powered(old)&&Powered(s)&&!old.Spooling&&!s.Spooling&&!Switched(old,s);
        bool change=s.Operator!=old.Operator||s.Preset!=old.Preset||s.Power?.Weapons!=old.Power?.Weapons;
        if(change)weaponUntil=t+2;
        PodsStable=ControlsStable&&t>=weaponUntil&&WeaponsUp(s)&&WeaponsUp(old)&&s.ArmedPreset==old.ArmedPreset;
        // Discard pending faults on entry as well as exit. Wait through cooldown
        // and allow the instruments to finish settling before learning a new baseline.
        bool travel=InJump(old)||InJump(s);
        if(!ControlsStable||travel||s.Landed||old.Landed||s.Nav||old.Nav){
            ClearShields();hitUntil=impactUntil=-1;
            foreach(var lamp in lamps)lamp.Reset();
            settleUntil=System.Math.Max(settleUntil,t+(travel?5:3));
            return null;
        }
        bool impact=s.Ship<old.Ship-.0001f;
        if(s.Hit||impact)hitUntil=t+3;
        if(impact||s.Hit&&s.Major.HasFlag(SystemGroup.Weapons))impactUntil=t+3;
        bool damage=t<=hitUntil,stable=t>=settleUntil;
        if(!ShieldsUp(old)||!ShieldsUp(s))shieldUntil=t+2;
        bool shields=alerts.Shields&&ShieldsUp(s)&&ShieldsUp(old)&&t>=shieldUntil&&(stable||damage);
        Event? result=null;
        if(!shields||!s.Shield.HasValue||!old.Shield.HasValue)ClearShields();
        else{
            if(s.Shield>.18f||old.Shield>.18f)armed=true;
            if(s.Shield>.025f)lowSince=null;
            if(armed&&old.Shield>.025f&&s.Shield<=.025f)lowSince=t;
            // The gauge may fall before the power flags. With no power message
            // a hit or damage is needed to distinguish shutdown from depletion.
            if(lowSince is double since&&(damage||s.Power.HasValue&&t-since>=.8)){
                result=Event.Shields;armed=false;lowSince=null;lostAt=t;
            }else if(lostAt is double down&&s.Shield>=.25f&&t-down>=3.5){
                result=Event.Restored;lostAt=null;
            }
        }
        for(int i=0;i<lamps.Length;i++){
            var group=(SystemGroup)(1<<i);
            bool eligible=stable&&(group switch{
                SystemGroup.Weapons=>alerts.Weapons&&s.Power?.Weapons==true&&s.Operator is 3 or 4 or 5&&
                    s.Armistice!=true&&t>=weaponUntil,
                SystemGroup.Shields=>shields&&s.Shield is not <=.025f,
                SystemGroup.Thrusters=>s.Power?.Engines!=false,
                SystemGroup.Cooling=>s.Power?.Cooling!=false,
                SystemGroup.Radar=>s.Power?.Radar!=false,
                SystemGroup.Drive=>s.Jump.State!=DriveState.Off,
                _=>true
            });
            // Losing every ready gun can itself be a failure. Check the weapon
            // power request, mode and hit/health evidence instead of requiring a ready gun.
            bool evidence=group!=SystemGroup.Weapons||t<=impactUntil||
                damage&&(s.ArmedPreset||s.PoweredGuns>0&&s.PoweredGuns<s.Guns);
            if(lamps[i].Check(s,group,t,eligible,evidence,!result.HasValue&&t>=nextReport)){
                Warning=names[i];nextReport=t+4.5;result=Event.SystemFault;
            }
        }
        return result;
    }
}
