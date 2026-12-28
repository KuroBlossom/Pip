using System;
using System.Linq;
using System.Collections.Generic;
namespace Pocket;

// Each Pip draws from separate shuffled decks by situation. A rare line only
// competes with others that make sense in the same moment.
sealed partial class Repertoire {
    static readonly Dictionary<string,string[]> shelves=Library();
    static Dictionary<string,string[]> Library(){
        var shelf=new Dictionary<string,string[]>();
        foreach(string row in (Lines+"\n"+MoreLines).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){
            string[] parts=row.Split('|');
            string key=parts[0];
            var additions=parts[1..];
            shelf[key]=shelf.TryGetValue(key,out var original)?original.Concat(additions).ToArray():additions;
        }
        return shelf;
    }
    readonly Dictionary<string,Queue<string>> decks=new();
    readonly Dictionary<string,string> last=new();
    public string Pick(string key,string[]? extra=null){
        if(!decks.TryGetValue(key,out var bag))decks[key]=bag=new();
        if(bag.Count==0){
            var choices=shelves[key].Concat(extra??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Random.Shared.Shuffle(choices);
            if(choices.Length>1&&last.GetValueOrDefault(key)==choices[0])
                (choices[0],choices[1])=(choices[1],choices[0]);
            foreach(string line in choices)bag.Enqueue(line);
        }
        return last[key]=bag.Dequeue();
    }
    double lastAddress=double.NegativeInfinity;
    string? NamedLine(Brain b,Event e){
        var m=b.M;
        if(m.PilotName.Length==0)return null;
        if(e!=Event.Hello&&b.Now-lastAddress<(m.Shy?180:m.Close?75:120))return null;
        string? key=e switch{
            Event.Hello when m.Annoyed=>"NameGrumpy",
            Event.Hello when b.DaysAway>=1=>"NameReturn",
            Event.Hello when m.Shy=>"NameShy",
            Event.Hello when m.Close=>"NameClose",
            Event.Hello=>"NameHello",
            Event.CheckIn when m.Annoyed=>"NameGrumpy",
            Event.CheckIn=>"NameReply",
            Event.Snack when b.CareLanded&&!b.WasAnnoyed=>"NameSnack",
            Event.Pat when !b.WasAnnoyed&&!b.Comforted=>"NamePat",
            Event.Bump when m.Annoyed=>"NameBump",
            Event.Home when !m.Annoyed=>"NameHome",
            Event.Board when !m.Annoyed=>"NameBoard",
            _=>null
        };
        if(key==null||e is not (Event.Hello or Event.CheckIn)&&Random.Shared.Next(3)!=0)return null;
        lastAddress=b.Now;
        return Pick(key);
    }
    public string? Context(Brain b,Event e,int n){
        var m=b.M;var mem=b.Memory;
        if(NamedLine(b,e) is string line)return line;
        switch(e){
            case Event.Hello:
                if(m.Annoyed)return Pick("MadIdle");
                if(b.DaysAway>=1)return Pick("WelcomeBack");
                if(m.Shy)return Pick(m.CompanySeconds<1&&m.Pets+m.Meals+m.Jumps==0?"ShyHello":"HelloAgain");
                if(m.Close&&m.Usual()==Activity.Cargo&&Random.Shared.Next(3)==0)return Pick("RegularHaul");
                if(m.Close)return Pick("CloseHello");
                return Random.Shared.Next(3)==0?Pick("OldFriend"):null;
            case Event.Pat:
                if(b.WasAnnoyed)return Pick("MadPet");
                if(b.Comforted)return Pick("PatComfort");
                if(mem.Recent(Event.Snack,b.Now,55))return Pick("PetAfterMeal");
                if(m.Shy)return Pick("ShyPat");
                if(m.Close&&n%2==0)return Pick("ClosePet");
                break;
            case Event.Snack:
                if(!b.CareLanded)return Pick("Full");
                if(b.WasAnnoyed)return Pick("MadFood");
                if(mem.Recent(Event.Pat,b.Now,55))return Pick("FoodAfterPet");
                if(m.Shy)return Pick("ShyFood");
                break;
            case Event.Bump:
                if(m.Furious)return Pick(n%2==0?"Fury"+m.Voice:"Fuming");
                if(m.Annoyed)return Pick("ShortFuse");
                if(mem.Cargo)return Pick("CargoBump");
                break;
            case Event.Land:
                if(b.WasAnnoyed)return Pick(m.Annoyed?"Thaw":"Truce");
                if(b.Comforted)return Pick("Relieved");
                if(mem.Cargo&&mem.Freight!=FreightTask.Unknown)return Pick("CargoPad");
                if(m.Landing>.86&&n%2==1)return Pick("NiceOne");
                break;
            case Event.Approach:
                if(m.Annoyed)return Pick("MadApproach");
                if(m.LandingConfidence(mem.Cargo)<.43)return Pick("Nervous");
                if(mem.Cargo)return Pick("CargoGear");
                break;
            case Event.Launch when m.Annoyed:return Pick("MadLaunch");
            case Event.Tracking when mem.Cargo:return Pick("CargoTracking");
            case Event.TaskChanged when mem.Cargo:return Pick(mem.Freight switch{
                FreightTask.Collect=>"CargoPickup",FreightTask.Deliver=>"CargoDrop",_=>"CargoChanged"});
            case Event.Objective when mem.Cargo:return Pick("CargoStep");
            case Event.Cruise when mem.Cargo:return Pick("CargoSleep");
            case Event.Final when mem.Cargo:return Pick("CargoFinal");
        }
        return null;
    }
    public string? Aside(Brain b,int n){
        var m=b.M;var mem=b.Memory;double t=b.Now;
        if(m.Annoyed)return Pick("MadIdle");
        if(b.MakePeace){b.MakePeace=false;return Pick("Sorry");}
        if(mem.Recent(Event.Bump,t,100)&&!mem.Recent(Event.Land,t))return Pick("AfterScare");
        if(mem.Recent(Event.Recovered,t))return Pick("AfterFight");
        if(mem.Recent(Event.Snack,t)&&mem.Recent(Event.Pat,t))return Pick("Cuddled");
        if(n%4==3)return null; // Personal sayings and the original voice deck
        if(m.Shy&&n%2==0)return Pick("ShyIdle");
        if(n%4==2)return Pick("Quiet"+m.Voice);
        return mem.Activity switch{
            Activity.Cargo when m.Close&&m.Usual()==Activity.Cargo&&n%4==1=>Pick("RegularHaul"),
            Activity.Cargo=>Pick("Freight"),
            Activity.Mining=>Pick("Miner"),
            Activity.Eva=>Pick("Floating"),
            Activity.OnFoot=>Pick("Walking"),
            Activity.Flight=>Pick("Flying"),
            _ when m.Close=>Pick("CloseIdle"),
            _=>Pick("Quiet"+m.Voice)
        };
    }
#if TESTING
    public static IReadOnlyDictionary<string,string[]> All=>shelves;
#endif
    const string Lines="""
NameShy|Oh. Hi, {name}.|Hey, {name}. Mind if I sit here?|Hi, {name}. I’m Pip.|Um… hi, {name}.|Hi, {name}. I’ll be right here.
NameReturn|There you are, {name}.|I missed you, {name}.|Hey, {name}. Been a while.|Welcome back, {name}. I saved your seat.
NameHello|Hey, {name}. Where to?|Good to see you, {name}.|Morning, {name}. Is it morning?|Hey, {name}. Ready when you are.
NameClose|{name}! I was saving you the good seat.|Hey, {name}. Your copilot’s reporting for duty.|You and me again, {name}.|{name}! I was hoping you’d show up.
NameGrumpy|Oh, hey, {name}. Still a bit sore.|Hi, {name}. We’re taking it easy today, right?|Hey, {name}. Give me a minute.
NameReply|Right here, {name}.|Hey, {name}. What’s up?|Yeah, {name}?|I’m here, {name}. You okay?
NameSnack|Thanks, {name}. Got another one?|You remembered, {name}!|Oh, that’s good. Thanks, {name}.|For me? Thanks, {name}.
NamePat|Thanks, {name}. I needed that.|Right there, {name}.|One more, {name}?|I like you too, {name}.
NameBump|{name}. We talked about this.|Easy, {name}! I felt that one.|{name}, ease up on the descent. Please.
NameHome|Hey, {name}. Remember this place?|We’re back, {name}.|Know where we are, {name}? I do.
NameBoard|Where to, {name}?|Can I sit by the nav panel, {name}?|Scoot over, {name}. I’m coming too.
ShortFuse|Again? Come on.|Ow. Twice is plenty.|Yeah, I felt that one too.|Are we in a hurry or something?|Little less of that, please.|What did I just say about the descent?|Can we ease up a bit here?|Was the first one practice?|You’re doing that on purpose, aren’t you?|Okay. That one annoyed me.|Those thrusters work both ways, right?|I’m gonna need a second.|I’d like to be put down gently for once.|Seriously, what’s the rush?|You know I’m still in here, right?|I felt my teeth click. I don’t have teeth.
FuryDeadpan|Right. I’m taking a shuttle back.|I owe the last pad an apology. This one was worse.|I’m putting in for a different seat. Different ship, too.|I’ve decided I hate this part.|Lovely. My other eye’s rattling now.|You’ve made an enemy of the landing gear.|Fine. Next time I’m getting out midair.|I’m adding a neck brace to the shopping list.
FuryGuardian|Hey. I’m actually mad now. Slow down.|I keep asking you to take it easy.|You’re scaring me and I hate it.|I don’t care how late we are. Gently.|I’m worried about you, you absolute idiot.|Stop slamming us into the ground. Please.|Can you just listen to me once?|I need you to take that last bit seriously.
FuryDaredevil|Fast is fun. That was crap.|I like speed. I hate whatever the hell that was.|Damn it, pull up sooner!|Just once, can we land without testing the hull?|I take it back. You’re grounded.|That’s it. Give me the controls.|Even I’ve had enough of that.|Okay, hotshot. Knock it off.
FuryDreamer|I was having a nice day until the ground happened. Again.|I’m trying to find a nice way to say this. I can’t.|I’m going to stare out here until I like you again.|How does the whole sky fit in here and you still hit that hard?|There goes my good mood.|I’d like to float for a while. Away from you.|I used to look forward to getting here.|Nope. I’m taking a minute.
FuryCheerleader|I can’t keep clapping for that.|I’m on your side, but come on!|I was rooting for you. What was that?|No. You don’t get a little dance for that one.|I’ve run out of nice things to say about this.|I love flying with you. This bit sucks.|You’re making it really hard to be encouraging.|That’s it. I’m mad at you.
Fuming|For the love of God, ease up!|I swear, one more like that…|Oh, for crying out loud.|Quit dropping us!|I’m pissed. Give me a minute.|Do you have a personal problem with the ground?|We talked about this!|Dammit. Every single time.|You know what? Walk home.|Nope. I’m not laughing this time.|You can cut that out right now.|I’m gonna bite the next thing I see.|How hard is it to slow down a little?|Why do you keep doing that?|I’m fine. The hell I am.|You’re walking a very thin line, buddy.
MadApproach|Gear’s down. Don’t start.|Nice and slow this time. I mean it.|Try to put us down like you own this thing.|Give the pad a fighting chance, yeah?|I’m holding on. You know why.|Gently, please. I’m still sore.|I’m watching you.|Remember what happened last time?
MadLaunch|Oh good. Up means down eventually.|Promise me you’ll take it easy coming back.|Sure. Let’s give gravity another shot.|You’ve got the up part down.|I’m staying strapped in this whole flight.|We’re going again? Seriously?
MadIdle|I’m still a little annoyed with you.|I’m talking to you again. Barely.|I’m fine over here, thanks.|I wasn’t glaring. Okay, I was.|You’re lucky I like you.|I’m gonna sit over here and be mad for a bit.|Don’t give me that look.|Still rattling a bit over here.|I’ll get over it. Give me a sec.|I might forgive you. Eventually.
MadFood|I’m mad. I’m also hungry. Hand it over.|That’s a bribe. Leave it here.|I’ll eat it, but I’m still mad.|You think a snack fixes this? …What kind?|I’m only taking this because it’ll go stale.|You’re getting crumbs in your seat for that.|Fine. One bite.|I hate that this is working.|Mmph. Still annoyed.|I’ll take it. We’re not even yet.
MadPet|I’m still mad. Keep doing that.|Don’t… okay. Right there.|Fine. You can sit with me.|You can’t just… Ugh, that feels nice.|Oh, now you’re gentle.|I wasn’t done being mad at you.|A little to the left. I’m still sulking.|Okay. A minute ago I’d have bitten you.|Just this once.|I’ll allow it.
Truce|See? That. Do that again.|Oh. Okay. We’re good.|There. That’s all I was asking for.|Thank you. I mean it.|I’ll admit it. That was nice.|You listened.|I can work with that.|Okay, you’re back on my good side.|That helped. A lot.|Fine. I forgive you.|Didn’t even wake my other eye up.|All right. Maybe I overreacted a little.
Thaw|Better. I’m keeping the harness tight, though.|Okay. One more like that and we’re even.|That was better. Don’t make a big deal of it.|I noticed. Thank you.|Keep that up. I might even smile.|Much better. I’m getting there.
Sorry|I’m sorry I snapped. That shook me up.|Okay. I’m done sulking now.|I might’ve been a bit much back there.|We’re okay, you and me.|Truce?|I missed talking to you.
ShyHello|Oh. Hi.|Is this seat taken?|Um. I’m Pip.|I wasn’t sure where to sit.|I can move if I’m in the way.|I’ll just be over here.|Hi. Mind if I come along?|I’m a little nervous. Hi.|Can I have this corner?|Oh, hey. You saw me.|I waved. Sort of.|Hey. Nice to meet you.
HelloAgain|There you are.|Oh hey, you’re back.|Hi again. Same spot okay?|I kept your seat warm.|Hey. Long day?|What are we doing today?|I know that face.|I was hoping you’d come by.|Hi. I’m getting used to this.|Hey, I remember you.|I’m here. Take your time.|Oh good. It’s you.
WelcomeBack|Look who remembered me.|You were gone a while. Everything okay?|Hey, stranger.|I missed this. Don’t make it weird.|I thought about you the other day.|There you are. I was getting bored.|I’m really glad you’re back.|I’ve got a lot of catching up to do.|Hey. I missed you a bit.|There’s the face I wanted to see.
CloseHello|There’s my favorite crewmate.|I knew you’d be back for me.|I still get my little corner, right?|Your copilot’s coming along. Obviously.|Hey you. Miss me?|I was just thinking about you.|I’ve been looking forward to this.|Same corner, same idiot. Hi.|Can we do the long way round today?|All right, where are you dragging me this time?
ShyPat|Oh… do that again?|I didn’t know you could do that.|That’s nice, actually.|Um. Thanks.|Is it okay if I lean in a little?|Oh. You’re gentle.|That tickles a bit.|That was for me?|You can stay there if you want.|I think I like that.|Oh, hi there.|I’m trying really hard not to smile.
PatComfort|I needed that. Stay a second?|I needed a minute. Thanks.|Yeah. I needed that.|I needed someone here for a second.|I needed that more than I thought.|Thanks. I needed a little help there.
PetAfterMeal|Is there something on my face?|You got the crumbs. Thanks.|My mouth’s full. Mmm.|That’s my good side.|You missed a crumb.|If I fall asleep, it’s your fault.|Full belly and a scratch. Perfect.|I’m getting spoiled here.
ClosePet|Five more minutes of that.|That’s the spot. Don’t move.|I was wondering when you’d do that.|I could get used to you.|Come here, you.|You always get that bit right.|Yeah. I like you too.|I saved you a little headbutt.|Can we just sit like this?|I’m going to fall asleep on you.
ShyFood|For me? Really?|Can I take the little one?|Thanks. I’ll eat it over here.|I’ve never had one of these.|Are you sure you don’t want half?|Oh. That smells good.|You remembered I was here.|Can I keep the wrapper?|I was too shy to ask.|Just a bite, then.
FoodAfterPet|A pat and a snack? You’re nice.|That pat was good. This might be better.|First a pat, now this? I’m spoiled.|You’ve got the whole pat and snack thing figured out.|A pat, a snack… can I have a nap too?|I liked the pat. I love the snack.
Full|Hang on. Still chewing.|I’m full. Save it for the way home?|Where am I supposed to put that?|Maybe in a bit.|You’re gonna have to roll me out of here.|Can I have that later?|I can’t feel my cheeks.|I’ve still got some of the last one.|If I eat that, I’m going straight to sleep.|I’ll hide it for later.|I haven’t even swallowed yet.|I’m starting to think you’re trying to fatten me up.
Cuddled|You’re making it hard to stay awake.|I like hanging out with you.|Can we stay here a bit longer?|I think I’ve had a pretty good day.|I could do with a little nap now.|You’re awfully good to me.
ShyIdle|I had a question. I forgot it.|Am I in your way over here?|I keep starting to say something.|I’m getting a bit less nervous.|Are you always this quiet too?|You don’t have to talk. I like it here.|I’ll scoot over if you need me to.|Sometimes I practice saying hi.|I’m still figuring you out.|I like when you check on me.|Is it weird if I just watch?|I almost fell asleep. Sorry.
CloseIdle|I know I’m small. You can still save me a seat.|When you leave I keep thinking of things to tell you.|I like the boring bits with you.|Can I tell you something? I think we’re pretty good at this.|I’d know that flying anywhere.|I missed you earlier. You were right there. Weird.|I can’t remember the last time I sat anywhere else.|One day I’m gonna be the one who picks where we go.|I think I’ve finally got you figured out.|I’m glad it’s you. That’s all.|We should get matching jackets.|If you go, I go. Deal?
Freight|You reckon any of these boxes are snacks?|I’d help, but you know. Arms.|One of those crates would make a decent apartment.|I keep wanting to read the labels.|How do you know which end of a box is up in space?|One of these days I’m ordering something for us.|Can we pick the next job based on who has the best food?|I hope whoever packed this stuff used padding.|I’m resisting the urge to ask what’s in there.|I bet there’s a person waiting by a window for this.|Do you ever wonder where all this stuff ends up?|I’d fit in a crate. Please don’t test that.|I’m calling the next empty crate a bed.|Imagine ordering one screw and seeing our ship land.|What happens if the delivery’s for me?|I bet I’d be great with a tractor beam.|Do you think the people at the other end know we’re coming?|All I’m saying is a little forklift would suit me.|We could fit so many sandwiches in one SCU.|If anything back there starts ticking, I quit.
RegularHaul|We’re pretty much furniture at the freight terminal now.|I’m getting attached to the sound of freight elevators.|Another haul? Yeah, that sounds like us.|You do love a box with a deadline.|I used to think all this hauling would get old.|We’re going to need business cards at this rate.|I’m starting to recognize the dents in the crates.|I should get one of those little orange vests.
CargoTracking|I’ll keep the job up here.|Okay, let’s see what we’re moving.|I’ve got the freight details handy.|I’ll watch the paperwork.|What have they got us hauling?|I’ll keep track of this one.|Let’s see where they want it.|All right, what’s in the boxes?
CargoPickup|Here’s what we’re picking up.|Let me pull up the pickup details.|Check what they want us to collect.|This is the pickup they’re asking for.|I’ve got the collection instructions.|Take a look at the pickup before we go.
CargoDrop|Here’s where they want it.|I’ve got the delivery details.|Check the drop-off on this one.|Here’s what they want delivered.|Let’s double-check the destination.|I’ll keep the drop-off up here.
CargoChanged|They’ve updated the job.|Take a look at the new instructions.|Here’s the latest on the haul.|The freight brief changed.|One sec. New details just came in.|Hang on, the job’s changed.
CargoStep|That part’s done.|One more off the list.|Got it. That’s another step.|They’ve checked that one off.|Okay, that bit’s sorted.|We’re getting through it.|Another step done on the haul.|That’s progress. I’ll take it.
CargoBump|Uh… how well did we pack that?|Maybe give the freight a look.|I really hope that was the sturdy stuff.|Tell me none of that was glass.|Might want to check the cargo hold.|Good thing I’m not a box.|Hope the straps held.|I hope the cargo grid held.
CargoPad|We’re down. Here’s the job again.|Let me pull the freight details back up.|Okay, let’s check what they want.|I’ll keep the brief where you can see it.|Touchdown. Check the job before we unload.|Made it down. Need the instructions?
CargoGear|Gear’s down. Easy on the cargo.|Gentle with the freight, yeah?|Gear’s out. I’ve got the freight brief.|Gear down. Let’s take it slow.|Imagine it’s all eggs back there.|I’m thinking about those crates right now.
CargoSleep|Wake me if a box starts talking.|I’m dreaming about a whole crate of biscuits.|I’ll shut my eyes till we get closer.|I’m off to count boxes in my sleep.|My turn for a break, yeah?|I bet the freight’s asleep by now.
CargoFinal|Nearly out. I’ve got the job here.|Coming up fast. Here’s the brief.|Almost there. Check the next step.|Last few seconds. I’ve got the list.|We’re about to drop. Eyes up.|Nearly out of quantum. Job’s right here.
Miner|I like the tiny sparkly bits.|You reckon there’s anything good in there?|I keep picking a favorite rock.|That is a very expensive way to make gravel.|If you find a little blue one, save it for me.|I’d make an awful geologist. I’d keep everything.|Whose idea was it to put all the good stuff inside rocks?|I keep tilting my head like that’ll help.|I could watch you do this all day.|We should bring a little jar for samples.|How do you know when you’ve found a good one?|Think they’d let me have a tiny mining laser?
Floating|I keep looking for the floor.|Which way are we calling up?|I’d like to try a backflip.|Don’t let me float off, okay?|I can’t tell if I’m upside down anymore.|I bet you could fall asleep out here.|I wonder how far a sneeze would get you.|I just tried to put my feet down.|If you drop a sandwich out here, is it still good?|It’s so quiet out here.|I feel a lot smaller out here.|You ever get the urge to just spin?
Walking|How far are we walking?|I’m glad you’re the one with legs.|Can we stop somewhere with food?|Can I perch on your shoulder?|I keep trying to match your steps.|If we get lost, I’m blaming the signs.|I’m gonna start charging for the company.|Are your feet tired yet? Mine would be.|Ever forget which hangar your ship’s in?|I’ve decided I want a little backpack.|Is it always this much walking?|One of us is getting a workout.
Flying|You ever take the long way just because?|I could sit up here for hours.|What’s the first ship you ever flew?|I bet you’ve got a story about this thing.|I like it when we’re up here alone.|If you could keep one ship, which one?|Can we go somewhere we’ve never been next?|I’m trying to remember what I was worried about.|I like watching you line things up.|I bet the view’s good from the other side too.|What’s the furthest you’ve ever gone?|Can we find a quiet orbit and enjoy the view?|Where’d you learn to fly, anyway?|Do you give all your ships names?|I think I like flying at night better.|I’d let you pick the music. Once.
AfterFight|I’m still a bit shaky.|I’m glad that’s quieted down.|Tell me you felt that too.|I forgot to blink for a while there.|That got loud. You good?|I’m really glad you’re here.|I thought we were in trouble for a second.|I’m going to sit very still for a minute.
AfterScare|I’m still picking myself up over here.|I think I lost a pixel on that landing.|Can we have a minute before we go again?|Did you feel that as much as I did?|I’m okay. Just give me a sec.|I’ve nearly got my eyes straight again.
Nervous|Gear down. I’m holding on.|Nice and easy. Please?|I’m just going to close one eye.|Gear’s down. Take your time.|I trust you. I’m still bracing.|Can we do the last little bit slowly?|I’m gonna hang on to something.|Easy now. I’m a little nervous.
NiceOne|I hardly felt that.|Did we touch down already?|I could’ve slept through that.|You make that look easy.|I didn’t even spill anything.|Oh, that was good.|You’ve got the hang of this.|That’s how I like it.|Okay, show-off.|Right. You can do that every time.|I wish someone had seen that.|Okay, that was worth staying awake for.
Relieved|I was holding my breath for that one.|Oh, thank goodness. We’re down.|That felt a whole lot better.|I’m really glad we’re on the ground.|I can open my eyes now.|Hey. That was nice and easy.
OldFriend|I remember the way you fly this thing.|I was hoping we’d get another run in.|You know I’m coming along, right?|I don’t even ask where we’re going anymore.|I’ve got a good feeling about today.|Look at us, back at it.
QuietDeadpan|I’ve been thinking. Dangerous, I know.|I spent ten minutes trying to wink with the other eye.|I was going to say something useful. It passed.|We should get a plant. Something hard to kill.|I’d like one day off. Preferably with you.|I can keep a secret. Probably.|I’m on my break. This is what it looks like.|I have a theory about vending machines.|I’d do the paperwork but my signature looks like a face.|If I had pockets I’d be unstoppable.
QuietGuardian|Have you eaten today? I mean you, really.|We can take a minute if you need it.|You’re good company, even when it’s quiet.|I’ll be right here if you need me.|I like knowing I can get your attention.|You look after me. I get to worry about you a little.|I don’t mind waiting while you get sorted.|Can we do something easy after this?|We don’t have to rush anywhere, do we?|I like these little breaks.
QuietDaredevil|I wonder how fast I could go with one thruster.|I’m starting to get ideas. You might want to hurry.|Let me pick our next bad idea.|I’d look good in a flight helmet.|Bet you I can stay awake longer than you.|One day you’ll let me fly. I’m patient.|You know what this needs? A little more trouble.|I’m trying to behave. It’s awful.|Can we go do something stupid later?|I was born ready. A little confused, but ready.
QuietDreamer|I’ve been trying to remember a song.|Do you think anyone’s looking back at us?|I wonder if the hangar lights miss us.|I wonder who’s having the best day out there.|Have you ever seen a moonrise from a moon?|I think I had a dream about the ocean.|What do you think the sky looks like from there?|Sometimes I forget how far from home we are.|If I could smell anything I’d pick fresh bread.|It’s funny how small a place can feel like home.
QuietCheerleader|Hey. I like doing stuff with you.|You know what? Today’s been pretty good.|I’m getting really good at this sitting here thing.|I bet we could talk someone into giving us snacks.|I’ve decided we need a team photo.|You should see my impression of you concentrating.|Think we can fit one more trip in?|I made up a song for us. It’s mostly humming.|I’ll tell you a secret. I brag about you.|When we get back I vote for something fried.
Launch|Up we go.|Okay, I’m awake.|Oh, we’re going now? Good.|I’m tucked in by the gauges.|Off the ground. Where to?|Go on, then.|I love that little lift.|Left something behind? Too late.|I’m hanging on.|Here we go again.
Jump|I like this bit.|Mind if I close my eyes?|There go the stars.|That always gets me.|Now we can talk.|You got time for a snack?|I’ll watch the clock.|Right, how long have we got?|I’m leaning forward like it’ll help.|Okay. Wake me if I snore.
Shields|Shields are down. Watch it.|We lost shields!|Shields down. Get clear if you can.|Careful, we’ve got no shields.
Bump|Ouch. You okay over there?|We’re down. Very down.|Easy! I nearly came out of my seat.|I felt that through the whole hull.|Oof. That woke me up.|You land like you’re swatting a fly.|That was a bit much.|Oh. Right. There’s the ground.|Was that meant to happen?|I had my mouth open for that.
Land|And we’re down.|Nice. I didn’t even flinch.|Hey, that was pretty good.|I like it when you do that.|All right, let’s see where we are.|That’ll do nicely.|I’m impressed. A little.|I barely felt the gear touch down.|Touchdown. The gear barely made a sound.|Oh, that was gentle.
Missile|Missile! Heads up!|We’ve got a missile inbound.|Incoming missile. Watch it!|Missile warning. Look alive!
Danger|Oxygen’s low. Check your air.|Hey, your oxygen’s dropping.|Low oxygen. Do you have air?|Watch your oxygen. It’s low.
Down|You’re down. I’m staying put.|Hey, hang in there.|You’re down. I’ll wait with you.|I’m here. Stay with me.
Lost|I’ll wait right here.|I don’t like this part.|See you in a minute, okay?|Well… damn.|I’ll keep your spot.
Safe|There you are. You had me worried.|Oh, good. Hi.|That was a long minute.|Don’t do that to me again.|You’re back. I can relax.
Pat|A bit higher.|Oh, that’s the spot.|Wait, I wasn’t done.|You got me smiling again.|Ha. That tickles.|I’ll just lean this way a little.|Yep. Right there.|I’m gonna make a very embarrassing noise.|Do the other side too.|You’re good at that.
Snack|Oh, you brought snacks?|Gimme. Please.|The crunchy bit’s the best.|I’m saving half. Maybe.|Is it rude if I lick the bag?|I forgot how good that was.|Got any more of those?|I got crumbs everywhere.|Can I have the corner piece?|That’s going on the shopping list.
Wake|Huh? I’m up.|Give me a sec.|Was I snoring?|Oh. How long was I out?|I was in the middle of a really good dream.|What did I miss?|I had the weirdest dream.|Morning. Is it morning?
Hit|We got hit!|That hit us. You okay?|We took a hit. Watch it.|Something hit the ship.
Barrage|They’re still hitting us!|More hits. We need some room.|We’re getting hammered here.|We keep taking hits!
Critical|Ship’s in bad shape. Health critical.|Ship health’s critical!|We’re below 20% ship health.|Ship health critical. We need out.
Refill|Fuel levels are climbing.|Fuel’s going back up.|Good. I was watching that gauge.|Look at that. More fuel.|I like it when that number goes up.
Repair|They’re patching us up.|Ship’s looking a little better.|We’re getting some hull back.|Ship health’s coming up.
Strain|Easy! That’s a lot of Gs.|I just got shorter.|Oof, that’s heavy.|I think my face slid down a bit.
Low|Low and fast. Careful.|Bit close to the ground here.|Hey, watch that ground.|I can almost touch the ground!
Cruise|I’m just resting my eyes.|Nudge me when we’re close.|I’ve got time for a tiny nap.|I’ll be awake before we get there. Probably.|I can’t keep both eyes open.|I’m gonna curl up over here.|Mind if I doze off?|I’m getting sleepy just looking at that timer.
Pyro|So this is Pyro.|Pyro. Keep an eye out.|Here we are. Pyro.|You sure about Pyro?
Crime|Your CrimeStat’s up. What’d you do?|CrimeStat just went up.|Hey. Check your CrimeStat.|CrimeStat’s gone up again.
Gain|Credits just came in.|That’s a nice bump in credits.|Your balance just went up.|Oh hey. Money.|I saw those credits. Lunch is on you.
Spend|Where’d all those credits go?|Your balance took a hit.|That was expensive.|So much for saving up.|I’m going to pretend I didn’t see the price.
Hungry|You need food. Soon.|Got anything to eat on you?|Your food’s getting low.|Time to find something to eat.
Thirsty|You need a drink.|Water’s getting low.|Got a bottle handy? You’re thirsty.|Time for some water.
Tipsy|I think you’ve had enough.|You’re a little wobbly.|Maybe sit down for a minute. You’re tipsy.|You’ve been drinking, haven’t you?
Home|I remember this place.|We’re back here again.|Hey, I know where we are.|Oh, this place!|I was wondering if we’d come back.|Looks familiar, doesn’t it?|I like coming back here.
Recovered|That’s gone quiet. You alright?|I think I can hear again.|Can we just breathe a second?|That was a bit close.|I didn’t like that much.|You still with me?
LowFuel|Fuel’s low. Got a stop in mind?|Check the fuel. We’re low.|We could use a fuel stop.|Fuel’s getting low.
Health|Your health’s low. Check yourself.|You’re hurt. Can you patch up?|Hey, that’s low health.|You need patching up.
Approach|Gear’s out.|Gear down. I’ll try to keep both eyes open.|Gear down. I’ll be quiet.|Ready for the last bit?|Gear’s down. I’ll sit still.|Okay. Nice and easy now.
CheckIn|Just checking you’re still there.|Hey. Nothing. Just hey.|I was thinking about lunch.|Can I come along next time too?|You busy?|I had a whole thing to say. It’s gone.
Hello|Hey, there you are.|What’s the plan today?|Hi. Where are we off to?|I’m ready when you are.|Good to see you again.|I’m up. Let’s go.
Aligned|All lined up.|Calibrated. Whenever you’re ready.|Quantum drive’s ready.|We’re good to jump.|Lined up and ready.
Near|Nearly there. Don’t wander too far.|We’re getting close.|Coming up on the end of the jump.|Almost out of quantum.|See the timer? Getting close.|Hey. Last little stretch.
Final|Almost out. Eyes up.|Any second now.|Here comes the drop.|Just a few seconds left.|Nearly out. Ready?|Hold on. Here we go.|We’re about to pop out.|Last few seconds of quantum.
Drop|And we’re back.|That’s the end of the jump.|Out of quantum now.|Hey. Stars are dots again.|Back in normal flight.|Quantum’s done. You awake?
Restored|Shields are building back up.|Good, the shields are charging.|Shields are recovering.|We’ve got some shield back.
Doors|Hey, a door’s still open.|We took off with a door open.|Check the doors. One’s open.|We’ve got a door open. Check the ship.
Stall|Stall warning. Careful!|Hey, stall warning!|Stick shaker. Check your speed.|Watch it. Stall warning.
Close|Check clearance. Something’s close.|Proximity warning!|We’re getting pretty close there.|Too close. Watch it.
Boost|Boost low. Easy on it.|We’re low on boost.|Boost is running out.|Watch your boost. It’s low.
Flares|Countermeasures are low.|Running out of countermeasures.|Hey, check your countermeasures.|Countermeasures low. Make them count.
Air|You can’t breathe out here.|Bad air. Check your helmet.|No breathable air. Helmet on?|Air’s unsafe here.
Rads|Hey, radiation here.|Radiation. Keep an eye on it.|You’re picking up radiation.|Radiation warning.
Extreme|That temperature’s extreme.|Check the temperature out here.|That’s a rough temperature.|Watch the temperature. It’s extreme.
Unsafe|We just left armistice.|Out of armistice now.|Armistice ends here.|Heads up. We’re outside armistice.
Zone|Back inside armistice.|We’re in armistice now.|Just entered armistice.|Armistice. That’s a relief.
Eva|I’m floating!|No floor. Got it.|Stay close, okay?|Oh, I love EVA.|I’m trying not to look down.
Gravity|There’s my favorite floor.|On our feet again.|Oh, right. Gravity.|I forgot how heavy I was.
Board|I’m taking this seat.|Room for one more?|Room for me in the cockpit?|I’m in. What are we flying?|I like it in here.|I can see the stars from here!
Mining|Time to go rock shopping.|Mining, huh? I’m in.|Show me how you do this.|Let’s see what’s in this one.|I’ll try not to distract you.
Drift|We’re decoupled now.|Decoupled. Mind the drift.|You’re flying decoupled.|We’re sliding. Decoupled is on.
Pulse|Hey, your heart’s racing.|Your pulse is up.|That’s a high heart rate.|Watch your pulse.
Healed|Your health’s coming back.|You’re looking better.|Hey, you’re healing.|There. Looking a little better.
Drink|That’s better. Cheers.|Water. Good call.|Save me a sip?|You got a drink. Good.|I’m thirsty just watching you.
Eat|Is that good?|Are you eating the whole thing?|Hey. Share?|I heard that wrapper.|That smells really good.
Objective|Nice. One more done.|That’s a step finished.|Another one checked off.|You got that bit done.|One less thing to do.
Deadline|Hey, watch the mission clock.|Time’s getting short on this job.|Check that deadline.|We’re running low on contract time.|Heads up. Contract timer.
SystemFault|Major warning. Check the ship.|Check the panel. Major warning.|Ship’s showing a major warning.|Major system warning. Take a look.
Tracking|I’ve got the mission here.|Let’s have a look at the job.|I’ll keep this one up for you.|Okay, I’m following this one.|Here’s what they’re asking for.
TaskChanged|There’s an update to the job.|The objective changed.|Here’s what they want now.|Have a look at the new brief.|New objective just came in.
""";
}
