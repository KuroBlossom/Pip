#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

namespace Pocket;
static class AccessoryChecks {
    public static void Require(bool valid,string name){
        if(!valid)throw new Exception("Accessory test failed: "+name);
    }
    public static void Run(string dir){
        var p=new Profile();var m=p.Current;var b=new Brain(p);
        Require(m.Worn==Accessory.None&&m.EarnedAccessories==0,"new profile");
        m.Together=599.75;int notice=0;
        b.OnChange=()=>notice++;
        b.Step(.25);Require(m.CompanySeconds==599.75,"hidden");
        b.Expression=Face.Sleep;b.Step(.5,true);Require(m.CompanySeconds==599.75,"sleep");
        b.Expression=Face.Calm;b.Step(.75,true);b.Step(1,true);
        Require(notice==1&&m.Owns(Accessory.Cap)&&m.Worn==Accessory.None,"earn once, no forced switch");
        b.InFlight=true;b.Memory.Observe(null,null,null,1);
        double before=m.CompanySeconds;b.Step(1.25,true);
        Require(m.CompanySeconds==before+.25&&m.Together==600,"no double credit");
        m.Trust=.26;m.Together=1900;b.Step(1.5);
        Require(!m.Owns(Accessory.Cat),"shy");
        b.Act(Event.Snack);b.Step(1.75);Require(m.Owns(Accessory.Cat),"care opens bond");
        m.Together=4000;m.Meals=2;long stamp=m.LastMeal;
        Require(!m.Care(true,stamp+1)&&!m.Owns(Accessory.Beanie),"cooldown");
        m.Care(true,stamp+181);b.Step(2);Require(m.Owns(Accessory.Beanie),"snacks");
        m.Together=7200;m.Pets=5;m.Trust=.55;b.Step(2.25);
        Require(!m.Owns(Accessory.Puppy),"pat threshold");m.Care(false,stamp+182);b.Step(2.5);
        Require(m.Owns(Accessory.Puppy),"puppy ears");
        m.Worn=Accessory.Puppy;m.Trust=.04;m.Sanitize();
        Require(m.Owns(m.Worn)&&m.Worn==Accessory.Puppy,"no relocking");
        var legacy=Profile.Parse("{\"Current\":{\"Seed\":88,\"Together\":86400,\"Trust\":0.8,\"Pets\":12,\"Meals\":6}}");
        Require(Reward.All.All(r=>legacy.Current.Owns(r.Id))&&legacy.Current.Worn==Accessory.None,"legacy credit");
        var bad=Profile.Parse("{\"Current\":{\"Seed\":9,\"Worn\":99,\"EarnedAccessories\":-1,\"DesktopSeconds\":-100}}");
        Require(bad.Current.Worn==Accessory.None&&bad.Current.EarnedAccessories==0&&bad.Current.DesktopSeconds==0,"bad selection");
        var file=Path.Combine(dir,"accessory-test","profile.json");
        Require(p.Write(file),"write");
        var saved=Profile.Load(file);
        Require(saved.Current.Worn==Accessory.Puppy&&saved.Current.Owns(Accessory.Cat)&&saved.Current.DesktopSeconds==.5,"save and load");
        Require(Profile.FreshStart(file)&&Profile.Load(file).Current.EarnedAccessories==0,"reset");
        var art=new Portrait(new Brain(legacy));
        var faces=new[]{Face.Wink,Face.Snug,Face.Curious,Face.Grin,Face.Calm,Face.Brave,Face.Calm,Face.Wink};
        Brush ink=new SolidColorBrush(Color.FromRgb(190,224,250));
        File.WriteAllBytes(Path.Combine(dir,"accessories.png"),Proof.Render(1160,573,dc=>{
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(9,21,33)),null,new Rect(0,0,1160,573));
            for(int i=0;i<Reward.All.Length;i++){
                var item=Reward.All[i];legacy.Current.Worn=item.Id;
                dc.PushTransform(new TranslateTransform(i%4*286+23,i/4*276+6));
                art.Paint(dc,.6,faces[i],.8,0);
                var label=new FormattedText(item.Name,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),18,ink,1);
                dc.DrawText(label,new Point(128-label.Width/2,226));
                dc.Pop();
            }
        }));
        File.WriteAllBytes(Path.Combine(dir,"gear-styles.png"),Proof.Render(1024,672,dc=>{
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(27,46,58)),null,new Rect(0,0,1024,672));
            for(int i=0;i<12;i++){
                legacy.Current.Worn=new[]{Accessory.Cat,Accessory.Puppy,Accessory.Captain,Accessory.Bunny}[i%4];
                dc.PushTransform(new TranslateTransform(i%4*256,i/4*224));
                art.Paint(dc,.6,i%4==3?Face.Shy:Face.Calm,.8,i%4,i/4);dc.Pop();
            }
        }));
        var boundary=new RenderTargetBitmap(264,232,96,96,PixelFormats.Pbgra32);
        int[] buffer=new int[264*232];
        var leaks=new System.Collections.Generic.List<string>();
        foreach(var item in Reward.All){
            legacy.Current.Worn=item.Id;
            foreach(Face mood in Enum.GetValues<Face>()){
                foreach(var sign in new[]{-1,1}){
                    for(int style=0;style<3;style++){
                        art.Bank=sign*12;art.Heave=style==2?10:-10;art.LookX=sign;art.LookY=style==2?1:-1;
                        var dv=new DrawingVisual();
                        using(var draw=dv.RenderOpen()){
                            draw.PushTransform(new TranslateTransform(4,4));
                            art.Paint(draw,.5,mood,style==1?.82:.12,2,style);
                            draw.Pop();
                        }
                        Require(!dv.ContentBounds.IsEmpty&&dv.ContentBounds.Width<330,"draw "+item.Name+" "+mood);
                        boundary.Clear();boundary.Render(dv);boundary.CopyPixels(buffer,264*4,0);
                        for(int y=0;y<232;y++)for(int x=0;x<264;x++){
                            if(y>=4&&y<228&&x==4)x=260;
                            if((buffer[y*264+x]>>>24)>160){
                                leaks.Add($"{item.Id} {mood} ({x-4},{y-4})");y=232;break;
                            }
                        }
                    }
                }
            }
        }
        File.WriteAllLines(Path.Combine(dir,"gear-edges.txt"),leaks);
        Require(leaks.Count==0,"edge clipping "+string.Join(", ",leaks.Take(5)));
    }
}
internal partial class Preferences {
    internal static void CheckPicker(){
        var profile=new Profile();
        var m=profile.Current;m.Together=5600;m.Meals=3;m.Trust=.39;
        m.RestoreAccessories();
        Preferences Picker(){
            var win=new Preferences(profile){Opacity=0,ShowInTaskbar=false,ShowActivated=false};
            win.Show();Select(win.Tabs,3);win.ViewCollection(true);win.UpdateLayout();return win;
        }
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var ui=Picker();
        void Capture(string name){
            var visual=(FrameworkElement)ui.Content;ui.UpdateLayout();
            var image=new RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var stream=File.Create("../hud-review/"+name+".png"))png.Save(stream);
        }
        void CheckBare(){
            AccessoryChecks.Require(ui.NoAccessory.IsChecked==true&&ui.Wear.Visibility==Visibility.Collapsed&&
                !ui.Rack.Children.OfType<RadioButton>().Any(x=>x.IsChecked==true)&&ui.draft==Accessory.None&&
                ui.face.PreviewAccessory==Accessory.None&&ui.sample.PreviewAccessory==Accessory.None,"bare preview");
        }
        CheckBare();
        AccessoryChecks.Require(ui.Rack.Children.Count==8&&ui.Viewport.ScrollableHeight<=1,"gallery fits "+ui.Viewport.ScrollableHeight);
        Select(ui.Rack,1);Click(ui.Wear);
        AccessoryChecks.Require(ui.draft==Accessory.Cat&&m.Worn==Accessory.None,"staging");
        Select(ui.Rack,3);
        AccessoryChecks.Require(!ui.Wear.IsEnabled&&ui.Goal.Text.Contains("pats")&&ui.sample.PreviewAccessory==Accessory.Puppy,"locked preview");
        Capture("wardrobe");
        ui.NoAccessory.IsChecked=true;CheckBare();
        ui.Close();AccessoryChecks.Require(m.Worn==Accessory.None,"cancel");
        ui=Picker();Select(ui.Rack,1);Click(ui.Wear);ui.ViewCollection(false);Select(ui.StyleRow,2);
        Select(ui.ColorsRow,3);ui.Commit();
        AccessoryChecks.Require(m.Worn==Accessory.Cat&&profile.Style==2&&profile.Theme==3,"choose and save");
        ui=Picker();ui.ViewCollection(false);ui.UpdateLayout();
        AccessoryChecks.Require(ui.ClearItem.IsVisible&&ui.Viewport.ScrollableHeight<=1,"remove from Appearance");
        Capture("appearance-equipped");
        Click(ui.ClearItem);ui.ViewCollection(true);ui.UpdateLayout();CheckBare();
        Capture("wardrobe-none");
        ui.Close();AccessoryChecks.Require(m.Worn==Accessory.Cat,"cancel removal");
        ui=Picker();ui.NoAccessory.IsChecked=true;CheckBare();ui.Commit();
        AccessoryChecks.Require(m.Worn==Accessory.None&&m.Owns(Accessory.Cat),"save None");
        ui=Picker();Select(ui.Rack,1);Click(ui.Wear);ui.Commit();
        AccessoryChecks.Require(m.Worn==Accessory.Cat,"wear again");
        ui=Picker();ui.ViewCollection(false);Click(ui.ClearItem);ui.Commit();
        AccessoryChecks.Require(m.Worn==Accessory.None&&m.Owns(Accessory.Cat),"remove without losing unlock");
    }
}
#endif
