using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Pocket;

// Persisted IDs. Append new entries without renumbering existing rewards.
enum Accessory { None=0, Cap=1, Cat=2, Beanie=3, Puppy=4, Bunny=5, Western=6, Captain=7, Crown=8 }
enum BondStage { Shy, Warming, AtEase, Inseparable }

sealed record Reward(Accessory Id,string Name,int Minutes,BondStage Bond,int Pats=0,int Snacks=0) {
    public static readonly Reward[] All={
        new(Accessory.Cap,"Deck cap",10,BondStage.Shy),
        new(Accessory.Cat,"Cat ears",30,BondStage.Warming),
        new(Accessory.Beanie,"Beanie",60,BondStage.Shy,Snacks:3),
        new(Accessory.Puppy,"Puppy ears",120,BondStage.Warming,Pats:6),
        new(Accessory.Bunny,"Bunny ears",240,BondStage.AtEase),
        new(Accessory.Western,"Cowboy hat",360,BondStage.AtEase),
        new(Accessory.Captain,"Flight cap",720,BondStage.Inseparable),
        new(Accessory.Crown,"Little crown",1440,BondStage.Inseparable,Pats:12,Snacks:6)
    };
    public int Bit=>1<<((int)Id-1);
    public bool Ready(Mind m)=>m.CompanySeconds>=Minutes*60&&m.Stage>=Bond&&m.Pets>=Pats&&m.Meals>=Snacks;
    public string Requirements(Mind m){
        var needs=new List<string>();
        if(m.CompanySeconds<Minutes*60){
            int left=(int)Math.Ceiling((Minutes*60-m.CompanySeconds)/60);
            var time=left<60?left+"m":left/60+"h"+(left%60>0?" "+left%60+"m":"");
            needs.Add(time+" more together");
        }
        if(m.Stage<Bond)needs.Add("Reach "+Mind.Label(Bond));
        if(m.Pets<Pats)needs.Add((Pats-m.Pets)+(Pats-m.Pets==1?" more pat":" more pats"));
        if(m.Meals<Snacks)needs.Add((Snacks-m.Meals)+(Snacks-m.Meals==1?" more snack":" more snacks"));
        return string.Join("   ·   ",needs);
    }
    public static string Title(Accessory item)=>All.FirstOrDefault(x=>x.Id==item)?.Name??"None";
}

sealed partial class Mind {
    public int EarnedAccessories {get;set;}
    public Accessory Worn {get;set;}
    public double DesktopSeconds {get;set;}
    [JsonIgnore] public double CompanySeconds=>Together+DesktopSeconds;
    [JsonIgnore] public BondStage Stage=>Shy?BondStage.Shy:Trust<.48?BondStage.Warming:Close?BondStage.Inseparable:BondStage.AtEase;
    public static string Label(BondStage stage)=>stage switch{
        BondStage.Warming=>"Warming up",BondStage.AtEase=>"At ease",BondStage.Inseparable=>"Inseparable",_=>"Shy"
    };
    public bool Owns(Accessory id)=>id==Accessory.None||Array.Exists(Reward.All,item=>item.Id==id&&(EarnedAccessories&item.Bit)!=0);
    public int EarnRewards(){
        int before=EarnedAccessories;
        foreach(var item in Reward.All)
            if((before&item.Bit)==0&&item.Ready(this))EarnedAccessories|=item.Bit;
        return EarnedAccessories&~before;
    }
    public void RestoreAccessories(){
        DesktopSeconds=Math.Clamp(DesktopSeconds,0,1e10);
        EarnedAccessories=EarnedAccessories<0?0:EarnedAccessories&Reward.All.Aggregate(0,(mask,item)=>mask|item.Bit);
        EarnRewards(); // Credit time, care and trust in older saves without changing the equipped item.
        if(!Owns(Worn))Worn=Accessory.None;
    }
}
