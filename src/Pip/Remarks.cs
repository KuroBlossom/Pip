using System;
using System.Collections.Generic;
using System.Linq;

namespace Pocket;

// Short, factual callouts for pilots who prefer fewer words.
static class Brief {
    public static string? Line(Event e)=>e switch{
        Event.Shields=>"Shields down",Event.Restored=>"Shields recovering",Event.Danger=>"Low oxygen",
        Event.Missile=>"Incoming missile",Event.Hit=>"Taking fire",Event.Barrage=>"Sustained fire",
        Event.Health=>"Low health",Event.Critical=>"Ship health critical",Event.LowFuel=>"Low fuel",
        Event.Hungry=>"Low nutrition",Event.Thirsty=>"Low hydration",Event.Tipsy=>"Intoxicated",
        Event.Crime=>"CrimeStat increased",Event.Strain=>"High G-force",Event.Low=>"Low and fast",
        Event.Doors=>"Door open",Event.Close=>"Proximity alert",Event.Boost=>"Boost low",
        Event.Flares=>"Countermeasures low",Event.Extreme=>"Extreme temperature",Event.Unsafe=>"Leaving armistice",
        Event.Deadline=>"Contract expiring",Event.Stall=>"Stall warning",Event.Air=>"Unsafe atmosphere",
        Event.Rads=>"Radiation detected",Event.SystemFault=>"System warning",Event.Down=>"Incapacitated",
        Event.Lost=>"{name} lost",Event.Safe=>"Respawned",Event.Final=>"Almost there",Event.Near=>"Approaching",
        Event.Aligned=>"Quantum drive ready",Event.Drop=>"Quantum ended",Event.Approach=>"Gear down",
        Event.Refill=>"Fuel rising",Event.Repair=>"Ship health rising",Event.Zone=>"Armistice zone",
        Event.Tracking=>"Tracking mission",Event.TaskChanged=>"Objective updated",Event.Objective=>"Objective complete",Event.Pulse=>"Elevated pulse",Event.CheckIn=>"Right here, {name}.",
        _=>null
    };
}

sealed class Remarks {
    static readonly string[][] voices={
        new[]{
            "I’ve filed a request for a cup holder.","I’m on my third imaginary coffee.",
            "My copilot license is a drawing of me.","I checked. I still don’t have knees.",
            "I’m keeping a very close eye on this corner.","No crumbs in the cockpit. That was the deal.",
            "I’d salute, but you know. Arms.","I can blink in Morse. Mostly by accident.",
            "I’ve named the specks on the canopy.","I was promised a dental plan.",
            "I saved you a seat. You’re in it.","I have a very convincing serious face."
        },
        new[]{
            "I like knowing you’re in the pilot’s seat.","You can take a breather. I’m here.",
            "When did we last stretch?","Remember to bring water for the way back.",
            "Take your time. I’m good here.","Have you got everything you need?",
            "You’ve been quiet. Hope you’re okay.","A quiet minute together is nice.",
            "Let’s leave a little room for the trip home.","I’m glad you brought me along.",
            "If you need a break, I’ll keep your seat warm.","I’ve got your back. And this corner."
        },
        new[]{
            "Think they make a single-seater my size?","Pick a moon. Any moon.",
            "I bet I could hold a grin through a barrel roll.","I’m calling dibs on the next adventure.",
            "One day I’m getting my own flight suit.","Think they make helmets in my size?",
            "I’d race you to the other side of the screen.","I’d love a better view. How big can a canopy get?",
            "There’s got to be a faster way to make coffee.","We should name our best turn.",
            "I vote for a scenic detour.","I like the bit right before takeoff."
        },
        new[]{
            "Which star would you put in your pocket?","I wonder what home looks like from here.",
            "Sometimes I give the distant lights names.","What color do you think a comet dreams in?",
            "I’d like to watch two sunsets in one day.","I’m saving this view for later.",
            "Do you think moons ever get seasick?","The quiet bits are my favorite.",
            "I’d love a window facing the whole sky.","If I could whistle, I’d have a tune for this.",
            "I’m collecting imaginary postcards.","Somewhere out there, it’s breakfast."
        },
        new[]{
            "Hey, we make a pretty good crew.","I’m going to grin the whole way there.",
            "You’re my favorite person to get lost with.","I’ve been practicing my happy face.",
            "Want to see how long I can go without blinking?","I’m glad it’s you at the controls.",
            "I saved my best smile for this trip.","I’m happy just tagging along.",
            "One seat for you, one corner for me!","I bet I can make you laugh.",
            "I’d high-five you if I could.","Whatever’s next, count me in!"
        }
    };
#if TESTING
    public static IEnumerable<string> Stock()=>voices.SelectMany(v=>v);
#endif
    readonly Queue<string> bag=new();
    string? last;
    Mind? pilot;
    Voice voice;
    string[]? custom;
    public string Pick(Mind m){
        if(m!=pilot||m.Voice!=voice||custom!=m.Sayings){
            pilot=m;voice=m.Voice;custom=m.Sayings;bag.Clear();
        }
        if(bag.Count==0){
            var options=voices[(int)voice].Concat(m.Sayings).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Random.Shared.Shuffle(options);
            if(options[0]==last)(options[0],options[1])=(options[1],options[0]);
            foreach(var line in options)bag.Enqueue(line);
        }
        last=bag.Dequeue();
        return m.Address(last);
    }
    public static double Delay(Frequency rate){
        var (low,high)=rate switch{
            Frequency.Rare=>(360,600),Frequency.Regular=>(180,300),Frequency.Often=>(75,145),_=>(0,0)
        };
        return high==0?double.PositiveInfinity:low+Random.Shared.NextDouble()*(high-low);
    }
}
