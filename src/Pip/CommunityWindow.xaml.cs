using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PipCommunity;

namespace Pocket;
internal sealed partial class CommunityWindow:Window {
    readonly CommunityClient client;
    bool history;
    int sort;
    string kind="";
    Place? chosen;
    public event Action? Changed,RefreshRequested;
    public event Action<Place>? VisitRequested;
    static readonly Brush Sky=Ink("#72DCFA"),Sub=Ink("#A4BDD0"),Card=Ink("#132C40"),Night=Ink("#091521"),White=Ink("#F1F8FF");
    static Brush Ink(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
    static Visibility ShowIf(bool yes)=>yes?Visibility.Visible:Visibility.Collapsed;
    static void SelectButton(Button button,bool selected){
        button.Background=selected?Sky:Card;
        button.Foreground=selected?Night:White;
    }
    internal CommunityWindow(CommunityClient client){
        this.client=client;
        InitializeComponent();Icon=Brand.Face;Face.Source=Brand.Face;
        Height=Math.Max(MinHeight,Math.Min(Height,SystemParameters.WorkArea.Height-20));
        Server.Text=client.Host;Server.ToolTip=client.Host;
        Intro.Text=client.Local?"Try check-ins on this PC. Start the local server to see visits here. Other pilots won’t see them.":
            "Everyone using this server can see visit counts. The host also sees your network address. Only join a server you trust.";
        TitleBar.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
        CloseButton.Click+=(_,_)=>Close();MinButton.Click+=(_,_)=>WindowState=WindowState.Minimized;
        Enable.Click+=(_,_)=>{client.Enable();Draw();Changed?.Invoke();};
        Disconnect.Click+=(_,_)=>{
            if(client.Disable()){Search.Clear();Feedback("");history=false;sort=0;kind="";Changed?.Invoke();}
            Draw();
        };
        Notices.Click+=(_,_)=>{client.SetNotices(Notices.IsChecked==true);Draw();};
        Refresh.Click+=(_,_)=>RefreshRequested?.Invoke();
        Recent.Click+=(_,_)=>{history=false;sort=0;Draw();};
        History.Click+=(_,_)=>{history=true;sort=4;Draw();};
        foreach(string label in new[]{"All","Stations","Cities","Outposts"}){
            var k=label switch{"Stations"=>"Station","Cities"=>"City","Outposts"=>"Outpost",_=>""};
            var button=new Button{Content=label,Tag=k,Margin=new Thickness(5,0,0,0)};
            button.Click+=(_,_)=>{kind=k;Draw();};
            Category.Children.Add(button);
        }
        Search.TextChanged+=(_,_)=>FindMatches();
        Search.GotKeyboardFocus+=(_,_)=>{if(chosen==null)FindMatches();};
        Search.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape)Choices.IsOpen=false;
            else if((e.Key==Key.Down||e.Key==Key.Enter)&&Choices.IsOpen&&Matches.Children.Count>0){
                if(Matches.Children[0] is Button item){
                    e.Handled=true;
                    if(e.Key==Key.Down)item.Focus();
                    else if(item.Tag is Place place)Choose(place);
                }
            }
        };
        Submit.Click+=(_,_)=>{if(chosen!=null&&client.Enabled&&!client.Busy)VisitRequested?.Invoke(chosen);};
        Draw();
    }
    void FindMatches(){
        chosen=null;Submit.IsEnabled=false;
        string query=Search.Text.Trim();
        Hint.Visibility=ShowIf(query=="");Matches.Children.Clear();
        if(query==""){Choices.IsOpen=false;return;}
        foreach(var place in Places.Resolve(query,true).Take(6)){
            var match=new Button{Tag=place,Content=place.Name+"     "+place.SystemName,Padding=new Thickness(12,8,12,8)};
            match.Click+=(_,_)=>Choose(place);
            Matches.Children.Add(match);
        }
        if(Matches.Children.Count==0)Matches.Children.Add(new TextBlock{Text="No matching locations",Foreground=Sub,Margin=new Thickness(12)});
        Choices.IsOpen=IsVisible&&Search.IsKeyboardFocusWithin;
    }
    void Choose(Place place){
        Search.Text=place.Name;chosen=place;Choices.IsOpen=false;
        Submit.IsEnabled=client.Enabled&&!client.Busy;
        Feedback("Ready to log "+place.Name+" in "+place.SystemName+".");
        Submit.Focus();
    }
    public void Feedback(string text)=>Message.Text=text;
    static void SetupColumns(Grid grid){
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for(int i=0;i<4;i++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(76)});
    }
    static void Add(Grid grid,FrameworkElement element,int column){
        Grid.SetColumn(element,column);grid.Children.Add(element);
    }
    static TextBlock Label(string text,Brush color,double size=14,bool center=false)=>new(){
        Text=text,ToolTip=text,Foreground=color,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,
        VerticalAlignment=VerticalAlignment.Center,TextAlignment=center?TextAlignment.Center:TextAlignment.Left};
    void Header(){
        Columns.Children.Clear();SetupColumns(Columns);
        var title=Label("Location",Sub,13);title.Margin=new Thickness(12,0,0,0);Add(Columns,title,0);
        string[] heads=history?new[]{"Today","7 days","30 days","All time"}:new[]{"5 min","15 min","30 min","Last visit"};
        for(int i=1;i<=4;i++){
            int n=i;
            var button=new Button{Content=heads[i-1],Background=Brushes.Transparent,Padding=new Thickness(0),
                Foreground=sort==i?Sky:Sub,ToolTip="Sort by "+heads[i-1].ToLowerInvariant()};
            button.Click+=(_,_)=>{sort=n;Draw();};
            Add(Columns,button,i);
        }
    }
    void Row(Place p,string[] cells){
        var grid=new Grid{Height=54,Background=Rows.Children.Count%2==0?Ink("#0C1D2C"):Brushes.Transparent};
        SetupColumns(grid);
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,4,0)};
        var name=Label(p.Name,White,15);name.FontWeight=FontWeights.SemiBold;
        stack.Children.Add(name);
        stack.Children.Add(Label(string.Join("   ",new[]{p.SystemName,p.Planet,p.Moon,p.Kind}.Where(v=>v!="")),Sub,12));
        Add(grid,stack,0);
        for(int i=1;i<=4;i++)Add(grid,Label(cells[i-1],sort==i||sort==0&&i==3?Sky:White,14,true),i);
        Rows.Children.Add(grid);
    }
    void DrawTrend(Snapshot board){
        Days.Children.Clear();
        var today=DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(board.Now).UtcDateTime);
        var max=Math.Max(1,board.Days.Select(d=>d.Visits).DefaultIfEmpty(0).Max());
        for(int i=29;i>=0;i--){
            var day=today.AddDays(-i);
            int count=board.Days.FirstOrDefault(d=>d.Date==day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))?.Visits??0;
            var bar=new Border{Background=count==0?Ink("#284258"):i==0?Sky:Ink("#378CB4"),
                CornerRadius=new CornerRadius(2),Height=Math.Max(2,46.0*count/max),VerticalAlignment=VerticalAlignment.Bottom};
            Days.Children.Add(new Border{Background=Brushes.Transparent,Padding=new Thickness(2,0,2,0),Child=bar,
                ToolTip=day.ToString("MMM d")+"   "+count+" visits"});
        }
    }
    internal void Draw(string? result=null){
        bool on=client.Enabled;
        Welcome.Visibility=ShowIf(!on);
        Refresh.Visibility=Disconnect.Visibility=Panel.Visibility=Entry.Visibility=ShowIf(on);
        Enable.IsEnabled=!client.BadConfig;
        Refresh.IsEnabled=Notices.IsEnabled=Disconnect.IsEnabled=!client.Busy;
        Notices.IsChecked=client.Notices;
        if(result!=null)Search.Clear();
        Submit.IsEnabled=on&&chosen!=null&&!client.Busy;
        Feedback(result??(client.Busy?"Refreshing…":client.Problem??(!on?"Community is off.":chosen!=null?
            "Ready to log "+chosen.Name+" in "+chosen.SystemName+".":"Try saying “Pip, what’s the busiest station right now?”")));
        SelectButton(Recent,!history);SelectButton(History,history);
        foreach(Button btn in Category.Children)SelectButton(btn,(string)btn.Tag==kind);
        Header();Rows.Children.Clear();Days.Children.Clear();
        Summary.Text=history?"Visit history":"Recent activity";Updated.Text="";
        Trend.Visibility=Visibility.Collapsed;
        Caption.Text=history?"Days start at midnight UTC. Click a heading to sort.":sort==0?
            "Newer visits count more in this ranking. Check-ins don’t show who’s still there.":
            "Sorted by the highlighted column. Choose Recent to rank by activity.";
        Empty.Text=client.Busy?"Checking visits…":"No current data. Refresh to try again.";
        if(!on||!client.Current||client.Board is not Snapshot board)return;
        Updated.Text="Updated "+DateTimeOffset.FromUnixTimeSeconds(board.Now).ToLocalTime().ToString("HH:mm:ss");
        long count;
        string period;
        if(history){
            Trend.Visibility=Visibility.Visible;DrawTrend(board);
            int Value(HistoryRow row)=>sort switch{1=>row.Day,2=>row.Week,3=>row.Month,_=>row.Total};
            var data=board.History.Where(h=>(kind==""||Place.All[h.Place].Kind==kind)&&Value(h)>0)
                .OrderByDescending(Value).ThenBy(h=>Place.All[h.Place].Name).ToArray();
            count=data.Sum(h=>(long)Value(h));period=sort switch{1=>"today",2=>"in 7 days",3=>"in 30 days",_=>"all time"};
            foreach(var h in data)Row(Place.All[h.Place],new[]{h.Day.ToString(),h.Week.ToString(),h.Month.ToString(),h.Total.ToString()});
        }else{
            var data=ActivityReport.Rank(board,kind,sort switch{1=>5,2=>15,3=>30,_=>0});
            if(sort==4)data=data.OrderByDescending(r=>r.Latest).ToArray();
            count=data.Sum(h=>sort==1?h.Last5:sort==2?h.Last15:h.Visits);period="in the last "+(sort==1?5:sort==2?15:30)+" minutes";
            foreach(var r in data)Row(Place.All[r.Place],new[]{r.Last5.ToString(),r.Last15.ToString(),r.Visits.ToString(),
                DateTimeOffset.FromUnixTimeSeconds(r.Latest).ToLocalTime().ToString("HH:mm")});
        }
        Summary.Text=count+(count==1?" visit ":" visits ")+period;
        Empty.Text=count>0?"":history?"No visits in this period.":"No recent visits here.";
    }
}
