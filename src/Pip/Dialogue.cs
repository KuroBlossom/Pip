using System;
using System.Collections.Generic;
namespace Pocket;

// Voice-specific short lines. Index order matches Voice. Alternatives avoid
// repeating the same line on consecutive occurrences of the same cue.
static class Dialogue {
    static readonly Dictionary<Event,string> Script=new(){
        [Event.Aligned]="All lined up. Your move.|Spool and calibration ready.|Light it up!|There’s our little star.|Ready when you are!",
        [Event.Near]="I’d put the coffee down.|We’re almost out of quantum.|Last stretch, {name}.|The lights are getting closer.|Almost there!",
        [Event.Final]="Eyes up. Nearly there.|Almost there. Get ready.|Here comes the fun bit!|Look up. We’re close.|Almost there, {name}!",
        [Event.Drop]="And there’s the sky again.|Out of quantum. All yours.|And we’re out!|The stars are still again.|Back in normal space!",
        [Event.Restored]="Shields are back. I missed them.|Shields are charging again.|Our shields are back!|Our bubble’s back.|Shields coming back up!",
        [Event.Doors]="We’re flying with a door open.|Door open on takeoff. Check it.|Hey, we left a door open!|An open door. That’s a draft.|Door still open, {name}!",
        [Event.Stall]="Stick shaker. I’m shaking too.|Stall warning. Watch your speed.|Stick shaker!|I feel the stick shaking!|Stall warning, {name}!",
        [Event.Close]="Proximity alert. Too close.|Proximity alert. Check clearance.|Whoa! Close pass!|Something’s very close.|Proximity alert!",
        [Event.Boost]="Boost needs a breather.|Boost reserves critical.|We spent all our boost!|Even thrusters get tired.|Boost low. Let it recharge!",
        [Event.Flares]="Running low on countermeasures.|Check countermeasures. Running low.|Low on countermeasures!|Few countermeasures left.|Check your countermeasures!",
        [Event.Air]="No breathable air here.|Air isn’t breathable. Check your seal.|No air out here!|We can’t breathe this air.|Air unsafe. Check your helmet!",
        [Event.Rads]="Radiation. That’s a new glow.|Radiation detected. Check exposure.|Radiation! Watch your dose!|There’s radiation here.|Radiation detected!",
        [Event.Extreme]="That temperature’s a bit much.|Extreme temperature outside.|Temperature warning!|Feel that temperature change?|Check the outside temperature.",
        [Event.Unsafe]="Armistice ended. Lovely.|Leaving armistice. Stay sharp.|Out of armistice!|Past the edge of armistice.|Armistice ended. Eyes up!",
        [Event.Zone]="Armistice. I’ll unclench.|Inside an armistice zone.|Armistice zone. Easy now.|A little pocket of quiet.|We’re in armistice!",
        [Event.Eva]="Goodbye, floor.|EVA. I’ll watch your oxygen.|Free flight! No ship!|We’re floating with the stars.|Look at you fly!",
        [Event.Gravity]="There’s the floor.|Back on foot. Steady now.|Boots down!|I missed the sound of steps.|Back on your feet!",
        [Event.Board]="I call the little seat.|I’m aboard. Let’s check the ship.|Can I sit over here?|I like the view from here.|Reporting for copilot duty!",
        [Event.Mining]="Time to stare at rocks.|Mining mode. Nice and steady.|Let’s crack a rock!|Wonder what’s inside.|Let’s find something good!",
        [Event.Drift]="Decoupled. I’ll hold on.|Decoupled flight. Watch your drift.|Let it slide!|Now we can drift.|Decoupled! Nice and smooth.",
        [Event.Pulse]="Your pulse is racing.|Heart rate up. Take a breath.|Heart’s going fast!|I can almost hear your heartbeat.|Easy, {name}. Heart rate’s up.",
        [Event.Healed]="Less broken. Excellent.|Your health is coming back.|Back in fighting shape!|You’re mending.|Looking better, {name}!",
        [Event.Drink]="Water. A sound investment.|Hydration’s looking better.|Much better. My turn?|A little sip for me too?|That’s better. Cheers!",
        [Event.Eat]="And my share?|Good. You’ve had something to eat.|Save me a bite, {name}!|Saved me a bite?|Snack time was a great idea!",
        [Event.Tracking]="I’ll mind the paperwork.|I’ve got the brief.|We’ve got a job!|Let’s see where this takes us.|On it, {name}!",
        [Event.TaskChanged]="Small change of plans.|Here’s the latest objective.|New instructions!|The plan just changed.|I’ve updated our notes!",
        [Event.Objective]="One more box checked.|Another objective done.|Cross that one off!|One step closer.|Nice work on that objective!",
        [Event.Deadline]="Check the time on that job.|Watch the contract timer.|Clock’s ticking, {name}!|Time’s slipping by on this job.|Check the contract time!",
        [Event.SystemFault]="Major ship warning. That’s new.|Major warning. Check the panel.|Ship system warning!|Something’s wrong with the ship.|Major system warning, {name}!",
        [Event.Hello]="Dibs on the corner by the radar.|Preflight check. You and me.|Ready to make some noise?|Where are we going today?|Hey, {name}! Good to see you.",
        [Event.CheckIn]="I’ve been practicing my unimpressed face.|I’m keeping an eye out for you.|I vote we take the fast way.|Do you think stars get lonely?|I like being your copilot!",
        [Event.Launch]="Let’s try to bring all the parts back.|We’ve lifted off. Easy now.|Punch it!|Look how small everything gets.|Up we go!",
        [Event.Jump]="I’ll watch the timer.|Quantum travel. Catch your breath.|Now THAT’S a shortcut.|All those little streaks are stars.|Next stop, somewhere new!",
        [Event.Shields]="Shields down. I liked those.|Shields down. Please be careful.|Shields down! Time to move!|Shields down. We’re exposed.|Shields down! Stay sharp!",
        [Event.Bump]="Did the pad owe you money?|Oof. Are you all right?|We stuck it. Technically.|I just saw every star at once.|We made it! Let’s aim for softer.",
        [Event.Land]="Smooth. I had a joke ready, too.|Nice and gentle. Thank you.|Clean touchdown, ace.|Like a feather on the moon.|That landing was beautiful!",
        [Event.Missile]="Missile incoming. Rude.|Missile warning! Watch out!|Incoming missile! Move!|Incoming missile! I see the light!|Missile incoming! You’ve got this!",
        [Event.Danger]="Hey, your oxygen’s low.|Your oxygen is low. Check your air.|Oxygen low! Find air!|Your oxygen is dropping!|Low oxygen! Let’s get you air!",
        [Event.Health]="Low health. I prefer you in one piece.|You’re hurt. Check your health.|Health low. Time to patch up!|Your health is low. Stay with me.|Low health! Let’s get you patched up.",
        [Event.Down]="You’re down. I’ll keep watch.|You’re down. I’m right here.|You’re down. Hang in there!|I’ll sit with you until help arrives.|You’re down. Hold on, {name}.",
        [Event.Lost]="I’m saving your seat.|I’ll wait for you.|Next run, we get them.|It’s quiet without you.|I know you’ll be back.",
        [Event.Safe]="Welcome back. I touched nothing.|There you are. I was worried.|Round two?|There’s my favorite star.|You’re back! I missed you!",
        [Event.Hit]="We got hit. I felt that.|We took a hit!|Incoming fire!|Something just hit us!|We took a hit. Stay steady!",
        [Event.Barrage]="More hits. Popular today, aren’t we?|We keep getting hit! Find cover!|Heavy fire! Keep moving!|We’re taking a lot of hits!|Heavy fire! Hang on!",
        [Event.Critical]="Ship health critical. I’d like to leave.|Ship below 20%. Get us clear!|Ship critical! Break away!|Ship health critical. Stay with me.|Ship below 20%! Let’s get out!",
        [Event.Refill]="Fuel’s going up. One for me, too.|Fuel levels rising. That’s better.|More fuel, more fun!|Our tank is filling up.|Look at that fuel gauge climb!",
        [Event.Repair]="Ship health rising. I can live with that.|Ship health is recovering.|We’re getting patched up!|Our ship is mending.|Ship health is climbing again!",
        [Event.Strain]="I think I’m shorter now.|High G! Easy on that turn.|Faster! Wait, maybe slower.|The stars just went sideways.|That’s a lot of Gs!",
        [Event.Low]="Lovely ground. Quite close.|Low and fast. Watch the terrain.|Now we’re skimming!|I can count the rocks from here.|Whoa, that’s low!",
        [Event.Cruise]="I’m resting my pixels.|Long jump. I’ll take a tiny nap.|Wake me for the fun bit.|I’ll dream about where we land.|A little quantum snooze…",
        [Event.Pyro]="Pyro. What could go wrong?|We’re in Pyro. Stay alert.|Pyro! Let’s make this count.|Pyro has a different kind of quiet.|We made it to Pyro!",
        [Event.Crime]="CrimeStat went up. I saw nothing.|Your CrimeStat went up. Easy now.|Higher CrimeStat. We’re famous.|Our CrimeStat just went up…|CrimeStat up. Let’s behave for a bit.",
        [Event.Gain]="Balance up. I accept tips.|Credits up. Save some for repairs.|Big jump in credits!|We could buy so many little stars.|Our balance just shot up!",
        [Event.Spend]="Well, there goes payday.|Our credit balance fell a lot.|Ouch. There goes the boost budget.|Where did all those credits go?|Big drop in credits. We’ll bounce back.",
        [Event.Hungry]="When did you last eat?|You look hungry. Snack break?|Can’t fly on empty. Grab food!|I can almost smell the noodles.|Time for a snack, {name}!",
        [Event.Thirsty]="Hey, get some water.|You’re thirsty. Have some water.|Grab a drink before the next run.|A cold drink sounds nice.|Water break!",
        [Event.Tipsy]="Why are there two of you?|You’re intoxicated. Take a break.|Whoa. Let’s take a breather.|The stars are wobbling.|Let’s sit this one out, {name}.",
        [Event.Home]="I know this place. Missed it a little.|Back somewhere familiar. I’m glad.|Our old stomping grounds!|I remember those lights.|We’re back! I love this place!",
        [Event.Recovered]="Quiet again. I was perfectly calm.|Things have gone quiet. You okay?|We’re still here! Nice flying.|I can hear myself think again.|We made it through that one!",
        [Event.LowFuel]="Fuel low. Please tell me we planned this.|Fuel low. Let’s plan a stop.|Low fuel. Let’s find a refuel pad!|The tank is almost empty.|Fuel’s low. Time for a refill!",
        [Event.Approach]="Gear down. Be kind to the landing struts.|Gear down. Take it slow.|Let’s nail this landing.|Look for a soft place.|Gear down. You’ve got this!",
        [Event.Pat]="You can keep doing that.|That helps. Thank you.|Ha! Again!|That feels like sunshine.|You’re my favorite!",
        [Event.Snack]="This is now a snack ship.|You remembered my treat.|Oh, I like these.|Tastes like stardust.|My favorite! Thank you!",
        [Event.Wake]="I was absolutely awake.|I’m here.|Let’s go!|Oh, I was dreaming.|Morning, {name}!"
    };
    static readonly Dictionary<Event,string[]> More=new(){
        [Event.Near]=new[]{"We’re on the last stretch.","We’re almost out of quantum.","Back to the controls, {name}. We’re close."},
        [Event.Final]=new[]{"Almost there. Eyes up!","Get ready. We’re close!","Last few seconds!"},
        [Event.Drop]=new[]{"Out of quantum.","Back to normal space.","Quantum drive’s quiet again."},
        [Event.Restored]=new[]{"Shields are coming back.","We’ve got shields again."},
        [Event.Board]=new[]{"Saving me a seat?","I’ve got the gauges.","Flight harness snug. Ready."},
        [Event.Zone]=new[]{"Back in armistice.","Armistice zone. Taking a breath."},
        [Event.Unsafe]=new[]{"Leaving armistice.","Clear of armistice. Heads up."},
        [Event.Bump]=new[]{"Was that a landing or a handshake?","I felt that in my pixels.","That last meter went by fast."},
        [Event.Land]=new[]{"Barely felt a thing.","That was a gentle touchdown.","Can we do that one again?"},
        [Event.Launch]=new[]{"Where are we headed?","There goes the ground.","All yours, {name}."},
        [Event.Jump]=new[]{"See you on the other side.","Here come the stars.","I love this part."},
        [Event.Pat]=new[]{"Right there. Perfect.","Another one?","I needed that."},
        [Event.Snack]=new[]{"Crunchy!","Do we have more?","That hit the spot."},
        [Event.CheckIn]=new[]{"I like this view.","One more trip?","I’m glad you asked."},
        [Event.Hello]=new[]{"Miss me?","My seat’s still warm.","There you are!"},
        [Event.Hit]=new[]{"We’re taking hits!","That hit us!"},
        [Event.Missile]=new[]{"Missile warning!","Incoming missile!"},
        [Event.Shields]=new[]{"Shields down!","We’ve lost our shields!"},
        [Event.Refill]=new[]{"Fuel is climbing again.","Look, more fuel!"},
        [Event.Strain]=new[]{"Too many Gs!","My eyes just flattened."},
        [Event.Low]=new[]{"Watch the ground!","Low pass!"}
    };
#if TESTING
    public static IEnumerable<string> Stock(){
        foreach(var pair in Script)foreach(string s in pair.Value.Split('|'))yield return s;
        foreach(var set in More.Values)foreach(string s in set)yield return s;
    }
#endif
    public static int Priority(Event e)=>e switch{
        Event.Stall or Event.Air or Event.Rads or Event.SystemFault=>4,
        Event.Doors or Event.Close or Event.Boost or Event.Flares or Event.Extreme or Event.Unsafe or Event.Deadline=>3,
        Event.Down or Event.Lost or Event.Safe=>5,
        Event.Missile or Event.Shields or Event.Critical or Event.Danger or Event.Health=>4,
        Event.Hit or Event.Barrage or Event.LowFuel or Event.Hungry or Event.Thirsty or Event.Tipsy or Event.Crime or Event.Strain or Event.Low=>3,
        Event.Hello or Event.CheckIn or Event.Snack or Event.Pat or Event.Wake=>1,
        _=>2
    };
    public static string Line(Event e,Brain b,int occurrence)=>b.M.Address(Template(e,b,occurrence));
    static string Template(Event e,Brain b,int occurrence){
        Mind m=b.M;
        if(b.Words.Context(b,e,occurrence) is string personal)return personal;
        if(e==Event.Land&&b.RecordLanding&&m.SmoothStreak>=4&&(m.SmoothStreak==4||m.SmoothStreak%10==0))return $"New record! {m.SmoothStreak} gentle landings in a row.";
        if(e==Event.Land&&m.SmoothStreak>=3&&(m.SmoothStreak==3||m.SmoothStreak%5==0))
            return m.SmoothStreak+" smooth landings in a row. I counted!";
        if(e==Event.Jump&&m.Jumps>0&&m.Jumps%10==0)return "That’s "+m.Jumps+" jumps together!";
        if(e==Event.CheckIn){
            if(m.Jumps>=3&&occurrence%4==1)return m.Jumps+" jumps together. I still love the view.";
            if(m.SmoothStreak>=2&&occurrence%4==2)return "You’ve landed smoothly "+m.SmoothStreak+" times in a row.";
            if(m.Landing<.37)return b.Words.Pick("CheckNervous");
            if(m.Nerve>.78)return b.Words.Pick("CheckBrave");
            if(m.Trust>.8)return b.Words.Pick("CheckClose");
            if(m.Energy<.2)return b.Words.Pick("CheckTired");
        }
        if(e==Event.Launch&&b.Anticipating&&occurrence%4==1)return "Last time we did this, things got rough.";
        if(e==Event.Recovered&&m.Courage>.75&&occurrence%4==2)return "I hardly flinched that time.";
        if(occurrence%4==0&&(e!=Event.Hello||Random.Shared.Next(4)==0))return Script[e].Split('|')[(int)m.Voice];
        return b.Words.Pick(e.ToString(),More.GetValueOrDefault(e));
    }
}

