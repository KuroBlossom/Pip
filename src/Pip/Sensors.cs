using System;
using static System.Math;
namespace Pocket;


partial struct Sample {
    void ReadEquipment(Proto packet){
        if(packet.Child(7,out var ffb)){Shaker=ffb.Real(5);Gunfire=ffb.Real(4);}
        if(!packet.Child(4,out var weapons))return;
        Preset=(int)weapons.UInt(2);
        while(weapons.Next()){
            if(weapons.Wire!=2)continue;
            if(weapons.Field==4){
                var gun=new Proto(weapons.Bytes);
                Guns++;if(gun.UInt(2)!=0)PoweredGuns++;
                ArmedPreset|=gun.UInt(2)!=0&&gun.UInt(3)!=0&&gun.UInt(4)!=0;
                continue;
            }
            if(weapons.Field!=5)continue;
            var pod=new Proto(weapons.Bytes);
            int count=(int)Min(1000000UL,pod.UInt(2));
            if(pod.UInt(1)==1)Decoys=(Decoys??0)+count;
            if(pod.UInt(1)==2)Noise=(Noise??0)+count;
        }
    }
    void ReadShip(Proto state){
        Craft=HudText.Clean(state.Text(1));
        if(state.Child(6,out var door)&&door.UInt(1) is 1 or 2)DoorsOpen=door.UInt(1)==1;
        if(state.Child(9,out var power))Power=ShipPower.Read(power);
        if(state.Child(7,out var warnings)){
            Proximity=warnings.UInt(8) is >=3 and <=6;
            for(int field=1;field<=7;field++){
                var group=(SystemGroup)(1<<(field-1));
                switch(warnings.UInt(field)){
                    case 1:Normal|=group;break;
                    case 2:Offline|=group;break;
                    case 3:case 4:Minor|=group;break;
                    case 5:case 6:Major|=group;break;
                }
            }
        }
        if(!state.Child(8,out var flight))return;
        if(flight.Child(2,out var set)&&set.Child(1,out var coupled)&&coupled.UInt(1)==1)Coupled=coupled.UInt(2)!=0;
        if(flight.Child(2,out var prefs)&&prefs.Child(16,out var wind)&&wind.UInt(1)!=0)
            WindCompensation=wind.UInt(2)!=0;
        if(flight.Child(3,out var inst)&&inst.Child(5,out var boost)){
            BoostCritical=boost.UInt(3)!=0;Boost=boost.Real(2);
        }
    }
    void ReadSuit(Proto player){
        if(player.Child(3,out var env)){
            Temperature=env.Scalar(1);Radiation=env.Real(2);Breathable=env.UInt(3)!=0;
        }
        if(player.Child(1,out var vitals)){
            Pulse=vitals.Scalar(7);Pressure=vitals.Scalar(9);
            if(vitals.Child(5,out var core))BodyC=core.Scalar(1);
        }
        if(!player.Child(2,out var a))return;
        Movement=(int)a.UInt(1);
        Operator=(int)a.UInt(5);
        Tracked=a.Child(7,out var job);
        if(Tracked&&job.Child(2,out var details)){
            string title=HudText.Clean(details.Text(2,1024));
            string objective=details.Child(4,out var task)?HudText.Clean(task.Text(1,2048)):"";
            string key=details.Text(1);
            Job=new Contract(key.Length>0?key:title,(int)details.UInt(5),(int)details.UInt(6),(long)details.UInt(7),title,objective);
        }
    }
}

