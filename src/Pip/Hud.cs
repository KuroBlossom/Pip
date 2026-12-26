using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace Pocket;

// One click-through surface for both the comms line and the changing flight instruments.
sealed class Balloon : FrameworkElement {
    public double Tail;
    public bool Below;
    readonly double dpi,font,bodyHeight,voiceHeight,navHeight;
    readonly FormattedText? words,reading;
    readonly int priority;
    readonly Route? nav;
    readonly MissionView? mission;
    readonly FormattedText? task;
    readonly double missionHeight;
    static readonly Typeface regular=new(new FontFamily("Bahnschrift, Segoe UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    static readonly Typeface strong=new(new FontFamily("Bahnschrift, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static Brush Ink(uint col){
        var b=new SolidColorBrush(Color.FromArgb((byte)(col>>24),(byte)(col>>16),(byte)(col>>8),(byte)col));b.Freeze();return b;
    }
    static readonly Brush ice=Ink(0xffe8fcff),sky=Ink(0xff87d6ff),blue=Ink(0xff57bdff),cyan=Ink(0xff72faff),
        rail=Ink(0xc349a6ff),glass=Ink(0x50518fcb),shine=Ink(0x5435aaff),shade=Ink(0xc0021425),
        amber=Ink(0xffffc671),coral=Ink(0xffff9272),dim=Ink(0x1a53a3ee);
    static readonly Brush background=BuildGlass();
    static Brush BuildGlass(){
        var b=new LinearGradientBrush{StartPoint=new Point(0,.35),EndPoint=new Point(1,.7)};
        b.GradientStops.Add(new(Color.FromArgb(167,6,34,57),0));
        b.GradientStops.Add(new(Color.FromArgb(204,4,26,48),.45));
        b.GradientStops.Add(new(Color.FromArgb(174,11,40,64),1));
        b.Freeze();return b;
    }
    Brush Tint=>priority>=4?coral:priority==3?amber:cyan;
    FormattedText Type(string text,double size,Brush color,bool bold=false,double limit=0){
        var label=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            bold?strong:regular,size,color,dpi);
        if(limit>0){label.MaxTextWidth=Max(10,limit);label.MaxLineCount=1;label.Trimming=TextTrimming.CharacterEllipsis;}
        return label;
    }
    public Balloon(string text,int priority,double font,double dpi,double maxWidth=265,Route? nav=null,string? info=null,MissionView? mission=null){
        this.mission=mission;
        this.font=font;this.dpi=dpi;this.priority=priority;this.nav=nav;
        double free=Max(88,Floor(maxWidth)-62);
        if(text.Length>0){
            words=Type(text,font,ice);
            if(words.Width>free){
                words.MaxTextWidth=free;
                double h=words.Height;
                for(double width=free-4;width>=Max(88,free*.61);width-=4){
                    words.MaxTextWidth=width;
                    if(words.Height>h+.1){words.MaxTextWidth=width+4;break;}
                }
            }
            if(!string.IsNullOrEmpty(info)){
                reading=Type(info,Max(12.5,font*.8),priority>=3?Tint:sky,true,free);
                if(info.StartsWith("UEX   ",StringComparison.Ordinal))reading.MaxLineCount=4;
            }
            voiceHeight=Ceiling(Max(42,words.Height+(reading?.Height??0)+(reading==null?18:21)));
        }
        Width=nav.HasValue||mission.HasValue?Floor(maxWidth):Ceiling(Clamp(Max(words?.Width??0,reading?.Width??0)+62,128,Max(128,Floor(maxWidth))));
        if(nav.HasValue)navHeight=Ceiling(60+(font-15)*1.6);
        if(mission is MissionView m){
            if(m.Job.Objective.Length>0){
                task=Type(m.Job.Objective,font,ice,false,free);
                task.MaxLineCount=3;
            }
            missionHeight=Ceiling(55+(task?.Height??0)+1.3*(font-15));
        }
        bodyHeight=voiceHeight+navHeight+missionHeight;
        Height=bodyHeight+15;Tail=Width*.5;IsHitTestVisible=false;
    }
    static void Print(DrawingContext d,FormattedText text,double x,double cy,bool right=false){
        x=Round(x-(right?text.Width:0));
        double y=Round(cy-text.Height/2);
        d.PushOpacity(.28);d.DrawText(text,new Point(x,y+.48));d.Pop();
        d.DrawText(text,new Point(x,y));
    }
    public void Draw(DrawingContext dc){
        double w=Width,h=bodyHeight,x=Clamp(Tail,24,w-24),t=Below?12:3;
        dc.PushTransform(new TranslateTransform(0,t));
        void Line(double x1,double y1,double x2,double y2,Brush color,double weight=1){
            dc.DrawLine(new Pen(color,weight),new Point(x1,y1),new Point(x2,y2));
        }
        void Box(double x1,double y1,double width,double height,Brush c)=>dc.DrawRectangle(c,null,new Rect(x1,y1,width,height));
        var geometry=new StreamGeometry();
        using(var g=geometry.Open()){
            g.BeginFigure(new Point(2,5),true,true);
            foreach(var p in new[]{new Point(7,0),new Point(w-2,0),new Point(w-2,h-5),new Point(w-7,h),new Point(2,h)})
                g.LineTo(p,true,false);
        }
        dc.DrawGeometry(background,new Pen(glass,.8),geometry);
        dc.PushClip(geometry);
        for(double col=5;col<w;col+=6)for(double row=4;row<h;row+=6)
            Box(col,row,1,1,dim);
        Box(2,1,37,h-1,Ink(0x300d6290));
        Box(2,1,w-4,2,Ink(0x182665b2));
        dc.Pop();
        Line(7,.5,w-2,.5,rail);Line(2,h-.5,w-7,h-.5,rail);
        Line(7,.5,29,.5,sky);Line(w-30,h-.5,w-7,h-.5,sky);
        Line(2,5,7,0,blue);Line(w-7,h,w-2,h-5,blue);
        Line(2,5,2,11,sky);Line(w-2,h-11,w-2,h-5,sky);
        // Optical tail follows the face at the edge of any monitor.
        double side=Below?0:h,dir=Below?-1:1;
        Line(x-13,side,x+13,side,blue,1.7);
        Line(x-6,side+dir*3,x,side+dir*7,sky,1.35);
        Line(x,side+dir*7,x+6,side+dir*3,sky,1.35);
        if(words!=null){
            double mid=voiceHeight/2;
            Line(39.5,mid-12,39.5,mid+12,glass);
            int[] bars={4,10,17,9,22,14,6};
            for(int i=0;i<bars.Length;i++){
                double a=bars[i]*.48,l=12.5+i*2.8;
                Line(l,mid-a,l,mid+a,shine,4);
                Line(l,mid-a,l,mid+a,i==2||i==4?ice:Tint,1.55);
            }
            if(priority>=3)Line(3,mid-10,3,mid+10,Tint,2);
            Print(dc,words,49,mid-(reading==null?0:reading.Height*.5+1.5));
            if(reading!=null)Print(dc,reading,49,mid+words.Height*.5+1.5);
        }
        if(mission is MissionView m){
            double y=voiceHeight,mid=y+missionHeight/2;
            if(y>0)Line(9,y+.5,w-9,y+.5,glass);
            Line(39.5,mid-15,39.5,mid+15,glass);
            if(m.Cargo){
                // Isometric freight crate
                for(int sign=-1;sign<=1;sign+=2){
                    double edge=21+9*sign;
                    Line(21,mid-10,edge,mid-5,sky,1.55);Line(edge,mid-5,edge,mid+5,blue,1.5);
                    Line(edge,mid+5,21,mid+10,blue,1.55);Line(edge,mid-5,21,mid,cyan,1.4);
                }
                Line(21,mid,21,mid+10,sky,1.4);
                Line(17,mid-7.7,26,mid-2.5,sky,1.35);
            }else{
                Line(14,mid-10,14,mid+10,blue,1.8);
                Line(14,mid-10,29,mid-10,sky,1.65);Line(29,mid-10,25,mid-5,sky,1.65);
                Line(25,mid-5,29,mid,sky,1.65);Line(29,mid,14,mid,sky,1.65);
            }
            var timer=Type(m.Clock,font*.82,m.Seconds<=60?amber:cyan,true);
            double gap=m.Seconds.HasValue?timer.Width+12:0;
            Print(dc,Type(m.Title.ToUpperInvariant(),font*.82,sky,true,w-63-gap),49,y+17);
            if(gap>0)Print(dc,timer,w-14,y+17,true);
            if(task!=null)Print(dc,task,49,y+28+task.Height/2);
            double bottom=y+missionHeight-14;
            var steps=Type(m.Count,font*.75,sky,true,(w-63)*.47);
            Print(dc,steps,49,bottom);
            if(m.AfterJump.HasValue){
                Print(dc,Type(m.Forecast,font*.75,m.AfterJump<=60?amber:cyan,true,w-72-steps.Width),w-14,bottom,true);
            }else if(m.Job.HasCount){
                double start=59+steps.Width;
                double len=Max(0,w-start-15);
                Box(start,bottom-1,len,2.5,glass);
                Box(start,bottom-1,len*m.Job.Done/m.Job.Total,2.5,cyan);
                if(m.Job.Total<=12)for(int i=1;i<m.Job.Total;i++)Box(start+len*i/m.Job.Total,bottom-2,2,5,shade);
            }
        }
        if(nav is Route route){
            double y=voiceHeight+missionHeight,mid=y+navHeight*.5-1;
            if(y>0)Line(9,y+.5,w-9,y+.5,glass);
            double sz=route.Value.Length>5?font*1.06:route.Aligning?font*1.05:font*1.38;
            var number=Type(route.Value,sz,route.Final?cyan:ice,true);
            double split=w-26-Max(route.Value.Length>5?75:66,number.Width);
            Line(split+.5,mid-16,split+.5,mid+16,glass);
            Line(39.5,mid-13,39.5,mid+13,glass);
            void Arrow(double a,double b,Brush c){
                Line(a-5,b-6,a+1,b,c,1.9);Line(a+1,b,a-5,b+6,c,1.9);
            }
            Arrow(20,mid,blue);Arrow(27,mid,cyan);
            var title=Type(route.Target.ToUpperInvariant(),font*.96,ice,true,split-54);
            Print(dc,title,49,mid-9);
            Print(dc,Type(route.Detail,font*.82,sky,false,split-54),49,mid+10);
            Print(dc,Type(route.Label,11.5,sky,true),w-14,mid-11,true);
            Print(dc,number,w-13,mid+8,true);
            if(route.Progress>=0){
                double length=w-28,filled=length*route.Progress*.01;
                Box(14,h-5,length,1.5,glass);
                if(filled>0)Box(14,h-5,filled,1.5,blue);
                Line(14+filled,h-7,14+filled,h-2,cyan,1.5);
                for(int i=1;i<10;i++)Box(14+length*.1*i,h-5,1,2,shade);
            }
        }
        dc.Pop();
    }
    protected override void OnRender(DrawingContext dc)=>Draw(dc);
}
