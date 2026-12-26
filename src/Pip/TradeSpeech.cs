using System.Speech.Recognition.SrgsGrammar;
using System;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
namespace Pocket;

// The recognizer uses slots, not free dictation. A bare follow-up must also pass the
// short conversation window in Pet. No recognized speech is sent to an API.
static class TradeSpeech {
    const string Materials="R M C|RMC|recycled material composite|recycled materials|construction materials|C mats|construction mats|med supplies|quantanium|aluminium|weevil eggs|Agricium|Agricultural Supplies|Altruciatoxin|Aluminum|Amioshi Plague|Aphorite|Astatine|Audio Visual Equipment|Beryl|Bexalite|Borase|Borase Ore|Chlorine|Compboard|Construction Materials|Copper|Copper Ore|Corundum|Degnous Root|Diamond|Distilled Spirits|Dolivine|E'tam|Fluorine|Gasping Weevil Eggs|Gold|Golden Medmon|Hadanite|Heart of the Woods|Helium|Hephaestanite|Hydrogen|Inert Materials|Iodine|Iron|Iron Ore|Janalite|Laranite|Luminalia Gift|Maze|Medical Supplies|Neon|Osoian Hides|Party Favors|Pitambu|Processed Food|Prota|Quantainium|Quartz|Ranta Dung|Recycled Material Composite|Revenant Pod|Revenant Tree Pollen|Scrap|SLAM|Souvenirs|Stims|Sunset Berries|Taranite|Titanium|Tungsten|Waste|WiDoW|Ammonia|Quantum Fuel|Marok Gem|Kopion Horn|DynaFlex|LifeCure Medsticks|Human Food Bars|DCSR|Silicon|Pressurized Ice|Carbon|Tin|Hydrogen Fuel|Nitrogen|Steel|Cobalt|Argon|Bioplastic|Carbon Silk|Methane|Omnapoxy|Potassium|Xa'Pyen|Diamond Laminate|Fresh Food|Partillium|Stileron|Mercury|Riccite|CK GID Seed Blend|Dymantium|Ship Ammunition|HexaPolyMesh Coating|Atlasium|Thermalfoam|Neograph|Elespo|Tritium|Beradom|Glacosite|Feynmaline|Saldynium Ore|Jaclium Ore|Lindinium|Organics|Savrilium|Torite|Year of the Rat Envelope|Aslarite|Ouratite|Sadaryx|Re Authorizer Cryptokey Recalled|Walesko Cryptokey Recalled|Funt Cryptokey Recalled|Icepick Cryptokey Recalled";
    const string Locations="Lorville|Orison|Area eighteen|Area one eight|New Babbage|Levski|Grim Hex|Hurston|Arc Corp|Crusader|Micro Tech|Seraphim Station|Everus Harbor|Port Tressler|Baijini Point|Delamar|Bloom|Ruin Station|Monox|Terminus|Dudley and Daughters|Terra Mills|Seer's Canyon|Stanton|Pyro|Nyx";
    const string AskSell="where can I sell|where could I sell|where do I sell|where should I sell|where would you sell|where should we sell|where can we sell|where can I offload|where can I unload|where can I get rid of|can you find me a place to sell|where can I go to sell|where would be the best place to sell|who will take|where do you recommend I sell|where is a good place to sell|who buys|who will buy|who pays the most for|who pays the best price for|who has the best price for|how much is|what is the price of|what's the price of|what's the going rate for|price check on|where to sell|where is buying|where can I trade|sell|find a buyer for|I want to sell|I need to sell";
    const string Have="I have|I've got|I got|I still have|I have got|I'm carrying|I am carrying|I'm hauling|I'm selling|we have|we've got|we are carrying|we're hauling|what if I had|what if I have|actually I have|I've also got|I also have|and I've got|add|plus|remove|drop|how about|what about|what if it's|change";
    const string Follow="anything closer|somewhere closer|is there anything closer|anything nearby|what's closer|who's closest|where's the closest buyer|the closest one|is there a closer one|closest|closest buyer|what's the closest|show me the closest|where's the nearest one|what about somewhere closer|something closer|how about somewhere closer|something safer|somewhere safer|what about somewhere safer|how about somewhere safer|anywhere safer|anything safer|is there somewhere safer|can we go somewhere safer|something less risky|somewhere safe|is that safe|can I trust that price|can they take all of it|can they take the entire load|how much are they paying|is it safe|stay in Stanton|keep it in Stanton|Stanton only|avoid Pyro|skip Pyro|no Pyro|include Pyro|anywhere|all systems|clear filters|show me the best price|highest price|who pays the most|what's the highest price|best overall|freshest report|anything fresher|how old is that|how old is that report|how recent is that|why there|why that one|why|how far|how far is it|how far is that|how far away is it|how long will it take|how long would that take|how long to get there|what's the travel time|how much|how much is that|what would that get me|what would I get for that|how much is that worth|what's the total|how much in total|how much would I get|how much would we get|how much would I make|how much will I make|how much profit|what's my profit|what's the profit|what's my margin|is it worth it|is it worth the trip over there|is it worth the trip|how much per unit|how much per S C U|can they take it all|can they take the whole load|what's the demand|how much demand is there|show demand|full load|one stop|sell it all|ignore demand|first option|second option|third option|the first one|the second one|the third one|what about the second one|what about the third one|what's the difference|compare them|next option|next buyer|what else|anywhere else|repeat that|say that again|what am I carrying|what's in the hold|what are we hauling|where am I|use my location|use my current location|stop watching|cancel the alert|what are you watching|clear cargo|new trip|refresh prices|open trade desk|open trading|show trade desk";
    public static Grammar Build(CultureInfo culture,bool bare){
        var doc=new SrgsDocument{Culture=culture};
        int seq=0;
        SrgsRule Ref(SrgsElement body){
            var rule=new SrgsRule("part"+(++seq),body);
            doc.Rules.Add(rule);return rule;
        }
        SrgsRule Chain(params object[] pieces){
            var items=new SrgsItem();
            foreach(object piece in pieces){
                if(piece is SrgsRule rule)items.Add(new SrgsRuleRef(rule));
                else items.Add(new SrgsOneOf(((string)piece).Split('|').Distinct(StringComparer.OrdinalIgnoreCase).ToArray()));
            }
            return Ref(items);
        }
        SrgsRule Maybe(SrgsRule item)=>Ref(new SrgsItem(0,1,new SrgsRuleRef(item)));
        SrgsRule Either(params SrgsRule[] parts)=>Ref(new SrgsOneOf(parts.Select(x=>new SrgsItem(new SrgsRuleRef(x))).ToArray()));
        var digit=Chain("one|two|three|four|five|six|seven|eight|nine");
        var small=Either(Chain("one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen"),
            Chain("twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety",Maybe(digit)));
        var hundred=Either(small,Chain(Either(small,Chain("a")),"hundred",Maybe(Chain(Maybe(Chain("and")),small))));
        var number=Either(hundred,Chain(hundred,"thousand|million",Maybe(Chain(Maybe(Chain("and")),hundred))));
        var units=Chain("S C U|S C U's|units");
        var qty=Chain(number,Maybe(units));
        // Keep alternative pronunciations inside material slots. They are not voice commands.
        var material=Chain(Materials+"|"+TradeMaterials.SpeechNames);
        var load=Chain(Maybe(Chain(qty,Maybe(Chain("of")))),Maybe(Chain("some|my|this|all this|our")),material);
        var where=Chain("where's the|where is the|what's the|what is the|find me the|which is the|tell me the|what would be the|the",
            "best|nearest|closest|safest|highest paying|best paying","place to sell|location to sell|place to unload|buyer for|place I can sell|place we can sell|spot to sell|station to sell|place to offload|place to trade");
        var lead=Either(Chain(AskSell),where);
        var tail=Maybe(Chain("right now|right now near me|near me|around here|today|worth|please|in Stanton|in Pyro|in Nyx|at the moment|at once|all at once|instead|as well|too"));
        var ask=Either(
            Chain(Follow),Chain(Locations),
            Chain(number,Maybe(Chain("per unit|each|total|S C U|per S C U|credits"))),
            Chain(lead,Either(load,Chain("it|that|this|all of it|the cargo|my cargo|everything|this stuff")),tail),
            Chain(Have,load,Maybe(Chain("and|plus",load)),Maybe(Chain(lead,"it|that|this|all of it|this stuff|everything|them")),tail),
            Chain("I have|I've got|I've got about|actually|make that|make it|it's|we have|what about|how about|what if I have|I meant",qty,Maybe(Chain("instead|total"))),
            Chain("I'm at|I'm in|I'm near|I am at|I'm currently at|we're at|starting from|start at|we're near|what about|how about|only in|just in|what if I sell at|what if I sell in",Locations,Maybe(Chain("instead|only"))),
            Chain("I paid|we paid|it cost me|I bought it for|I paid about",number,Maybe(Chain("credits")),Maybe(Chain("per S C U|a unit|per unit|in total|total|each|for the lot|for everything|for it|for the whole load"))),
            Chain("watch|alert me when|let me know when|notify me when|tell me if|tell me when|ping me when",Either(material,Chain("it|the price")),"reaches|hits|goes above|is above|above|at|gets to|goes over",number,Maybe(Chain("credits|per S C U|per unit"))),
            Chain("no I meant|I meant|no I said|I said|actually I meant|no",material),
            Chain("yes|yeah|yep|that's right|correct|no|nope|neither|never mind|cancel|first|second|third"),
            Chain(material,Maybe(Chain("instead"))));
        var full=Chain(Maybe(Chain("can you tell me|could you tell me|please|okay|so|can you|could you")),ask);
        doc.Root=bare?full:Chain("Pip|hey Pip|okay Pip",full);
        return new Grammar(doc){Name=bare?"Trade follow up":"Trade question"};
    }
}
