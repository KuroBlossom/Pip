using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using PipCommunity;
using VisitPlace=PipCommunity.Place;

namespace Pocket;
sealed partial class Pet {
    CommunityClient community;
    readonly CommunitySpeech visits=new();
    CommunityWindow? communityWindow;
    double pollAt, communityAt, stableSince;
    string? arrived;
    readonly Dictionary<string,double> announced=new();
    bool communityClosed;
    internal void ShowCommunity(){
        if(communityWindow!=null){
            if(communityWindow.WindowState==WindowState.Minimized)communityWindow.WindowState=WindowState.Normal;
            communityWindow.Activate();return;
        }
        var w=communityWindow=new CommunityWindow(community);
        w.Closed+=(_,_)=>communityWindow=null;
        w.Changed+=()=>{
            visits.Clear();announced.Clear();arrived=null;
            if(community.Enabled)_=RequestCommunity();
        };
        w.RefreshRequested+=()=>_=RequestCommunity();
        w.VisitRequested+=place=>{visits.Clear();_=RequestCommunity(place);};
        if(test){w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;}
        w.Show();
        if(community.Enabled&&!community.Current&&!community.Busy)_=RequestCommunity();
    }
    void ShutdownCommunity(){
        communityClosed=true;communityWindow?.Close();_=community.DisposeAsync();
    }
    async Task<bool> RequestCommunity(VisitPlace? place=null){
        if(communityClosed||!community.Enabled||community.Busy)return false;
        var sync=community.Sync(place);
        communityWindow?.Draw();
        bool ok=await sync;
        if(communityClosed)return false;
        pollAt=b.Now+45;
        communityWindow?.Draw(place!=null&&ok?VisitResult(place):null);
        return ok;
    }
    string VisitResult(VisitPlace place)=>community.Board?.Duplicate==true?
        "Your visit to "+place.Name+" already counts.":"Visit to "+place.Name+" logged.";
    bool CanReply()=>IsVisible&&!art.Moving&&!menu.Visible&&b.M.Speech!=Talk.Off&&!replacing&&
        !(speech.Priority>=3&&b.Now<speech.Until)&&route?.Final!=true;
    void CommunityReply(string text){
        if(communityClosed)return;
        communityWindow?.Feedback(text);
        if(!CanReply())return;
        speaking=null;speech.Priority=1;speech.Until=b.Now+Math.Clamp(5+text.Length/16d,7,15);
        ScheduleAside();Say(text,null);ReadLine(text);
    }
    async void HearCommunity(string raw,bool bare,TradeHearing hearing){
        if(!p.VoiceCommands||listener==null||replacing||talkback.IgnoreEcho||communityClosed)return;
        if(bare&&!visits.Pending){
            if(b.Now<followUntil)HearTrade(raw,true,hearing);
            return;
        }
        if(!CanReply()&&communityWindow==null){visits.Clear();return;}
        var turn=visits.Parse(raw,bare);
        if(turn==null)return;
        followUntil=0;
        if(turn.Action==CommunityAction.Open){ShowCommunity();return;}
        if(!community.Enabled){visits.Clear();CommunityReply("Open Community in my menu to turn on check-ins.");return;}
        if(turn.Action==CommunityAction.Say){CommunityReply(turn.Text);return;}
        if(community.Busy){CommunityReply("I’m refreshing the board. Try again in a moment.");return;}
        if(turn.Action==CommunityAction.Submit&&turn.Place is VisitPlace selected){
            if(await RequestCommunity(selected))CommunityReply(VisitResult(selected));
            else CommunityReply(community.Problem??"Couldn’t confirm your visit.");
            return;
        }
        // Fetch the whole board regardless of question. A local fix never chooses a write or endpoint.
        if(!await RequestCommunity()||!community.Current){CommunityReply("I can’t get a fresh count right now.");return;}
        CommunityReply(AnswerCommunity(turn,community.Board!,FreshFix));
    }
    internal static string AnswerCommunity(CommunityTurn turn,Snapshot board,LocalFix? local){
        return turn.Action switch{
            CommunityAction.Rank=>ActivityReport.Busiest(board,turn.Text,turn.Window),
            CommunityAction.Area=>ActivityReport.At(board,turn.Text,x=>Places.In(x,turn.Text)),
            CommunityAction.At when turn.Place!=null=>ActivityReport.At(board,turn.Place.Name,x=>x.Id==turn.Place.Id),
            CommunityAction.Here when Places.Around(local) is VisitPlace spot=>ActivityReport.At(board,spot.Name,x=>x.Id==spot.Id),
            _=>"I can’t place us. Ask me about a station by name."
        };
    }
    void TickCommunity(double now){
        if(communityClosed||!community.Enabled||now<communityAt)return;
        communityAt=now+1;
        community.Prune();
        if(!test&&now>=pollAt&&!community.Busy)_=RequestCommunity();
        if(communityWindow!=null&&community.Board!=null&&!community.Current)communityWindow.Draw();
        if(!community.Notices||b.M.Speech!=Talk.Verbose){arrived=null;return;}
        var place=Places.Around(FreshFix);
        if(place?.Id!=arrived){arrived=place?.Id;stableSince=now;return;}
        if(place==null||now-stableSince<5||now-stableSince>60||!community.Current||
            !CanReply()||now<speech.Until||visits.Pending||now<followUntil||
            announced.TryGetValue(place.Id,out var previous)&&now-previous<900)return;
        var row=community.Board!.Rows.FirstOrDefault(x=>x.Place==place.Id);
        if(row==null||row.Visits<(community.Recent(place.Id)?2:1))return;
        announced[place.Id]=now;
        CommunityReply(ActivityReport.At(community.Board,place.Name,x=>x.Id==place.Id));
    }
}
