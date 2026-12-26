#if TESTING
using System;
using System.Text.Json;
namespace Pocket;

static class ShipChecks {
    public static void Check(){
        var power=new ShipPower(true,true,true,true,true,true,true);
        var on=new Sample{HasPilot=true,HasFlight=true,Normal=SystemGroup.All,Shield=.9f,Ship=.9f,Master=2,Operator=3,ArmedPreset=true,Power=power,Craft="test"};
        var empty=on with{Shield=0,Major=SystemGroup.Shields};
        var off=empty with{Power=new ShipPower(),Offline=SystemGroup.Power,Major=SystemGroup.Weapons,ArmedPreset=false};
        var prefs=new ShipAlerts();
        var react=new Reactions(prefs);
        ulong n=0;
        void Step(double t,Sample s,Event? expected=null){
            var got=react.Read(s with{Sequence=++n},t);
            if(got!=expected)throw new Exception("Ship step "+n+" at "+t+", expected "+(expected?.ToString()??"quiet")+", got "+(got?.ToString()??"quiet"));
        }
        void Begin(){react=new Reactions(prefs);Step(0,on);}
        // Gauge first, power flags later, then a slow startup with a stale alarm.
        Begin();Step(4,empty);Step(4.3,off);Step(7,off);
        var boot=empty with{Major=SystemGroup.Power|SystemGroup.Weapons|SystemGroup.Shields,Spooling=true};
        Step(8,boot);Step(10,boot with{Spooling=false});Step(16,boot with{Spooling=false});Step(18,on);
        Step(20,on with{Major=SystemGroup.Weapons});Step(25,on with{Major=SystemGroup.Weapons});Step(27,on);
        // Stowing in flight, changing preset, operator mode, shield switch, NAV and landed.
        foreach(var changed in new[]{
            on with{Operator=2},on with{ArmedPreset=false},on with{Power=power with{Weapons=false}},
            on with{Armistice=true}
        }){
            Begin();Step(5,on with{Hit=true},Event.Hit);
            Step(5.1,changed with{Major=SystemGroup.Weapons});Step(6.8,changed with{Major=SystemGroup.Weapons});Step(10,on);
        }
        foreach(var changed in new[]{
            empty with{Power=power with{Emitters=false}},empty with{Power=power with{Generators=false}},
            empty with{Power=power with{Reactor=false}},empty with{Offline=SystemGroup.Shields},empty with{Power=null},
            empty with{Nav=true},empty with{Spooling=true},empty with{Operator=1},empty with{Craft="new"}
        }){
            Begin();Step(4,changed);Step(8,changed);Step(11,on);Step(15,on);
        }
        react=new Reactions(prefs);
        Step(0,on with{Landed=true});Step(4,empty with{Landed=true});Step(7,off with{Landed=true});Step(12,on with{Landed=true});
        // Re-arm only after a healthy reading, never on ordinary startup.
        Begin();Step(1,off);Step(6,on);Step(10,on);Step(12,empty);Step(13,empty,Event.Shields);
        Step(15,empty);Step(18,on,Event.Restored);Step(20,on);
        Begin();Step(1,empty with{Hit=true},Event.Shields);Step(3,off);Step(5,on);Step(11,on);
        Begin();Step(4,empty);Step(4.3,on);Step(8,on);
        Begin();Step(5,on with{Major=SystemGroup.Power});Step(6.3,on with{Major=SystemGroup.Power},Event.SystemFault);
        Step(23,on with{Major=SystemGroup.Power});
        Begin();Step(5,on with{Major=SystemGroup.Power});Step(5.2,off);Step(9,off);
        // Same warning can still fire with a new damage event and stable active guns.
        var broken=on with{Major=SystemGroup.Weapons,Ship=.85f};
        Begin();Step(5,broken);Step(6.3,broken,Event.SystemFault);
        if(react.Detail!="WEAPONS   /   MAJOR WARNING")throw new Exception("Weapon label");
        Step(8,broken);Step(27,broken);
        Begin();Step(5,broken);Step(5.6,on with{Ship=.85f});Step(7,on with{Ship=.85f});
        // Guns can all fail at once with the weapon switch still on.
        Begin();var disabled=broken with{ArmedPreset=false,Guns=2,PoweredGuns=0};
        Step(5,disabled);Step(6.4,disabled,Event.SystemFault);
        Begin();Step(5,on with{Hit=true,ArmedPreset=false,Major=SystemGroup.Weapons},Event.Hit);
        Step(6.4,on with{ArmedPreset=false,Major=SystemGroup.Weapons},Event.SystemFault);
        // Stow or a preset change without damage must stay silent.
        Begin();Step(1,on with{ArmedPreset=false,Major=SystemGroup.Weapons});
        Step(6,on with{ArmedPreset=false,Major=SystemGroup.Weapons});
        Begin();Step(1,disabled with{Preset=1});Step(6,disabled with{Preset=1});
        // Thruster warning starts before spool, stays through a jump, clears then
        // reappears on exit. No delayed false alarm even after the grace period.
        var thr=on with{Major=SystemGroup.Thrusters};
        var spool=thr with{Jump=new Drive(DriveState.Aligning,.3f,.1f,"Test",null,null)};
        var jumping=on with{Quantum=true,Jump=new Drive(DriveState.Traveling,1,1,"Test",90,1e9)};
        var cool=thr with{Jump=new Drive(DriveState.Cooldown,0,0,"",null,null)};
        Begin();Step(5,thr);Step(6.7,spool);Step(10,spool);Step(11,jumping,Event.Jump);
        Step(15,jumping with{Major=SystemGroup.Thrusters});Step(19,cool,Event.Drop);
        Step(24,cool);Step(27,on);Step(29,thr);Step(38,thr);Step(60,thr);
        Step(61,on);Step(63,thr);Step(65.1,thr,Event.SystemFault);
        if(react.Detail!="THRUSTERS   /   MAJOR WARNING")throw new Exception("Thruster label");
        Begin();Step(1,spool);Step(3,spool with{Missile=true},Event.Missile);
        Step(5,spool with{Hit=true},Event.Hit);
        // A switch stays quiet even when its major lamp lags the power toggle.
        foreach(var group in new[]{SystemGroup.Thrusters,SystemGroup.Cooling,SystemGroup.Radar,SystemGroup.Drive}){
            var toggle=on with{Major=group,Offline=group};
            Begin();Step(5,toggle);Step(8,toggle);Step(10,on with{Major=group});Step(15,on with{Major=group});
            Step(16,on);Step(18,on with{Major=group});Step(20.2,on with{Major=group},Event.SystemFault);
        }
        Begin();Step(5,on with{Major=SystemGroup.Cooling,Power=power with{Cooling=false}});
        Step(8,on with{Major=SystemGroup.Cooling,Power=power with{Cooling=false}});
        Begin();Step(5,empty with{Hit=true},Event.Shields);prefs.Shields=false;Step(10,on);
        Step(12,empty with{Hit=true},Event.Hit);Step(14,empty);Step(18,on);
        Begin();Step(5,broken);prefs.Weapons=false;Step(7,broken);
        Step(10,broken with{Missile=true},Event.Missile);
        var p=new Profile();p.Current.Alerts=prefs;
        var copy=Profile.Parse(JsonSerializer.Serialize(p));
        if(copy.Current.Alerts.Weapons||copy.Current.Alerts.Shields)
            throw new Exception("Pilot alert settings");
    }
}
#endif
