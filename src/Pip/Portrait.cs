using System;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
using static System.Math;

namespace Pocket;

sealed partial class Portrait : FrameworkElement {
    public Brain B;
    public bool Moving;
    public double LookX,LookY,Bank,Heave;
    internal static double CanvasHeight(Accessory item)=>item==Accessory.None?176:224;
    public Portrait(Brain b){B=b;IsHitTestVisible=true;}
    static readonly Dictionary<string,Geometry> shapes=new();
    static readonly Dictionary<string,Brush> inks=new();
    static readonly Dictionary<(Brush,double),Pen> pens=new();
    static Color C(string color)=>(Color)ColorConverter.ConvertFromString("#"+color);
    static Brush Ink(string color){
        if(!inks.TryGetValue(color,out var b)){
            b=new SolidColorBrush(C(color)); b.Freeze(); inks.Add(color,b);
        }
        return b;
    }
    static Geometry Shape(string d){
        if(!shapes.TryGetValue(d,out var g)){
            g=Geometry.Parse(d);g.Freeze();shapes.Add(d,g);
        }
        return g;
    }
    static Pen Stroke(Brush b,double width){
        if(!pens.TryGetValue((b,width),out var p)){
            p=new Pen(b,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            p.Freeze();pens.Add((b,width),p);
        }
        return p;
    }
    static Brush Gradient(string spec,bool radial=false){
        string key=(radial?"r":"l")+spec;
        if(inks.TryGetValue(key,out var b)) return b;
        GradientBrush fill=radial
          ?new RadialGradientBrush{GradientOrigin=new Point(.38,.19),Center=new Point(.48,.37),RadiusX=.61,RadiusY=.78}
          :new LinearGradientBrush{StartPoint=new Point(.47,0),EndPoint=new Point(.54,1)};
        var colors=spec.Split(' ');
        for(int i=0;i<colors.Length;i++)fill.GradientStops.Add(new GradientStop(C(colors[i]),(double)i/(colors.Length-1)));
        fill.Freeze();inks.Add(key,fill);return fill;
    }
    static Brush Halo(string color) {
        if(inks.TryGetValue("h"+color,out var known))return known;
        var g=new RadialGradientBrush(C("4D"+color),C("00"+color));
        g.GradientStops.Insert(1,new GradientStop(C("1D"+color),.5));
        g.Freeze();inks["h"+color]=g;return g;
    }
    DrawingContext d=null!;
    bool bare;
    void Fill(string geo,Brush b)=>d.DrawGeometry(b,null,Shape(geo));
    void Line(string geo,Brush b,double w)=>d.DrawGeometry(null,Stroke(b,w),Shape(geo));
#if TESTING
    public bool CleanMark;
    public double WinkProgress=1;
#endif
    void Dot(double x,double y,double rx,double ry,Brush b){
#if TESTING
        if(CleanMark&&b is RadialGradientBrush)return;
#endif
        d.DrawEllipse(b,null,new Point(x,y),rx,ry);
    }
    void Move(double x,double y)=>d.PushTransform(new TranslateTransform(x,y));
    void Rotate(double a,double x=0,double y=0)=>d.PushTransform(new RotateTransform(a,x,y));
    void Scale(double x,double y,double cx=0,double cy=0)=>d.PushTransform(new ScaleTransform(x,y,cx,cy));
    void Pop(int n=1){for(int i=0;i<n;i++)d.Pop();}
    const string Star="M0,-19 Q2,-3 16,0 Q2,3 0,19 Q-2,3 -16,0 Q-2,-3 0,-19 Z";
    const string Heart="M0,17 C-7,11 -21,2 -20,-8 C-19,-19 -6,-20 0,-11 C6,-20 19,-19 20,-8 C21,2 7,11 0,17 Z";

    static readonly string[] iris={"53B7FF","47E4FF","C494FF","FF789E","FFB955","48FF89"};
    static readonly string[] light={"D4F6FF","A7F7FF","EED7FF","FFD3DD","FFE8A9","B1FFBB"};
    static readonly Brush depth=Ink("D5061016");
    static Brush Led(string color,string top){
        string key="LED"+color+top;
        if(inks.TryGetValue(key,out var known))return known;
        var stripe=new LinearGradientBrush {
            MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,0),EndPoint=new Point(0,4.6),
            SpreadMethod=GradientSpreadMethod.Repeat
        };
        stripe.GradientStops.Add(new GradientStop(C(color),0));
        stripe.GradientStops.Add(new GradientStop(C(top),.27));
        stripe.GradientStops.Add(new GradientStop(C(color),.79));
        stripe.GradientStops.Add(new GradientStop(C("BD"+color),.85));
        stripe.GradientStops.Add(new GradientStop(C("BD"+color),1));
        stripe.Freeze();inks[key]=stripe;return stripe;
    }
    double t,age,amp,previousRoll,previousY,lastTick,blinkAt=2.8;
    bool secondBlink;
    Face f;
    string tone="",hi="";
    Brush main=null!,aura=null!;
    bool live;
    void Trace(string path,double size){
        var g=Shape(path);
        d.DrawGeometry(null,Stroke(depth,size+5),g);
        d.DrawGeometry(null,Stroke(aura,size+8),g);
        d.DrawGeometry(null,Stroke(main,size),g);
    }
    void Lit(string path){
        var g=Shape(path);
        d.DrawGeometry(depth,Stroke(depth,4.8),g);
        d.DrawGeometry(main,Stroke(aura,8),g);
        d.DrawGeometry(main,null,g);
    }
    void Lozenge(double x,double y,double w,double h,double radius){
        var r=new Rect(x-w/2,y-h/2,w,h);
        d.DrawRoundedRectangle(depth,Stroke(depth,5),r,radius,radius);
        d.DrawRoundedRectangle(null,Stroke(aura,9),r,radius,radius);
        d.DrawRoundedRectangle(main,null,r,radius,radius);
    }
    void Ring(double x,double y,double w,double h,double width){
        Point center=new(x,y);
        d.DrawEllipse(depth,Stroke(depth,width+5),center,w,h);
        d.DrawEllipse(null,Stroke(aura,width+8),center,w,h);
        d.DrawEllipse(null,Stroke(main,width),center,w,h);
    }
    public void Paint(DrawingContext dc,double time,Face face,double elapsed,int theme,int style=0){
        d=dc;t=time;age=Max(0,elapsed);f=face;amp=Min(1,age*5);
        bare=style!=1;
        (tone,hi)=f switch{
            Face.Fuming=>("FF8B55","FFDAC0"),
            Face.Alarm or Face.Flinch=>("FF694D","FFC79A"),Face.Teary=>("55C4FF","B4ECFF"),Face.Dazed=>("FFAA42","FFEF9C"),
            Face.Rich=>("FFCB41","FFFABB"),Face.Sip=>("57E5FF","B8FFF7"),Face.Kiss=>("FF75A1","FFD6DF"),Face.Wonder when theme==0=>("62D1FF","EDFFFF"),Face.Wonder=>("A68AFF","F2DBFF"),Face.Worried=>("FFCE58","FFF7AB"),
            _=>(iris[theme],light[theme])
        };
        solid=style==2;main=Trim(tone,hi);
        aura=Ink("24"+tone);
        double breath=Sin(t*(f==Face.Sleep?1.8:2.5)),pop=Exp(-age*6)*Sin(age*19);
        double jump=f is Face.Wink or Face.Kiss or Face.Grin?Sin(age*8)*Exp(-age*.6)*4:0;
        double roll=Bank+LookX*2.7+Sin(t*1.32)*.85+(Moving?Sin(t*7)*9:0)+amp*(f switch{
            Face.Fuming=>-4+3*Sin(age*28)*Exp(-age*1.6),Face.Sulk=>7,
            Face.Shy=>-9+4*Sin(age*2.8),Face.Brace=>3*Sin(age*30)*Exp(-age),Face.Tally=>5*Sin(age*4),Face.Relief=>-6*Exp(-age),
            Face.Woozy=>11*Sin(age*3),Face.Flinch=>-8*Exp(-age*3),Face.Sleep=>6,Face.Curious=>-7,Face.Wink=>-6,Face.Kiss=>5*Sin(age*4),Face.Judge=>-3,
            Face.Worried=>5,Face.Dazed=>9*Sin(age*5),Face.Teary=>-4,Face.Snug=>5,Face.Brave=>-3,
            Face.Nibble=>3*Sin(age*9),_=>0});
        double dy=Heave+(f==Face.Relief?9*Sin(Min(PI,age*1.8)):f==Face.Shy?6:0)+amp*(f is Face.Sleep or Face.Teary?6:f==Face.Nibble?3*Sin(age*11):0);
#if TESTING
        if(CleanMark&&f==Face.Wink){
            roll*=WinkProgress;
            dy-=3*Math.Sin(WinkProgress*Math.PI);
        }
#endif
        if(live){
            double weight=1-Exp(-Clamp(t-lastTick,0,.4)*16);
            previousRoll+=(roll-previousRoll)*weight;previousY+=(dy-previousY)*weight;lastTick=t;
            roll=previousRoll;dy=previousY;
        }
        var gear=PreviewAccessory??B.M.Worn;
        bool dressed=gear!=Accessory.None;
        if(dressed)Move(0,48);
        if(!bare){
            var g=Shape(dressed?"M128 -45 C232 -45 252 -32 252 57 C252 149 221 166 128 166 C35 166 4 149 4 57 C4 -32 24 -45 128 -45 Z":
                "M128 12 C193 12 238 22 238 85 C238 150 194 164 128 164 C62 164 18 150 18 85 C18 22 63 12 128 12 Z");
            d.DrawGeometry(Gradient("E5192932 F2061219 FF030C12 FA050E15 F00B161E"),null,g);
        }
        double x=LookX*12+(f==Face.Flinch?Sin(age*38)*11*Exp(-age*4):0)+(f==Face.Alarm?Sin(age*43)*4*Exp(-age):0);
        if(f==Face.Shy)x-=14*Sin(Min(age*1.8,PI));
        if(f==Face.Sulk)x-=10*Clamp(age*3,0,1);
        if(f==Face.Fuming)x+=6*Sin(age*36)*Exp(-age*1.7);
        x+=f==Face.Worried?6*Sin(age*6):f==Face.Judge?-8*Clamp((age-.25)*8,0,1):2*Sin(1.12*t);
        double offset=LookY*7+dy+breath*2.2-jump-pop*5;
        if(dressed){
            // Keep the eyes at their usual height above the bottom of the window.
            double edge=gear==Accessory.Puppy?5:11;
            Move(128+Clamp(x*.8,-edge,edge),86+Clamp(offset*.76,-7,8));
        }else Move(128+x,86+offset);
        Rotate(dressed?Clamp(roll*.8,-11,11):roll);
        Scale(1+pop*.052,1-pop*.064);
        if(f==Face.Squash)Scale(gear==Accessory.Puppy?.97:1.09,.62+.06*Sin(age*19));
        if(bare)Dot(0,2,116,83,Halo("01141B"));
        if(dressed)DrawAccessory(gear);
        Eye(-1);Eye(1);
        Move(0,27);
        Dot(0,0,41,28,Halo(tone));
        switch(f){
            case Face.Fuming: Trace("M-17 5 Q-3 -12 17 5",8);break;
            case Face.Sulk: Trace("M-15 2 Q-7 -7 1 -1 L9 -2",6);break;
            case Face.Shy: Trace("M-10 -1 Q-3 8 10 0",5.6);break;
            case Face.Tally: Trace("M-13 1 Q0 5 12 -2",6);break;
            case Face.Brace: Trace("M-13 4 l6 -7 7 6 7 -6 6 7",6);break;
            case Face.Relief:
                Trace("M-16 -3 Q0 13 16 -3",6.6);
                double puff=Clamp((age-.3)/1.45,0,1);
                d.PushOpacity(Sin(puff*PI));Move(29+puff*24,-puff*12);
                Trace("M0 -4 h13 q7 -1 4 -6 M0 4 h9",3.2);Pop(2);break;
            case Face.Sip: Ring(0,0,6,4+2*Sin(age*13),5);
                Trace("M3 2 l12 6 5 17",4);Trace("M8 21 H39 L34 43 H13 Z",4.5);
                if(age<2.85){double h=14-age*4;Lozenge(23,39-h/2,15,h,1);}break;
            case Face.Woozy:case Face.Squash:case Face.Dazed: Trace("M-24 1 q6 -13 12 0 t12 0 t12 0 t12 0",7);break;
            case Face.Brave: Trace("M-16 2 Q0 6 19 -4",7);break;
            case Face.Flinch: Trace("M-13 2 Q0 -11 13 2",8);break;
            case Face.Judge: Trace("M-16 1 L16 1",7);break;
            case Face.Focus: Trace("M-12 0 L12 0",6.5);break;
            case Face.Rich:case Face.Grin:case Face.Wonder: Lit("M-21 -6 Q0 -4 21 -6 C17 21 -17 21 -21 -6Z");break;
            case Face.Snug:case Face.Kiss: Trace("M-20 -2 Q-9 15 0 -1 Q9 15 20 -2",7.4);break;
            case Face.Alarm: Ring(0,0,9.5,12+1.6*Sin(age*11),7);break;
            case Face.Teary:case Face.Worried: Trace("M-16 4 Q0 -11 16 4",7);break;
            case Face.Sleep: Ring(0,1,4.5,5.9+breath*2,4.1);break;
            case Face.Nibble: Lozenge(0,0,13+4*Cos(age*13),7+Abs(Sin(age*8))*13,8);break;
            case Face.Curious: Trace("M-13 -2 Q-3 13 15 -2",7);break;
            default: Trace("M-20 -4 Q0 16 20 -4",7.8);break;
        }
        Pop();
        if(f is Face.Shy or Face.Grin or Face.Kiss or Face.Wink or Face.Snug or Face.Nibble){
            for(int i=-1;i<=1;i+=2){
#if TESTING
                if(CleanMark)d.PushOpacity(WinkProgress);
#endif
                Move(i*68,20);
                Dot(0,0,19,11,Halo("FF709F"));
                Line("M-8 -3 l-2 6 M0 -3 l-2 6 M8 -3 l-2 6",Ink("AA210D22"),6);
                Line("M-8 -3 l-2 6 M0 -3 l-2 6 M8 -3 l-2 6",Ink("FFA5BE"),3.8);Pop();
#if TESTING
                if(CleanMark)Pop();
#endif
            }
        }
        if(f==Face.Worried){
            Move(85,(gear==Accessory.Puppy?10:-29)+7*Sin(age*2.3));
            string drop="M0 -14 C-3 -7 -11 2 -7 8 C-3 15 7 12 8 5 Q8 0 0 -14";
            Line(drop,depth,4);Fill(drop,Ink("7EE7FF"));Dot(-3,3,1.75,2.4,Ink("D4FFFF"));Pop();
        }
        if(f==Face.Alarm){
            Move(gear==Accessory.Puppy?-91:-81,gear==Accessory.Puppy?19:-31);Trace("M-3 -1 l-11 -8 M7 -10 l-5 -11",4.8);Pop();
        }
        if(f is Face.Kiss or Face.Wonder or Face.Grin){
            for(int i=-1;i<=1;i+=2){
                double q=(age*.84+(i+1)*.23)%1;
                double size=(f==Face.Kiss?.41:.5)*Sin(PI*q)*amp;
                Move(i*(83+6*q),gear==Accessory.Puppy?28-q*28:-16-q*36); Rotate(i*(q*38-23));Scale(size,size);
                Lit(f==Face.Kiss?Heart:Star);Pop(3);
            }
        }
        if(f==Face.Sleep){
            double q=age*.36%1;
            d.PushOpacity(Sin(PI*q));Move(72+13*q,gear==Accessory.Puppy?18-q*19:-26-q*23);Scale(.7+q*.38,.7+q*.38);
            Trace("M-6 -6 H6 L-6 6 H6",4);Pop(3);
        }
        if(f==Face.Squash)Pop();
        Pop(3);
        if(dressed)Pop();
    }
    void Eye(int i){
        Move(50*i,-13);
        if(live&&t>blinkAt+.19){
            bool pair=!secondBlink&&Random.Shared.NextDouble()<.09+.13*B.M.Spunk;
            blinkAt=t+(pair?.16:2.1+Random.Shared.NextDouble()*3.45+B.M.Energy*.65);
            secondBlink=pair;
        }
        double s=live?t-blinkAt:(t+1.12)%4.35-.125;
        bool canBlink=f is Face.Calm or Face.Curious or Face.Shy or Face.Nibble or Face.Worried or Face.Brave;
        double blink=canBlink?Max(.1,1-Exp(-Pow(s/(.059+.023*(1-B.M.Energy)),2))):1;
        Scale(1,blink);
        if(bare)Dot(0,0,47,48,Halo("020913"));
        Dot(0,0,47,50,Halo(tone));
        bool focus=f==Face.Focus||f==Face.Brave;
#if TESTING
        if(CleanMark&&f==Face.Wink&&i==1&&WinkProgress<1){
            double close=Math.Min(1,WinkProgress*2);
            if(close<1)Lozenge(0,0,23+7*close,40-32*close,11);
            else{Scale(1,Math.Max(.18,2*WinkProgress-1));Trace("M-17 6 Q0 -20 17 6",10);Pop();}
            Pop(2);return;
        }
#endif
        if(f==Face.Fuming){
            Rotate(-i*22);Lozenge(0,4,28,19,9);Trace("M-19 -12 H19",6.8);Pop();
        }else if(f==Face.Sulk){
            double peek=Clamp((age-1.2)*3,0,1)-Clamp((age-2)*3,0,1);
            Lozenge(-6+12*peek,6,17,12,6);Trace("M-19 -5 H18",7);
        }else if(f==Face.Shy){
            double peek=Clamp((age-1.05)*2.5,0,1);
            Lozenge(-6+peek*11,9-peek*6,19,26+peek*10,10);
            Move(0,3);Scale(i,1);Trace("M-12 -23 Q0 -16 12 -17",4);Pop(2);
        }else if(f==Face.Tally){
            double scan=Sin(age*4.1);
            if(i>0&&age>1.55)Trace("M-15 1 l10 10 21 -23",7);
            else Lozenge(9*scan,age<1.5?6:-4,23,36,12);
        }else if(f==Face.Relief){
            Trace("M-16 -4 Q0 10 16 -4",8);
        }else if(f==Face.Brace&&i==1&&age>1.5){
            Lozenge(0,0,27,8+6*Sin(age*4),6);
        }else if(f==Face.Flinch || f==Face.Squash || f==Face.Brace){
            Scale(i,1);Trace("M15 -15 L-9 0 L15 15",8);Pop();
        }else if(f==Face.Rich){
            Trace("M0 -24 V24",5);
            Trace("M13 -12 C3 -24 -22 -10 -9 -3 C-5 0 17 3 12 12 C9 20 -7 20 -13 12",7);
        }else if(f==Face.Woozy){
            Rotate(age*164*i);Trace("M-15 0 C-11 -21 11 21 15 0",9);Pop();
        }else if(f==Face.Sip){
            Trace("M-15 -2 Q0 13 15 -2",8);
        }else if(f==Face.Peek){
            Ring(0,0,16,17,5);Lozenge(1,8,9,10,4);
        }else if(f==Face.Kiss){
            double k=1.05+Sin(age*8)*.09;Scale(k,k);Lit(Heart);Pop();
        }else if(f==Face.Wonder){
            Rotate(Sin(age*3.8)*11);Scale(1.38,1.42);Lit(Star);Pop(2);
        }else if(f==Face.Dazed){
            Rotate(age*237*i);
            Trace("M0 1 C-5 2 -5 -6 2 -6 C12 -6 12 10 0 11 C-18 12 -18 -16 1 -17 C13 -18 21 -10 21 2",5.5);
            Pop();
        }else if(f==Face.Judge){
            double shift=6*Clamp((age-.25)*8,0,1);
            Lozenge(-shift,6,18,19,8);
            Trace("M-19 -3 H19",8);
            if(i==1)Trace("M-13 -14 Q2 -23 16 -17",5.5);
        }else if(f==Face.Grin||f==Face.Snug||f==Face.Wink&&i==1){
            Trace("M-17 6 Q0 -20 17 6",10);
        }else if(f==Face.Sleep){
            Trace("M-17 1 Q0 12 17 1",7);
        }else if(f==Face.Alarm){
            Ring(0,0,16,20,8.5);
        }else if(f==Face.Teary){
            Trace("M-17 -3 Q0 6 17 -3",8);
            double y=(age*26+i*4+23)%28;
            Move(i*10,12+y);Scale(.51,.51);
            Lit("M0 -11 Q-17 10 0 11 Q17 10 0 -11Z");Pop(2);
        }else if(focus){
            Rotate((f==Face.Brave?-17:8)*i);
            Lozenge(0,1,36,17,6);Pop();
        }else if(f==Face.Worried){
            Rotate(i*13);Lozenge(0,4,19,29,9);Trace("M-14 -18 Q-6 -15 12 -19",6);Pop();
        }else{
            double h=f==Face.Curious?37+i*6:f==Face.Nibble?19+7*Sin(age*8):40+1.4*Sin(t*2);
            Lozenge(0,0,23,h,11);
        }
        Pop(2);
    }
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        double height=CanvasHeight(PreviewAccessory??B.M.Worn);
        double scale=Min(ActualWidth/256,ActualHeight/height);
        dc.PushTransform(new TranslateTransform((ActualWidth-256*scale)/2,(ActualHeight-height*scale)/2));
        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.DrawRoundedRectangle(Ink("01000000"),null,new Rect(30,height-144,196,110),48,48);
        live=true;
        Paint(dc,B.Now,B.Expression,B.Now-B.Since,B.P.Theme,B.P.Style);
        dc.Pop();dc.Pop();
    }
}
