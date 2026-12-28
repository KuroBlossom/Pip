using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using static System.Math;
namespace Pocket;

enum Activity { Quiet, Flight, Cargo, Mining, Eva, OnFoot, Combat, Quantum }
sealed partial class Mind {
    // Long-term sensitivity changes slowly. A bad mood is temporary, even across restarts.
    public double Sensitivity {get;set;}=.4;
    public double Frustration {get;set;}
    [JsonIgnore] public bool Annoyed=>Frustration>=1.34;
    [JsonIgnore] public bool Furious=>Frustration>=2.26;
    public void Cool(double seconds){
        Frustration=Max(0,Frustration-Max(0,seconds)/(1480+700*Sensitivity));
    }
    public void Settle(bool food){
        Frustration=Max(0,Frustration-(food?.69:.45)*(.8+.55*Trust));
    }
    public long LastSeen {get;set;}
    public long LastPet {get;set;}
    public long LastMeal {get;set;}
    public int Pets {get;set;}
    public int Meals {get;set;}
    public int BestStreak {get;set;}
    public int Steps {get;set;}
    public double Together {get;set;}
    public double[] Habits {get;set;}=new double[8];
    // Recency-weighted successes and hard touchdowns, learned separately for hauling.
    public double[] Touchdowns {get;set;}=new double[4];
    [JsonIgnore] public bool Shy=>Trust<.27;
    [JsonIgnore] public bool Close=>Trust>=.68;
    [JsonIgnore] public string Bond=>Label(Stage);
    public void Sanitize(){
        if(Habits?.Length!=8||!Array.TrueForAll(Habits,n=>n>=0&&n<=1e9))Habits=new double[8];
        if(Touchdowns?.Length!=4||!Array.TrueForAll(Touchdowns,n=>n>=0&&n<=100))Touchdowns=new double[4];
        Sensitivity=Clamp(Sensitivity,0,1);Frustration=Clamp(Frustration,0,3.25);
        BestStreak=Clamp(Max(SmoothStreak,BestStreak),0,99999);
        Together=Clamp(Together,0,1e10);Steps=Clamp(Steps,0,9999999);
        Meals=Clamp(Meals,0,9999999);Pets=Clamp(Pets,0,9999999);
        RestoreAccessories();
    }
    public void BondBy(double amount)=>Trust=Min(1,Trust+(1-Trust)*amount*(.92+.16*Spunk));
    public void SpendTime(Activity activity,double elapsed){
        Together=Min(1e10,Together+elapsed);
        // An exponential moving histogram spanning several hours of actual game time.
        double discount=Exp(-elapsed/14400);
        for(int i=0;i<Habits.Length;i++)Habits[i]*=discount;
        Habits[(int)activity]+=elapsed;
        // Calm stretches ease the effect of a scare. Trust never decays offline.
        if(activity!=Activity.Combat)Nerve+=(.4+.28*Spunk-Nerve)*(1-Exp(-elapsed/3600));
        BondBy(elapsed/22000);
    }
    public Activity Usual(){
        int top=0;
        for(int i=1;i<Habits.Length;i++)if(Habits[i]>Habits[top])top=i;
        return Habits[top]>=300?(Activity)top:Activity.Quiet;
    }
    public void LearnLanding(bool cargo,bool gentle){
        int i=cargo?2:0;
        Touchdowns[i]*=.86;Touchdowns[i+1]*=.86;
        Touchdowns[gentle?i:i+1]++;
        Sensitivity+=(gentle?-Sensitivity*.12:(1-Sensitivity)*.16);
        if(gentle)Frustration=Max(0,Frustration-1.38-Trust*.4);
        else Frustration=Min(3.25,Frustration+.84+.16*Spunk+.13*Sensitivity+.065*(1-Energy));
    }
    public double LandingConfidence(bool cargo){
        int i=cargo?2:0;
        return (Landing*2+Touchdowns[i])/(2+Touchdowns[i]+Touchdowns[i+1]);
    }
    public const int PatCooldown=60,SnackCooldown=180;
    public int PatWait(long now)=>LastPet<=0||now-LastPet>=PatCooldown?0:
        (int)Math.Clamp(PatCooldown-(now-LastPet),1,PatCooldown);
    public bool Care(bool food,long stamp){
        long last=food?LastMeal:LastPet;
        if(stamp<=0||last>0&&stamp-last<(food?SnackCooldown:PatCooldown))return false;
        if(food){LastMeal=stamp;Meals=Min(9999999,Meals+1);Energy=Min(1,Energy+.42);}
        else{LastPet=stamp;Pets=Min(9999999,Pets+1);}
        BondBy(food?.029:.017);return true;
    }
}

// This object only lives for one session. No contract strings, locations or events
// are serialized. Recent experiences influence both choices and follow-up reactions.
sealed class WorkingMemory {
    readonly Queue<(Event kind,double at)> moments=new();
    double dangerUntil,combatUntil;
    public Activity Activity {get;private set;}
    public bool Cargo {get;private set;}
    public bool InJump {get;private set;}
    public FreightTask Freight {get;private set;}
    public double ConnectedUntil {get;private set;}=-1;
    public int Count=>moments.Count;
    public void Clear(){
        moments.Clear();ConnectedUntil=-1;dangerUntil=combatUntil=0;
        Cargo=InJump=false;Freight=FreightTask.Unknown;Activity=Activity.Quiet;
    }
    public bool Tense(double now)=>now<dangerUntil;
    public void Observe(Impression? s,MissionView? mission,Route? route,double now){
        ConnectedUntil=now+2.5;
        Cargo=mission?.Cargo==true;
        Freight=mission?.Freight??FreightTask.Unknown;
        InJump=route is {Aligning:false};
        if(s?.Shooting==true&&s?.Mode!=7)combatUntil=now+10;
        Activity=now<combatUntil?Activity.Combat:s?.Mode==7?Activity.Mining:
            s?.Weightless==true?Activity.Eva:Cargo?Activity.Cargo:InJump?Activity.Quantum:
            s?.Flying==true?Activity.Flight:s?.Walking==true?Activity.OnFoot:Activity.Quiet;
    }
    public void Prune(double now){
        while(moments.TryPeek(out var first)&&now-first.at>240)moments.Dequeue();
        if(ConnectedUntil>=0&&now>ConnectedUntil)Clear();
    }
    public bool Recent(Event e,double now,double seconds=90){
        foreach(var item in moments)if(item.kind==e&&now-item.at<=seconds)return true;
        return false;
    }
    public void Remember(Event e,double now){
        if(e is Event.Hit or Event.Missile or Event.Barrage or Event.Shields){
            combatUntil=now+15;Activity=Activity.Combat;
        }
        if(Dialogue.Priority(e)>=3||e==Event.Bump)dangerUntil=now+18;
        if(e is Event.Safe or Event.Recovered or Event.Healed or Event.Restored)dangerUntil=now;
        if(e is Event.CheckIn or Event.Wake or Event.Hello)return;
        if(e is Event.Pat or Event.Snack&&Recent(e,now,8))return;
        if(moments.Count==16)moments.Dequeue();
        moments.Enqueue((e,now));
    }
    public string Context()=>Activity switch{
        Activity.Cargo=>InJump?"Hauling contract in quantum":Freight==FreightTask.Collect?"Cargo pickup":Freight==FreightTask.Deliver?"Cargo drop-off":"Hauling contract",
        Activity.Mining=>"Mining mode",Activity.Eva=>"EVA",Activity.Flight=>"In flight",
        Activity.Combat=>"Recent combat",Activity.Quantum=>"In quantum",Activity.OnFoot=>"On foot",_=>"Quiet"
    };
}
