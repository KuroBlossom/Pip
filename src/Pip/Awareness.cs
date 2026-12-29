using System;
using static System.Math;
namespace Pocket;

// Only the current, short-lived impression crosses to the UI thread.
readonly record struct Impression(double Turn,double Rise,bool Weightless,bool Shooting,
    float? Oxygen,float? Health,float? Thirst,float? Hunger,float? Fuel,float? QuantumFuel,
    bool? Armistice,int? Mode,bool Landed,bool Flying,bool Decoupled,int Objectives,int Total,int? Minutes,bool Walking=false,
    float? Heading=null){
    public static Impression Read(Sample s,Sample? old,Contract? contract){
        var air=s.HasFlight&&!s.Landed&&!s.Quantum;
        double turn=0;
        if(air&&s.Heading is float heading&&old?.Heading is float prior&&old.Value.HasFlight){
            double dt=(s.GameTime-old.Value.GameTime)*.001;
            if(dt>.006&&dt<.45)turn=Clamp(IEEERemainder(heading-prior,360)/(dt*100),-1,1);
        }
        int? minutes=null;
        if(s.GameTime>0&&contract is Contract c&&c.Ends>s.GameTime&&c.Ends-s.GameTime<=86400000)
            minutes=(int)Ceiling((c.Ends-s.GameTime)/60000d);
        return new(turn,air?Clamp((s.Vertical??0)/90d,-1,1):0,s.Movement==2,s.Gunfire>.08,
            s.Oxygen,s.Health,s.Thirst,s.Hunger,s.Hydrogen,s.QuantumFuel,s.HasLocation?s.Armistice:null,
            s.Operator,s.Landed,air,s.Coupled==false,contract?.Done??0,contract?.Total??0,minutes,s.Movement==1,
            s.HasPilot&&s.Movement is not (1 or 2)&&s.CrewRole is not >1?s.Heading:null);
    }
    public (string line,string? value)? Thought(Voice voice,int visit){
        if(Oxygen<.75)return ("I’m watching your oxygen.","OXYGEN   "+HudText.Percent(Oxygen));
        if(Health<.5)return ("I’d feel better if you got patched up.","HEALTH   "+HudText.Percent(Health));
        if(Minutes is >=1 and <=10)return ("I’ve got one eye on the contract clock.",Minutes+" MIN OR LESS");
        if(Fuel<.2||QuantumFuel<.2)return ("Can we stop for fuel soon?","H₂   "+HudText.Percent(Fuel)+"     QUANTUM   "+HudText.Percent(QuantumFuel));
        if(Thirst<.28||Hunger<.28)return ("I vote we take a snack break.","WATER   "+HudText.Percent(Thirst)+"     FOOD   "+HudText.Percent(Hunger));
        if(visit%2==1)return null;
        if(Total>0&&Objectives<Total&&visit%4==0)return ("I’m keeping score for us.",$"OBJECTIVES   {Objectives} of {Total}");
        if(Weightless)return (voice==Voice.Deadpan?"I’m trying not to drift off.":"I could float here for hours.",null);
        if(Mode==7)return ("Do you think there’s anything good in there?",null);
        if(Decoupled&&Flying)return ("That drift takes a little getting used to.",null);
        if(Landed)return (voice==Voice.Daredevil?"Ready to go back up?":"I like having a moment on the ground.",null);
        if(Armistice==true)return ("It’s nice to have a quiet minute here.",null);
        if(Flying)return (voice==Voice.Guardian?"I’ll keep an eye on the gauges.":"I still get the best view from here.",null);
        return null;
    }
}
sealed partial class Pet {
    Impression? senses;
    double sensedAt=-10,gunUntil,lastThought=-120;
    int thoughtIndex;
    void MoveWithShip(){
        var now=b.Now;
        if(now-sensedAt>2.5)senses=null;
        var s=senses.GetValueOrDefault();
        bool steady=art.Moving||b.Expression is Face.Sleep or Face.Flinch or Face.Alarm;
        double bank=steady?0:s.Turn*8+(s.Weightless?3*Sin(now*1.5):0);
        double heave=steady?0:s.Rise*6+(s.Weightless?4.2*Cos(now*1.5):0);
        if(!steady&&now<gunUntil){heave+=1.9*Sin(now*35);bank+=1.6*Cos(now*32);}
        art.Bank+=(bank-art.Bank)*.22;
        art.Heave+=(heave-art.Heave)*.24;
    }
}
