using System;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows;

namespace Pocket;
sealed partial class Pet {
    readonly MarketSource market=new();
    TradeBook cargo=new();
    TradeDesk? desk;
    LocalFix? tradingFix;
    LocalFix? FreshFix=>phase==Stage.Online&&b.InFlight&&b.Now-lastRoute<2.5?tradingFix:null;
    double followUntil,nextMarketCheck=double.PositiveInfinity,nextInfo;
    bool marketBusy,marketClosed,checkingTarget;
    int tradeEpoch,tradeQueued;
    readonly SemaphoreSlim turns=new(1);
    TradeReply? waitingAlert;
    double alertExpires;
    internal void ShowTrade(){
        if(desk!=null){if(desk.WindowState==WindowState.Minimized)desk.WindowState=WindowState.Normal;desk.Activate();return;}
        var w=desk=new TradeDesk();
        w.Asked+=AskTrade;
        w.ResetRequested+=NewTrip;
        w.MicRequested+=()=>{ShowPreferences();preferences?.SelectMic();};
        w.Closed+=(_,_)=>desk=null;
        if(cargo.Load.Count>0){
            w.Log.Children.Clear();
            w.Answer(new("I still have your load. What else should I check?",cargo.Last,cargo.Selected),cargo);
        }
        TradeInfo();w.Show();
    }
    void NewTrip(){
        tradeEpoch++;cargo=new();followUntil=0;waitingAlert=null;
        nextMarketCheck=double.PositiveInfinity;
        if(detail?.StartsWith("UEX   ")==true)Dismiss(true);
        desk?.Welcome();TradeInfo();
    }
    void ShutdownTrade(){
        marketClosed=true;tradeEpoch++;market.Dispose();desk?.Close();
    }
    void TradeInfo(){
        if(desk==null)return;
        string marketStatus=marketBusy?"Loading UEX…":market.Offline?market.Current==null?"UEX unavailable":"Offline   /   Saved quotes":
            market.Current is Market data?"UEX   /   Checked "+data.Fetched.ToLocalTime().ToString("HH:mm"):"UEX   /   On demand";
        string mic=listener==null?"Mic off":listener.Active?followUntil>b.Now?"Listening":"Mic on":"Check mic";
        desk.Info(cargo,cargo.Manual??market.Current?.Locate(FreshFix),marketStatus,mic,listener?.Active==true&&followUntil>b.Now);
    }
    void HearTrade(string text,bool bare,TradeHearing hearing){
        if(!p.VoiceCommands||listener==null||replacing||talkback.IgnoreEcho||marketClosed)return;
        if(bare&&b.Now>=followUntil){
            // A complete trading question can also be addressed directly to an active desk.
            if(desk?.IsActive!=true||!TradeText.Key(text).Has("sell|buyer|whos buying|offload"))return;
        }
        if(!bare)text=Regex.Replace(text,@"^(?:(?:hey|okay) )?pip\s+","",RegexOptions.IgnoreCase);
        if(text.Has("open trade desk|open trading|show trade desk")){ShowTrade();return;}
        if((!IsVisible||b.M.Speech==Talk.Off)&&desk==null)return;
        if(TradeMaterials.Confirmation(TradeLanguage.Normalize(text))&&!cargo.AwaitingMaterial(DateTimeOffset.UtcNow))return;
        heard="Trade question";AskTrade(text,hearing);
    }
    void SpeakTrade(TradeReply reply){
        if(!IsVisible||art.Moving||menu.Visible||b.M.Speech==Talk.Off||replacing||
            speech.Priority>=3&&b.Now<speech.Until||route?.Final==true)return;
        speaking=null;speech.Priority=1;speech.Until=b.Now+Math.Clamp(5+reply.Text.Length/17d,7,15);
        ScheduleAside();
        string details=reply.Rows.Length>0?"UEX   /   "+cargo.Constraints+"\n"+reply.Panel:"UEX   /   TRADE DESK";
        Say(reply.Text,details);
        ReadLine(TradeLanguage.Spoken(reply.Text));
    }
    void AskTrade(string question)=>AskTrade(question,null);
    async void AskTrade(string question,TradeHearing? hearing){
        if(marketClosed||string.IsNullOrWhiteSpace(question)||tradeQueued>=4)return;
        var normalized=TradeLanguage.Normalize(question);
        if(normalized.Has("new trip|clear everything|reset trade|clear conversation|forget everything")){
            NewTrip();return;
        }
        int epoch=tradeEpoch;
        tradeQueued++;await turns.WaitAsync();
        try{
            if(marketClosed||tradeEpoch!=epoch)return;
            desk?.Line("YOU",question);
            bool cancel=normalized.Has("stop watching|cancel the alert|clear watch|stop monitoring");
            bool refresh=normalized.Has("refresh|update prices");
            marketBusy=true;TradeInfo();
            var db=cancel?market.Current:await market.Load(refresh);
            if(marketClosed||tradeEpoch!=epoch)return;
            TradeReply answer;
            Watch? previous=cargo.Target;
            if(db==null)answer=new("I can’t reach UEX. Try again in a minute.",Array.Empty<Offer>());
            else{
                answer=cargo.Ask(db,question,FreshFix,DateTimeOffset.UtcNow,hearing);
                if(market.Offline&&answer.Rows.Length>0)answer=answer with{Text="Offline, using older prices. "+answer.Text};
                if(previous!=cargo.Target)nextMarketCheck=cargo.Target==null?double.PositiveInfinity:b.Now+1800;
            }
            if(cancel)waitingAlert=null;
            followUntil=listener?.Active==true?b.Now+35:0;
            if(answer.Text.StartsWith("Where are you starting",StringComparison.Ordinal)&&b.M.PilotName.Length>0)
                answer=answer with{Text=b.M.Address("Where are you starting from, {name}? I need a city, station or planet.")};
            desk?.Answer(answer,cargo);SpeakTrade(answer);
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            if(!marketClosed){
                var fallback=new TradeReply("I missed that. Could you ask me a shorter question?",Array.Empty<Offer>());
                desk?.Line("PIP",fallback.Text);SpeakTrade(fallback);
            }
        }finally{tradeQueued--;marketBusy=false;turns.Release();TradeInfo();}
    }
    void TickTrade(double now){
        if(test||marketClosed||now<nextInfo)return;
        nextInfo=now+.8;
        if(tradingFix!=null&&now-lastRoute>=2.5)tradingFix=null;
        if(!marketBusy&&market.Current is Market data&&cargo.Rebase(data,FreshFix,DateTimeOffset.UtcNow)){
            desk?.ShowRows(cargo.Last,cargo.Selected);
            if(detail?.StartsWith("UEX   ")==true&&detail.Contains('\n'))Dismiss(true);
        }
        TradeInfo();
        if(!checkingTarget&&!marketBusy&&cargo.Target!=null&&now>=nextMarketCheck)PollPrice();
        if(waitingAlert!=null){
            if(now>alertExpires)waitingAlert=null;
            else if(IsVisible&&b.M.Speech!=Talk.Off&&!menu.Visible&&!art.Moving&&route?.Final!=true&&
                    now>speech.Until&&now>quietUntil&&!talkback.Active){
                SpeakTrade(waitingAlert);waitingAlert=null;
            }
        }
    }
    async void PollPrice(){
        checkingTarget=true;nextMarketCheck=b.Now+1800;
        var expected=cargo.Target;int epoch=tradeEpoch;
        try{
            var db=await market.Load(true);
            if(db==null||market.Offline||marketClosed||tradeEpoch!=epoch||expected!=cargo.Target)return;
            if(cargo.CheckWatch(db,DateTimeOffset.UtcNow) is TradeReply result){
                desk?.Line("PIP",result.Text);
                waitingAlert=result;alertExpires=b.Now+120;
            }
        }finally{checkingTarget=false;}
    }
}
