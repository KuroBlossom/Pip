using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Pocket;
internal partial class Preferences {
    Accessory draft;
    readonly DispatcherTimer motion=new(){Interval=TimeSpan.FromMilliseconds(45)};
    readonly Stopwatch sampleTime=new();
    readonly Portrait[] miniatures=new Portrait[Reward.All.Length];
    readonly TextBlock[] badges=new TextBlock[Reward.All.Length];
    Portrait sample=null!;
    Reward? Picked=>NoAccessory.IsChecked==true?null:Reward.All[Index(Rack)];
    static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(133,220,255));
    static readonly Brush Muted=new SolidColorBrush(Color.FromRgb(165,188,211));
    static readonly Brush QuietButton=new SolidColorBrush(Color.FromRgb(33,63,84));
    static readonly Brush ButtonText=new SolidColorBrush(Color.FromRgb(4,32,51));
    void BuildCollection(){
        draft=pilot.Worn;
        face.PreviewAccessory=draft;
        portraitModel.Current.Seed=pilot.Seed;
        portraitModel.Current.Spunk=pilot.Spunk;
        sample=new Portrait(new Brain(portraitModel)){Width=176,Height=121,IsHitTestVisible=false};
        TryOn.Content=sample;
        motion.Tick+=(_,_)=>AnimateSample();
        Closed+=(_,_)=>motion.Stop();
        Browse.Click+=(_,_)=>ViewCollection(true);
        BackToFace.Click+=(_,_)=>ViewCollection(false);
        Wear.Click+=(_,_)=>{
            if(Picked is Reward item)ChooseItem(item.Id);
        };
        ClearItem.Click+=(_,_)=>NoAccessory.IsChecked=true;
        NoAccessory.Checked+=(_,_)=>{
            sample.PreviewAccessory=Accessory.None;
            sampleTime.Restart();AnimateSample();
            ChooseItem(Accessory.None);
        };
        Populate(Rack,Reward.All.Select(r=>r.Name).ToArray(),i=>{
            sample.PreviewAccessory=Reward.All[i].Id;
            sampleTime.Restart();AnimateSample();RefreshCollection();
        });
        for(int i=0;i<Reward.All.Length;i++){
            var item=Reward.All[i];
            var card=(RadioButton)Rack.Children[i];
            card.Margin=new Thickness(0,0,8,8);
            card.Height=98;
            var panel=new Grid{Width=148,Height=84};
            var icon=miniatures[i]=new Portrait(new Brain(portraitModel)){
                PreviewAccessory=item.Id,IsHitTestVisible=false,Width=92,Height=65,
                VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
            icon.B.Expression=Face.Calm;icon.B.Now=.8;
            panel.Children.Add(icon);
            panel.Children.Add(new TextBlock{Text=item.Name,FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,1)});
            badges[i]=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=12,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,5,1,0)};
            panel.Children.Add(badges[i]);card.Content=panel;
        }
        ShowSelection();
    }
    void ShowSelection(){
        int index=Array.FindIndex(Reward.All,r=>r.Id==draft);
        if(index<0)NoAccessory.IsChecked=true;
        else Select(Rack,index);
    }
    void AnimateSample(){
        var time=sampleTime.Elapsed.TotalSeconds;
        sample.B.Now=time;
        double moment=time%12;
        sample.B.Expression=moment switch{
            <1.5=>Face.Curious,<4=>Face.Calm,<5.4=>Face.Wink,<8=>Face.Calm,<9.9=>Face.Snug,_=>Face.Calm
        };
        sample.B.Since=time-moment+(moment switch{<1.5=>0,<4=>1.5,<5.4=>4,<8=>5.4,<9.9=>8,_=>9.9});
        sample.LookX=.35*Math.Sin(time*1.8);
        sample.InvalidateVisual();
    }
    void RedrawGear(){
        sample.InvalidateVisual();
        foreach(var tile in miniatures)tile.InvalidateVisual();
    }
    void ViewCollection(bool show){
        Closet.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        FaceControls.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        Viewport.ScrollToTop();
        if(show){
            sampleTime.Restart();
            ShowSelection();
            AnimateSample();RedrawGear();RefreshCollection();motion.Start();
        }else motion.Stop();
    }
    void ChooseItem(Accessory chosen){
        if(!pilot.Owns(chosen))return;
        draft=chosen;face.PreviewAccessory=chosen;face.InvalidateVisual();
        RefreshCollection();
    }
    void RefreshCollection(){
        int earned=Reward.All.Count(r=>pilot.Owns(r.Id));
        Owned.Text=earned+" of "+Reward.All.Length+" earned";
        Wearing.Text=Reward.Title(draft);
        ClearItem.Visibility=draft==Accessory.None?Visibility.Collapsed:Visibility.Visible;
        if(Closet.Visibility!=Visibility.Visible)return;
        int minutes=(int)(pilot.CompanySeconds/60);
        Collection.Text=$"{minutes/60}h {minutes%60:00}m together     {pilot.Bond}";
        for(int i=0;i<miniatures.Length;i++){
            var item=Reward.All[i];
            bool owned=pilot.Owns(item.Id),selected=item.Id==draft;
            miniatures[i].Opacity=owned?1:.56;
            badges[i].Text=selected?"\uE73E":owned?"":"\uE72E";
            badges[i].Foreground=owned?Blue:Muted;
            var card=(RadioButton)Rack.Children[i];
            string state=selected?"Selected":owned?"Earned":item.Requirements(pilot);
            card.ToolTip=state;
            AutomationProperties.SetHelpText(card,state);
        }
        Draft.Text="Selected     "+Reward.Title(draft);
        var preview=Picked;
        if(preview==null){
            ItemName.Text="No accessory";
            Goal.Text=pilot.Worn==Accessory.None?"":"Save settings to remove it.";
            Wear.Visibility=Visibility.Collapsed;
            Wear.IsEnabled=false;
            return;
        }
        Wear.Visibility=Visibility.Visible;
        bool ready=pilot.Owns(preview.Id),chosen=preview.Id==draft;
        ItemName.Text=preview.Name;
        Goal.Text=chosen?(draft==pilot.Worn?"Pip is wearing this.":"Save settings to put it on."):
            ready?"Ready to wear":preview.Requirements(pilot);
        Wear.Content=chosen?"Selected":ready?"Choose":"Locked";
        Wear.IsEnabled=ready&&!chosen;
        Wear.Background=Wear.IsEnabled?Blue:QuietButton;
        Wear.Foreground=Wear.IsEnabled?ButtonText:Brushes.White;
    }
}
