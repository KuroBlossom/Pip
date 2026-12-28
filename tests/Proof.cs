#if TESTING
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace Pocket;
static class Proof {
    public static byte[] Render(int w,int h,Action<DrawingContext> draw){
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){draw(dc);}
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        b.Render(visual);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(b));
        using var mem=new MemoryStream();png.Save(mem);
        return mem.ToArray();
    }
    public static void Review(string folder){
        AccessoryChecks.Run(folder);
        PersonalityChecks.Preview(folder);
        HudChecks.Preview(folder);
        var view=new Portrait(new Brain(new Profile()));
        byte[] Sheet(Face[] faces,int cols,int plain=0){
            return Render(cols*256,(faces.Length+cols-1)/cols*176,dc=>{
                for(int i=0;i<faces.Length;i++){
                    dc.PushTransform(new TranslateTransform(i%cols*256,i/cols*176));
                    view.Paint(dc,.48,faces[i],.68,0,plain);
                    dc.Pop();
                }
            });
        }
        File.WriteAllBytes(Path.Combine(folder,"review.png"),Sheet(Enum.GetValues<Face>(),5));
        File.WriteAllBytes(Path.Combine(folder,"moods.png"),Sheet(new[]{Face.Dazed,Face.Judge,Face.Fuming,Face.Sulk,Face.Relief},5));
        File.WriteAllBytes(Path.Combine(folder,"preview.png"),Sheet(new[]{Face.Curious,Face.Judge,Face.Alarm,Face.Grin},4));
        File.WriteAllBytes(Path.Combine(folder,"eyes.png"),Sheet(new[]{Face.Curious,Face.Kiss,Face.Alarm,Face.Sleep},4,2));
        File.WriteAllBytes(Path.Combine(folder,"glass.png"),Sheet(new[]{Face.Curious,Face.Kiss,Face.Alarm,Face.Sleep},4,1));
        if(Directory.Exists(Path.Combine(folder,"frames"))){
            Face[][] parts={
                new[]{Face.Curious,Face.Calm,Face.Kiss,Face.Snug},
                new[]{Face.Brave,Face.Dazed,Face.Judge,Face.Judge},
                new[]{Face.Wonder,Face.Alarm,Face.Worried,Face.Grin}
            };
            for(int frame=0;frame<144;frame++){
                double t=frame/20d;
                var pixels=Render(768,176,dc=>{
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(9,17,26)),null,new Rect(0,0,768,176));
                    for(int k=0;k<3;k++){
                        int part=frame/36;
                        dc.PushTransform(new TranslateTransform(k*256,0));
                        view.LookX=.48*Math.Sin(1.7*t+k);
                        view.LookY=.35*Math.Cos(t*1.8+k);
                        view.Paint(dc,t,parts[k][part],(k==1&&part==3?1.8:0)+(frame%36)*.05,0);
                        dc.Pop();
                    }
                });
                File.WriteAllBytes(Path.Combine(folder,"frames",frame.ToString("000")+".png"),pixels);
            }
        }
        view.LookX=view.LookY=0;
        void Mark(DrawingContext dc,double x,double y,double unit){
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(unit,unit));
            dc.PushTransform(new TranslateTransform(-128,-88));
            view.Paint(dc,0,Face.Wink,Math.PI/2,0);
            dc.Pop();dc.Pop();dc.Pop();
        }
        view.CleanMark=true;
        foreach(int side in new[]{256,512,1024}){
            File.WriteAllBytes(Path.Combine(folder,"logo"+side+".png"),Render(side,side,dc=>Mark(dc,side*.5,side*.5,side/192d)));
        }
        void Wordmark(DrawingContext dc){
            var letters=Geometry.Parse("F0 M11,0 H37 C57,0 69,12 69,30 C69,48 56,60 37,60 H21 V78 C21,92 0,92 0,78 V11 Q0,0 11,0 Z M21,18 V42 H36 C44,42 48,37 48,30 C48,23 44,18 36,18 Z "+
                "M79,36 C79,22.7 99,22.7 99,36 V78 C99,91.4 79,91.4 79,78 Z M89,0 A10.5,10.5 0 1 1 88.99,0 Z "+
                "M110,35 C110,24.5 124,21.5 128.5,31.5 C133,27 139,24.5 146,24.5 C164,24.5 175,38.5 175,57 C175,75.5 162.5,89 145.5,89 C139.5,89 134,87.4 130,84 V101 C130,114.4 110,114.4 110,101 Z "+
                "M129.5,57 C129.5,65.8 134.3,71.5 142.1,71.5 C149.8,71.5 155,65.8 155,57 C155,48.4 149.8,42.2 142.1,42.2 C134.3,42.2 129.5,48.4 129.5,57 Z");
            var light=new LinearGradientBrush(Color.FromRgb(159,227,255),Color.FromRgb(84,182,255),90);
            var edge=new Pen(new SolidColorBrush(Color.FromRgb(15,40,65)),4.2){LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(light,edge,letters);
            dc.DrawGeometry(light,null,letters);
        }
        foreach(int w in new[]{640,2048}){
            File.WriteAllBytes(Path.Combine(folder,"wordmark"+w+".png"),Render(w,w*3/8,dc=>{
                dc.PushTransform(new ScaleTransform(w/420d,w/420d));
                Mark(dc,105,77,1);
                dc.PushTransform(new TranslateTransform(221,25));
                Wordmark(dc);dc.Pop();dc.Pop();
            }));
        }
        if(Directory.Exists(Path.Combine(folder,"wink"))){
            for(int j=0;j<64;j++){
                double time=j/20d;
                double jump=Math.Clamp((time-.73)/.26,0,1)*Math.Clamp((2.27-time)/.28,0,1);
                double ease=jump*jump*(3-2*jump);
                view.WinkProgress=ease;
                var pixels=Render(384,224,dc=>{
                    dc.PushTransform(new TranslateTransform(192,112));
                    dc.PushTransform(new ScaleTransform(2,2));
                    dc.PushTransform(new TranslateTransform(-128,-88));
                    view.Paint(dc,0,Face.Wink,Math.PI/2,0);
                    dc.Pop();dc.Pop();dc.Pop();
                });
                File.WriteAllBytes(Path.Combine(folder,"wink",j.ToString("000")+".png"),pixels);
                var branded=Render(840,316,dc=>{
                    dc.PushTransform(new ScaleTransform(2,2));
                    Mark(dc,105,77,1);
                    dc.PushTransform(new TranslateTransform(221,25));
                    Wordmark(dc);dc.Pop();dc.Pop();
                });
                File.WriteAllBytes(Path.Combine(folder,"wink","name-"+j.ToString("000")+".png"),branded);
            }
            view.WinkProgress=1;
        }
        view.CleanMark=false;
        File.WriteAllBytes(Path.Combine(folder,"banner.png"),Render(1600,408,dc=>{
            var rect=new Rect(0,0,1600,408);
            var sky=new LinearGradientBrush(Color.FromRgb(5,13,24),Color.FromRgb(12,32,55),90);
            dc.DrawRectangle(sky,null,rect);
            var wash=new RadialGradientBrush(Color.FromArgb(125,14,87,141),Colors.Transparent);
            dc.DrawEllipse(wash,null,new Point(790,397),790,290);
            var rng=new Random(21);
            for(int j=0;j<450;j++){
                var x=rng.NextDouble()*1600;var y=rng.NextDouble()*385;
                var radius=.26+Math.Pow(rng.NextDouble(),5)*1.65;
                var star=new SolidColorBrush(Color.FromArgb((byte)rng.Next(40,190),170,216,248));
                dc.DrawEllipse(star,null,new Point(x,y),radius,radius);
            }
            for(int j=22;j>=1;j--){
                var glow=new Pen(new SolidColorBrush(Color.FromArgb((byte)(48/j),50,163,254)),j*j*.46);
                dc.DrawEllipse(null,glow,new Point(800,3540),3490,3170);
            }
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(6,18,33)),new Pen(new SolidColorBrush(Color.FromRgb(102,186,246)),1.8),new Point(800,3540),3490,3170);
            void Label(string text,double x,double y,double size,string family,Color ink){
                var line=new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                   new Typeface(family),size,new SolidColorBrush(ink),1);
                dc.DrawText(line,new Point(x-line.Width/2,y-line.Height/2));
            }
            Mark(dc,655,149,1.81);
            Label("Pip",930,132,163,"Segoe UI Bold",Color.FromRgb(240,249,255));
            Label("A little company for long flights.",800,288,44,"Segoe UI Semibold",Color.FromRgb(171,218,251));
        }));
        view.CleanMark=true;
        var list=new List<byte[]>();int[] sizes={16,24,32,48,64,128,256};
        foreach(int n in sizes){
            list.Add(Render(n,n,dc=>{
                Mark(dc,n*.5,n*.5,n/175d);
            }));
        }
        using var writer=new BinaryWriter(File.Create(Path.Combine(folder,"Pip.ico")));
        writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
        int offset=6+16*sizes.Length;
        for(int i=0;i<sizes.Length;i++){
            writer.Write((byte)sizes[i]);writer.Write((byte)sizes[i]);writer.Write((ushort)0);
            writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(list[i].Length);writer.Write(offset);
            offset+=list[i].Length;
        }
        foreach(var png in list)writer.Write(png);
    }
    public static void Check(){
        PersonalityChecks.Check();HudChecks.Check();BanterChecks.Check();FieldChecks.Check();
        var b=new Brain(new Profile());b.M.Trust=.32;
        static void Expect(bool condition){if(!condition)throw new Exception("Behavior check failed");}
        b.Step(0);b.Act(Event.Launch);b.Step(1);b.Act(Event.Shields);b.Step(2);b.Act(Event.Launch);b.Step(3);b.Act(Event.Shields);
        b.Step(4);b.Act(Event.Launch);b.Step(6);Expect(b.Expression==Face.Worried);
        for(int j=0;j<4;j++){b.Step(7+2*j);b.Act(Event.Land);b.Step(8+2*j);b.Act(Event.Launch);}
        b.Step(16);Expect(b.Expression==Face.Grin);
        b.Act(Event.Pat);Expect(b.Expression==Face.Kiss&&b.M.Trust>.32);
        b.Step(19);b.Step(24);b.Step(200);Expect(b.Expression==Face.Sleep);
        b.Act(Event.Wake);Expect(b.Expression==Face.Curious);
        b=new Brain(new Profile());b.Step(200);Expect(b.M.Associations[0]==0);
        b.M.Voice=Voice.Deadpan;b.Act(Event.Bump);b.Step(203);Expect(b.Expression==Face.Judge);
        b.Step(220);b.Step(500);Expect(b.Expression==Face.Sleep);
        b.Act(Event.Wake);Expect(b.Expression==Face.Curious);
        bool invalid=false;try{Sample.Read(new byte[]{10,9,0});}catch(InvalidDataException){invalid=true;}Expect(invalid);
        var decoder=new Reactions();
        var v=new Sample{Sequence=1,HasFlight=true,Landed=true};
        Expect(decoder.Read(v,0)==null);
        v.Landed=false;Expect(decoder.Read(v,.05)==null);
        v.Sequence=2;Expect(decoder.Read(v,.1)==Event.Launch);
        v.Sequence=3;v.Landed=true;Expect(decoder.Read(v,1)==null);
        Event? Land(float? speed,int gap=100,int airborne=900,float? last=null){
            var r=new Reactions();
            var sample=new Sample{HasFlight=true,Sequence=1,GameTime=1000};
            r.Read(sample,0);
            r.Read(sample with{Sequence=2,GameTime=1000+airborne-gap,Vertical=speed},.01);
            r.Read(sample with{Sequence=3,GameTime=1000+airborne-20,Vertical=last},.02);
            return r.Read(sample with{Sequence=4,GameTime=1000+airborne,Landed=true},.03);
        }
        Expect(Land(-5)==Event.Bump);Expect(Land(-1)==Event.Land);Expect(Land(-4.5f)==Event.Land);
        Expect(Land(null)==null&&Land(-7,450)==null&&Land(-7,450,900,-1)==Event.Land);
        Expect(Land(-8,120,350)==null&&Land(-7,180,850,-3)==Event.Bump);
        var u=new Sample{Sequence=1,Shield=.4f};var quiet=new Reactions();
        quiet.Read(u,0);u.Nav=true;u.Sequence++;u.Shield=0;
        Expect(quiet.Read(u,1)==null);
        u.Sequence++;u.Nav=false;u.Shield=null;Expect(quiet.Read(u,2)==null);
    }
}
#endif