sealed partial class Reactions {
    readonly Navigator nav=new();
    public Route? Panel=>nav.Panel;
    public Impression? Senses {get;private set;}
    public bool Started {get;private set;}
    public string? Detail {get;private set;}
    readonly MissionTracker tracker=new();
    public MissionView? Mission=>tracker.View;
    double combatUntil;
    readonly ShipMonitor systems;
    public Reactions(ShipAlerts? settings=null){systems=new ShipMonitor(settings??new());}
    Event? Observe(Sample s,Sample? prev,double t,Event? main,Event? system){
        var mission=tracker.Read(s);
        if(s.Missile||s.Hit||main==Event.Shields)combatUntil=t+12;
        if(s.Life!=null)return null;
        if(prev is not Sample o)return mission;
        if(system==Event.SystemFault)return system;
        if(o.Landed&&!s.Landed&&s.HasFlight&&o.HasFlight&&s.DoorsOpen==true&&Ready(Event.Doors,40,t))return Event.Doors;
        if(s.HasFlight&&!s.Landed&&!s.Quantum){
            if(s.Shaker>.35&&o.Shaker<=.35&&Ready(Event.Stall,25,t))return Event.Stall;
            if(s.Proximity&&!o.Proximity&&!s.GearDown&&s.Speed>25&&Ready(Event.Close,15,t))return Event.Close;
            if(systems.ControlsStable&&o.BoostCritical==false&&s.BoostCritical==true&&Ready(Event.Boost,35,t))return Event.Boost;
        }
        if(systems.PodsStable&&(o.Decoys>3&&s.Decoys<=3||o.Decoys>0&&s.Decoys==0||o.Noise>1&&s.Noise<=1||o.Noise>0&&s.Noise==0)&&Ready(Event.Flares,5,t))return Event.Flares;
        if(s.Movement is 1 or 2){
            if(o.Breathable==true&&s.Breathable==false&&Ready(Event.Air,45,t))return Event.Air;
            if(o.Radiation==0&&s.Radiation>0&&Ready(Event.Rads,90,t))return Event.Rads;
            if((o.Temperature> -40&&s.Temperature<= -40||o.Temperature<60&&s.Temperature>=60)&&Ready(Event.Extreme,120,t))return Event.Extreme;
        }
        if(o.Armistice==true&&s.Armistice==false&&s.HasLocation&&o.HasLocation&&Ready(Event.Unsafe,40,t))return Event.Unsafe;
        if(mission==Event.Deadline)return mission;
        if(system==Event.Restored&&Ready(Event.Restored,20,t))return system;
        if(t<combatUntil||main.HasValue||s.Quantum)return null;
        if(mission!=null&&Ready(mission.Value,8,t))return mission;
        if(o.Movement is 1 or 3&&s.Movement==2&&Ready(Event.Eva,60,t))return Event.Eva;
        if(o.HasPilot&&!o.HasFlight&&o.Movement!=3&&s.HasFlight&&s.Craft?.Length>0&&Ready(Event.Board,55,t))return Event.Board;
        if(o.Movement==2&&s.Movement==1&&Ready(Event.Gravity,60,t))return Event.Gravity;
        if(o.Armistice==false&&s.Armistice==true&&s.HasLocation&&o.HasLocation&&Ready(Event.Zone,60,t))return Event.Zone;
        if(o.Operator!=7&&s.Operator==7&&Ready(Event.Mining,90,t))return Event.Mining;
        if(systems.ControlsStable&&o.Coupled==true&&s.Coupled==false&&Ready(Event.Drift,70,t))return Event.Drift;
        if(o.Pulse<145&&s.Pulse>=145&&Ready(Event.Pulse,100,t))return Event.Pulse;
        if(o.Health<.7&&s.Health>=.7&&Ready(Event.Healed,55,t))return Event.Healed;
        if(o.Thirst<.35&&s.Thirst>=.35&&Ready(Event.Drink,100,t))return Event.Drink;
        if(o.Hunger<.35&&s.Hunger>=.35&&Ready(Event.Eat,100,t))return Event.Eat;
        return null;
    }
    public Event? Read(Sample s,double time){
        if(previous is Sample same&&same.Sequence==s.Sequence)return null;
        var prior=previous;
        Started=s.Quantum&&prior?.Quantum==false;
        var system=systems.Read(s,prior,time);
        var main=ReadCore(s,time,system==Event.Shields);
        var navCue=nav.Read(s.Life is Event.Down or Event.Lost?default:s.Jump,time);
        var extra=Observe(s,prior,time,main,system);
        Senses=s.HasPilot?Impression.Read(s,prior,tracker.Current):null;
        if(navCue!=null&&(main==null||Dialogue.Priority(main.Value)<3))main=navCue;
        if(extra.HasValue&&(main==null||Dialogue.Priority(extra.Value)>Dialogue.Priority(main.Value)))main=extra;
        Detail=main switch{
            Event.Drop=>nav.Summary,
            Event.Objective or Event.Deadline=>tracker.Info,
            Event.Flares=>"DECOYS   "+(s.Decoys?.ToString()??"N/A")+"      NOISE   "+(s.Noise?.ToString()??"N/A"),
            Event.Missile when s.Decoys.HasValue=>"DECOYS   "+s.Decoys,
            Event.Boost=>"BOOST   "+HudText.Percent(s.Boost),
            Event.SystemFault=>systems.Warning+"   /   MAJOR WARNING",
            Event.Board=>s.Craft,
            Event.Pulse=>Round(s.Pulse??0)+" BPM",
            Event.Extreme or Event.Air when s.Temperature.HasValue=>"OUTSIDE   "+Round(s.Temperature.Value)+" °C",
            Event.Strain=>Round(Abs(s.G??0),1)+" G",
            Event.Low=>Round(s.Altitude)+" m AGL     "+Round(s.Speed)+" m/s",
            Event.Crime=>"CRIMESTAT   "+s.Crime,
            Event.Restored or Event.Shields=>"SHIELDS   "+HudText.Percent(s.Shield),
            Event.Repair or Event.Critical=>"SHIP   "+HudText.Percent(s.Ship),
            Event.LowFuel or Event.Refill=>"H₂   "+HudText.Percent(s.Hydrogen)+"     QUANTUM   "+HudText.Percent(s.QuantumFuel),
            Event.Hungry or Event.Eat=>"NUTRITION   "+HudText.Percent(s.Hunger),
            Event.Thirsty or Event.Drink=>"HYDRATION   "+HudText.Percent(s.Thirst),
            Event.Danger=>"OXYGEN   "+HudText.Percent(s.Oxygen),
            Event.Healed or Event.Health=>"HEALTH   "+HudText.Percent(s.Health),
            Event.Hit or Event.Barrage when s.Shield.HasValue=>"SHIELDS   "+HudText.Percent(s.Shield),
            _=>null
        };
        return main;
    }
}