sealed class Speech {
    readonly Remarks idle=new();
    readonly Dictionary<Event,int> times=new();
    readonly Dictionary<Event,double> recent=new();
    public static bool Timing(Event e)=>e is Event.Aligned or Event.Near or Event.Final or Event.Drop;
    public int Priority;
    public double Until;
    double next;
    public void Clear(){Priority=0;Until=next=0;recent.Clear();times.Clear();}
    public bool Allowed(Event e,double now)=>now>=Until||Dialogue.Priority(e)>=Priority||Priority<3;
    public string? Choose(Brain brain,Event e,bool spontaneous=false){
        var mode=brain.M.Speech;
        var rank=Dialogue.Priority(e);
        double t=brain.Now;
        if(mode==Talk.Off||mode==Talk.Alerts&&rank<3&&e!=Event.Final)return null;
        if(!Allowed(e,t))return null;
        if(!Timing(e)&&e is not (Event.Jump or Event.Bump or Event.Land)&&rank==2&&t<next)return null;
        if(!Timing(e)&&recent.TryGetValue(e,out double when)&&t-when<(e is Event.Bump or Event.Land?1.5:rank>=4?3:rank==3?10:rank==1?.85:mode==Talk.Verbose?7:14))return null;
        times.TryGetValue(e,out int n);
        string? text;
        if(spontaneous){
            if(mode!=Talk.Verbose||brain.M.Remarks==Frequency.Off||t<Until)return null;
            text=brain.Words.Aside(brain,n) is string aside?brain.M.Address(aside):idle.Pick(brain.M);
        }else if(mode is Talk.NonVerbose or Talk.Alerts)
            text=Brief.Line(e) is string brief?brain.M.Address(brief):null;
        else text=Dialogue.Line(e,brain,n);
        if(text==null)return null;
        times[e]=n+1;
        recent[e]=t;Priority=rank;
        double length=Math.Clamp(2.4+text.Length*.055,3.2,5.7);
        Until=t+length;
        next=t+(spontaneous?0:mode==Talk.Verbose?4.8-brain.M.Spunk:6);
        return text;
    }
}
