using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ButtonKey=System.Windows.Input.Key;
using System.Windows.Media;
using static Pocket.TradeText;
namespace Pocket;

internal partial class TradeDesk:Window {
    internal event Action<string>? Asked;
    internal event Action? MicRequested,ResetRequested;
    static Brush Ink(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
    static TextBlock Label(string text,string color,double size=13,bool bold=false)=>new(){
        Text=text,Foreground=Ink(color),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    public TradeDesk(){
        InitializeComponent();
        Icon=Brand.Face;Face.Source=Brand.Face;
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-22);
        TitleBar.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==System.Windows.Input.MouseButtonState.Pressed)DragMove();};
        CloseDesk.Click+=(_,_)=>Close();MinDesk.Click+=(_,_)=>WindowState=WindowState.Minimized;
        NewTrip.Click+=(_,_)=>ResetRequested?.Invoke();Microphone.Click+=(_,_)=>MicRequested?.Invoke();
        StopWatch.Click+=(_,_)=>Send("Stop watching");
        RefreshFeed.Click+=(_,_)=>Send("Refresh prices");
        Prompt.TextChanged+=(_,_)=>PromptHint.Visibility=Prompt.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        OriginField.TextChanged+=(_,_)=>OriginHint.Visibility=OriginField.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        OriginField.KeyDown+=(_,e)=>{if(e.Key==ButtonKey.Enter){e.Handled=true;ChangeLocation();}};
        Set.Click+=(_,_)=>ChangeLocation();
        Live.Click+=(_,_)=>{OriginField.Clear();Send("Use my location");};
        Ask.Click+=(_,_)=>Submit();
        Prompt.KeyDown+=(_,e)=>{if(e.Key==ButtonKey.Enter){e.Handled=true;Submit();}};
        Loaded+=(_,_)=>Prompt.Focus();
        Welcome();
    }
    void Submit(){
        var q=Prompt.Text.Trim();
        if(q.Length==0){Prompt.Focus();return;}
        Prompt.Clear();Send(q);
    }
    void ChangeLocation(){
        if(OriginField.Text.Trim().Length==0){OriginField.Focus();return;}
        string next=OriginField.Text.Trim();OriginField.Clear();Send("I'm at "+next);
    }
    void Send(string text){Asked?.Invoke(text);Prompt.Focus();}
    public void Line(string who,string line){
        var row=new DockPanel{Margin=new Thickness(0,6,0,3)};
        var name=Label(who,who=="PIP"?"#75D9FF":"#9BB5CA",12,true);
        name.Width=58;name.VerticalAlignment=VerticalAlignment.Top;name.Margin=new Thickness(0,3,0,0);
        row.Children.Add(name);
        var words=Label(line,who=="PIP"?"#EBF6FF":"#B3C8D8",15);
        words.TextWrapping=TextWrapping.Wrap;words.LineHeight=22;
        row.Children.Add(words);
        Log.Children.Add(row);
        while(Log.Children.Count>20)Log.Children.RemoveAt(0);
        History.ScrollToBottom();
    }
    public void Welcome(){
        Log.Children.Clear();OriginField.Clear();Prompt.Clear();PromptHint.Text="Where’s the closest place to sell RMC?";
        Line("PIP","What are we hauling? Give me a material and I’ll check prices. Add the SCU count for a payout estimate.");
        Line("TIP","No ship link? Set your starting point above or say “I’m at Lorville”. Try “I have 32 SCU of RMC and 8 of gold” or “watch RMC above 8000”.");
        ShowRows(Array.Empty<Offer>(),0);Chips(false);
    }
    public void Info(TradeBook book,Origin? from,string feed,string mic,bool following){
        string origin=from is Origin pos?(book.Manual!=null?"Set   /   ":"Live   /   ")+pos.Label:"Enter city or station";
        OriginHint.Text=origin;OriginHint.ToolTip=origin;
        Source.Text=feed;Microphone.Content=mic;
        Guide.Text=following?"Listening for trade follow-ups   ·   Try “What about somewhere safer?” or “How much would I make?”":
            "Start with “Pip” by mic   ·   Follow up for 35 seconds   ·   New trip clears this session and its price watch";
        Manifest.Text=book.Load.Count==0?"Tell Pip what you’re hauling":book.Summary;
        Manifest.ToolTip=Manifest.Text;Filter.Text=book.Constraints;Filter.ToolTip=Filter.Text;
        WatchText.Text="Watching   /   "+book.WatchText+"   ·   30 min checks";
        Watching.Visibility=book.Target==null?Visibility.Collapsed:Visibility.Visible;
    }
    void Chips(bool loaded){
        Quick.Children.Clear();
        var prompts=loaded?new[]{("Closest","Anything closer?"),("Safer","Somewhere safer"),("Top price","Highest price"),("Demand","What's the demand?"),("All buyers","Clear filters")}:
            new[]{("Closest RMC","Where’s the closest place to sell RMC?"),("100 SCU of gold","I've got 100 SCU of gold"),("Mixed load","I have 32 SCU of RMC and 8 SCU of gold")};
        foreach(var (label,q) in prompts){
            var button=new Button{Content=label,ToolTip=q,Margin=new Thickness(0,0,6,0)};
            button.Click+=(_,_)=>Send(q);Quick.Children.Add(button);
        }
    }
    public void Answer(TradeReply reply,TradeBook book){
        Line("PIP",reply.Text);Chips(book.Load.Count>0);
        if(reply.List||book.Last.Length==0||book.Load.Count==0)ShowRows(reply.Rows,reply.Selected);
        if(book.Load.Count>0)PromptHint.Text="Try “I paid 5,000 per SCU” or “Is it worth the trip?”";
        else PromptHint.Text="Where’s the closest place to sell RMC?";
    }
    public void ShowRows(Offer[] rows,int active){
        Rankings.Children.Clear();
        if(rows.Length==0){
            Scope.Text="Community reports   /   Prices can change";
            var intro=new StackPanel();
            intro.Children.Add(Label("Compare up to three terminals","#C6E6F6",16,true));
            var sub=Label("Price per SCU    /    Estimated demand    /    Orbital distance    /    Report age","#9CBBD0");
            sub.Margin=new Thickness(0,7,0,0);intro.Children.Add(sub);
            Rankings.Children.Add(new Border{Background=Ink("#102435"),Padding=new Thickness(18,20,12,20),CornerRadius=new CornerRadius(4),Child=intro});
            Footnote.Text="Only public UEX tables are downloaded. Your location and cargo stay on this PC.";return;
        }
        Scope.Text=(rows[0].PerUnit?"Price per SCU":"Estimated gross for the whole load")+"   /   Select a row to ask about it";
        for(int i=0;i<rows.Length;i++){
            var quote=rows[i];bool current=i==active;int n=i+1;
            var grid=new Grid{Margin=new Thickness(12,0,12,0)};
            foreach(double width in new[]{32,2.25,1.65,1.63,1.48})
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,width==32?GridUnitType.Pixel:GridUnitType.Star)});
            var rank=Label($"0{n}",current?"#7BDFFF":"#7799B0",14,true);grid.Children.Add(rank);
            void Cell(int index,string title,string subtitle,string color="#E8F4FC",string muted="#A2BDD0"){
                var block=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0)};
                block.Children.Add(Label(title,color,14,true));
                block.Children.Add(Label(subtitle,muted,12));
                Grid.SetColumn(block,index);grid.Children.Add(block);
            }
            Cell(1,quote.Port.Name,quote.Port.System+(quote.Risk!=""?"  ·  "+quote.Risk:""));
            string line=quote.Margin is decimal delta?(delta>=0?"Profit ":"Loss ")+Money(Math.Abs(delta)):quote.Quotes.Length==1?Money(quote.Quotes[0].Price)+" / SCU":"Mixed cargo";
            Cell(2,quote.Value,quote.PerUnit&&quote.Margin==null?"Per unit":line,"#8CE6FF");
            Cell(3,quote.Range,quote.Time==""?(quote.GM==0?"Local leg unknown":"No time estimate"):quote.Time.Replace("about ","").Replace("minutes","min")+" est.");
            string demand=quote.Quotes.Length>1?quote.Demand:quote.Quotes[0].Demand>0?Money(quote.Quotes[0].Demand)+" SCU est.":"Unconfirmed";
            Cell(4,demand,"Report   "+Age(quote.Age),quote.Full?"#92E7CA":"#FFCA88",quote.Old?"#FFCA88":"#A2BDD0");
            var button=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=grid,
                Background=Ink(current?"#173C54":"#102536"),Height=54,Padding=new Thickness(0),Margin=new Thickness(0,0,0,3),
                ToolTip=quote.Details+"\n"+quote.Demand+"   ·   "+quote.AgeText+"   ·   "+quote.Range};
            button.SizeChanged+=(_,_)=>grid.Width=Math.Max(0,button.ActualWidth-28);
            button.Click+=(_,_)=>Send("Option "+n);
            Rankings.Children.Add(button);
        }
        Footnote.Text="UEX demand is forecast. Flight estimates assume 0.15 GM/s + 4 min per crossing, excluding takeoff and landing.";
        if(active<rows.Length)Footnote.ToolTip=rows[active].Details;
    }
}
