#if TESTING
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Pocket;
sealed partial class Pet{
    internal async Task CheckTradeDesk(){
        if(!test)throw new InvalidOperationException();
        ShowTrade();var w=desk!;
        w.Opacity=0;w.ShowInTaskbar=false;
        async Task Click(Button btn){
            btn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            for(int i=0;tradeQueued>0&&i<360;i++)await Task.Delay(100);
            if(tradeQueued!=0)throw new Exception("Trade request did not finish");
        }
        async Task SayInDesk(string words){w.Prompt.Text=words;await Click(w.Ask);}
        await SayInDesk("Where's the closest place to sell RMC?");
        if(market.Current==null||cargo.Last.Length!=0||cargo.Load.Single().Good.Code!="RMC")throw new Exception("Market or missing telemetry");
        await SayInDesk("Orison");
        if(cargo.Last[0].Port.City!="Orison"||w.Rankings.Children.Count!=3)throw new Exception("Origin");
        await SayInDesk("I've got 100 SCU");
        if(cargo.Load[0].Units!=100||cargo.Last[0].Gross!=cargo.Last[0].Quotes[0].Price*100||detail?.Contains("UEX")!=true)throw new Exception("HUD or quantity");
        await Click((Button)w.Rankings.Children[1]);
        if(cargo.Selected!=1)throw new Exception("Option selection");
        await SayInDesk("How far is that?");
        if(cargo.Selected!=1)throw new Exception("Option follow-up");
        await SayInDesk("Watch RMC above 1000000");
        if(cargo.Target==null||!w.Watching.IsVisible)throw new Exception("Watch");
        await Click(w.StopWatch);
        if(cargo.Target!=null)throw new Exception("Cancel");
        await SayInDesk("Where's the closest place to sell 24 SCU of aranite?");
        if(!cargo.AwaitingMaterial(DateTimeOffset.UtcNow)||cargo.Load[0].Units!=100)throw new Exception("Clarification");
        await SayInDesk("I meant Laranite");
        if(cargo.Load.Single() is not {Quantity:24,Good.Code:"LARA"}||cargo.Mode!=SortTrade.Nearest)
            throw new Exception("Corrected material");
        await Click(w.NewTrip);
        if(cargo.Load.Count!=0||cargo.Manual!=null||w.Log.Children.Count!=2)throw new Exception("Reset");
        w.Close();
    }
}
#endif
