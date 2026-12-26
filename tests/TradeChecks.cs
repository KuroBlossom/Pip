#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Globalization;
namespace Pocket;
static class TradeChecks {
    static void Assert(bool success,string text){if(!success)throw new Exception(text);}
    public static int Run(string root){
        string log=Path.Combine(root,"checks.txt");
        File.WriteAllText(log,"");
        void Print(string text)=>File.AppendAllText(log,text+"\n");
        try{
            var now=DateTimeOffset.UtcNow;
            var feeds=MarketSource.Resources.Select(k=>File.ReadAllBytes(Path.Combine(root,k.Split('?')[0]+(k.Contains('=')?"_"+k.Split('=')[1]:"")+".json"))).ToArray();
            var db=Market.Parse(feeds,now);
            Print($"{db.Buyers.Count} buyers, {db.Goods.Count} aliases");
            var book=new TradeBook();
            TradeReply Ask(string q){
                var r=book.Ask(db,q,new("Stanton","Stanton|Stanton2|Crusader|Orison"),now);
                Print($"{q} => {r.Text} [{book.Summary}]");return r;
            }
            Assert(Ask("Where’s the closest place to sell RMC?").Rows[0] is {GM:0,PerUnit:true},"closest");
            Assert(Ask("I've got a hundred SCU").Rows[0].Gross>100000,"amount");
            Assert(Ask("What about somewhere safer?").Rows.All(x=>x.Port.CityTrade),"city");
            Assert(Ask("I paid five thousand per unit").Rows[0].Margin!=null,"cost");
            Ask("How much would I make?");Ask("What about the second one?");Ask("How far?");Ask("How old is that?");
            Ask("clear filters");Ask("Any closer?");Ask("avoid Pyro");Ask("what about Nyx?");
            Ask("Let me know when R M C hits ten thousand");
            Assert(book.Target?.Target==10000,"watch");
            Ask("stop watching");Assert(book.Target==null,"stop");
            Ask("I've got 32 SCU of RMC and eight SCU of gold. Where should I sell it?");
            Assert(book.Load.Count==2&&book.Load[1].Quantity==8,"mix");
            Ask("change gold to 20 SCU");Ask("remove gold");
            Ask("I'm at Lorville");Ask("anything closer");Ask("use my current location");
            Ask("clear cargo");Ask("Hey Pip I have 100 SCU of RMC where's the best place to sell it right now?");
            Ask("I paid 550,000 total");Ask("How much profit?");Ask("what about gold?");Ask("where's the closest place to sell construction materials");

            var convo=new TradeBook();
            TradeReply Turn(string words)=>convo.Ask(db,words,null,now);
            var missing=Turn("Where's the closest place to sell RMC?");
            Assert(missing.Rows.Length==0&&missing.Text.Contains("starting"),"no fix must ask");
            Assert(Turn("Lorville").Rows.First().Port.City=="Lorville","bare location");
            Turn("I have 98 SCU");Turn("What's my profit?");
            var costed=Turn("five thousand").Rows[0];
            Assert(costed.Gross-costed.Margin==490000&&convo.Load[0].Units==98,"cost follow up");
            Assert(Turn("How about somewhere safer?").Rows.All(r=>r.Port.CityTrade),"cities");
            Assert(Turn("Highest price").Rows.First().Port.CityTrade,"keep constraints");
            Turn("Clear filters");Turn("avoid pyro");
            Assert(Turn("who pays the most?").Rows.All(r=>r.Port.System!="Pyro"),"avoid Pyro");
            Assert(Turn("what about Nyx?").Rows.All(r=>r.Port.System=="Nyx"),"system");
            Assert(Turn("clear filters").Rows.Length>0,"recover");
            Turn("new trip");Turn("64 SCU");Turn("gold");Assert(convo.Load.Single().Quantity==64,"bare cargo follow up");
            Turn("plus 30 SCU of R M C");
            Assert(convo.Load.Count==2&&convo.Load.Last().Units==30,"addition");
            Turn("remove gold");Assert(convo.Load.Single().Good.Code=="RMC","drop");
            Turn("new trip");Turn("I have 200 SCU of RMC");
            Turn("I paid 1.2 million total");Assert(convo.Load[0].UnitCost==6000,"total");
            Assert(Turn("what about in Orison?").Rows.All(r=>r.Port.City=="Orison"),"target city");
            Turn("clear filters");Turn("watch RMC above 99999");var w=convo.Target!;
            var qq=db.Buyers.Values.First(x=>x.ContainsKey(w.Good.Id));var original=qq[w.Good.Id];
            qq[w.Good.Id]=original with{Price=100000,Demand=9999,Updated=now.AddDays(-4)};
            Assert(convo.CheckWatch(db,now)==null,"stale quote alert");
            qq[w.Good.Id]=qq[w.Good.Id] with{Updated=now,Demand=15};
            Assert(convo.CheckWatch(db,now)==null,"short demand alert");
            qq[w.Good.Id]=qq[w.Good.Id] with{Demand=250};
            Assert(convo.CheckWatch(db,now)!=null&&convo.CheckWatch(db,now)==null,"one shot alert");
            qq[w.Good.Id]=original;
            byte[] Msg(int field,params byte[][] content){
                var payload=content.SelectMany(x=>x).ToArray();
                return new byte[]{(byte)(field*8+2),(byte)payload.Length}.Concat(payload).ToArray();
            }
            byte[] Place(string id,string name)=>Msg(1,Msg(1,System.Text.Encoding.UTF8.GetBytes(id)),Msg(2,System.Text.Encoding.UTF8.GetBytes(name)));
            var frame=Msg(1,new byte[]{8,1}).Concat(Msg(6,Msg(2,Msg(6,Place("Stanton","Stanton"),Place("Stanton2","Crusader"),Place("Stanton2City","Orison"))))).ToArray();
            var sample=Sample.Read(frame);
            Assert(db.Locate(sample.TradingFix) is {Label:"Orison",Orbit:59},"wire origin");
            Assert(db.Locate(null)==null&&db.Locate(new("Stanton","Stanton|unknown")) is {Orbit:0},"unknown orbit");
            Assert(db.Locate(new("Pyro","Pyro|Orison")) is {Orbit:0},"wrong system");
            var transfer=new TradeBook().Ask(db,"Where's the closest place to sell RMC?",sample.TradingFix,now);
            Assert(transfer.Rows.First().Port.City=="Orison","telemetry -> nearest");
            Assert(!TradeLanguage.Spoken("700,000").Contains(","),"spoken money");
            Assert(TradeLanguage.Normalize("one hundred and thirty two SCU of R M C")=="132 scu of rmc","numbers");
            Print("Follow-ups, cargo changes, ranking, watch thresholds and telemetry to nearest buyer passed.");
            MaterialChecks.Run(db,now,Print);
            Print("Loading speech grammar");
            var info=VoiceListener.English()??throw new Exception("English speech missing");
            using var speech=new SpeechRecognitionEngine(info);
            speech.MaxAlternates=5;
            PhraseBook.Build(null,out var map,out _);
            speech.LoadGrammar(PhraseBook.GrammarFor(map,info.Culture));
            speech.LoadGrammar(TradeSpeech.Build(info.Culture,false));speech.LoadGrammar(TradeSpeech.Build(info.Culture,true));
            Print("Speech grammars loaded");
            foreach(var phrase in new[]{"Pip mission report","Pip where's the closest place to sell R M C","where's the closest place to sell RMC","I've got one hundred S C U","what about somewhere safer","hey Pip I have one hundred S C U of R M C where's the best place to sell it right now","how far is it","I paid five thousand per unit","Pip I've got thirty two S C U of gold and eight S C U of copper","notify me when R M C hits eight thousand"}){
                var hit=speech.EmulateRecognize(phrase);
                Print(phrase+" -> "+(hit?.Grammar.Name??"FAILED"));Assert(hit!=null,"grammar: "+phrase);
            }
            foreach(var phrase in new[]{"Pip where can I sell lara night","Pip sell raw quantanium","no I meant Taranite","the second one","yes","neither","Pip who buys see mats","Pip who buys gold ore"}){
                Assert(speech.EmulateRecognize(phrase)!=null,"material grammar: "+phrase);
            }
            using var synth=new SpeechSynthesizer();
            foreach(var phrase in new[]{"Pip, where's the closest place to sell R M C?","What about somewhere safer?","I've got one hundred S C U.","Pip mission report",
                "Pip, where can I sell Lara night?","Pip, where can I sell Tara night?","Pip, who buys see mats?","Pip, where can I sell had a night?","Pip, who buys gold ore?","Pip, where can I sell Bex a light?"}){
                using var wav=new MemoryStream();synth.SetOutputToWaveStream(wav);synth.Speak(phrase);synth.SetOutputToNull();wav.Position=0;
                speech.SetInputToWaveStream(wav);var result=speech.Recognize(TimeSpan.FromSeconds(7));speech.SetInputToNull();
                Print($"Audio {phrase} -> {result?.Text} {result?.Confidence} {result?.Grammar.Name}");
                if(result!=null&&result.Grammar.Name=="Trade question"){
                    var hearing=TradeHearing.Read(result);
                    var sampleBook=new TradeBook();
                    var response=sampleBook.Ask(db,result.Text,sample.TradingFix,now,hearing);
                    Print($"Weak {string.Join("/",hearing.Uncertain)}, alternatives {string.Join(" | ",hearing.Alternatives)} => {response.Text} [{sampleBook.Summary}]");
                }
            }

            var app=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
            var win=new TradeDesk{ShowActivated=false,ShowInTaskbar=false,Opacity=0};
            win.Show();
            void Render(System.Windows.FrameworkElement panel,string filename){
                panel.UpdateLayout();
                var target=new System.Windows.Media.Imaging.RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                target.Render(panel);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(target));
                using var file=File.Create(Path.Combine(root,filename));
                png.Save(file);
            }
            void Frames(string filename){
                win.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                Render((System.Windows.FrameworkElement)win.Content,filename);
            }
            Frames("welcome.png");
            book=new TradeBook();
            var reply=Ask("Where’s the closest place to sell RMC?");
            win.Line("YOU","Where’s the closest place to sell RMC?");
            win.Answer(reply,book);
            reply=Ask("I've got 100 SCU");win.Line("YOU","I've got 100 SCU.");win.Answer(reply,book);
            Ask("Watch RMC above 10000");
            win.Info(book,book.From,"UEX   /   Checked 15:32","Mic on",true);
            Frames("desk.png");
            var bal=new Balloon(reply.Text,1,16,1,400,null,"UEX   /   Nearest\n"+reply.Panel,null);
            bal.Measure(new System.Windows.Size(405,600));bal.Arrange(new System.Windows.Rect(bal.DesiredSize));
            Render(bal,"panel.png");
            win.Close();
            Print("Trade desk render passed");
            using var engine=new TinySpeaker();
            var line=TradeLanguage.Spoken(reply.Text);
            Print(line);
            if(engine.Render(line,Delivery.Normal,72).Length<10000)throw new Exception("speech generation");
            Print("Relay price voice passed");
            Print("Done");return 0;
        }catch(Exception ex){Print(ex.ToString());return 1;}
    }
}
#endif
