using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using static System.Math;

namespace Pocket;

// The heading is session-only. The compass never opens another game connection.
sealed partial class Pet {
    Window? compassWindow;
    CompassDial? compass;
    bool compassEnabled;
    double compassNoticeUntil,compassFrame,compassLayoutAt;

    void SetCompass(bool on){
        compassEnabled=on;
        compassNoticeUntil=b.Now+4;
        TickCompass();
    }
    void TickCompass(){
        if(!compassEnabled||!IsVisible||replacing){
            if(compassWindow?.IsVisible==true)compassWindow.Hide();
            return;
        }
        float? value=phase==Stage.Online&&b.InFlight&&b.Now-sensedAt<=2.5?senses?.Heading:null;
        if(value==null){
            if(compassWindow?.IsVisible==true&&compass?.Bearing!=null)compassNoticeUntil=b.Now+4;
            if(b.Now>=compassNoticeUntil){
                if(compassWindow?.IsVisible==true)compassWindow.Hide();
                return;
            }
        }
        if(compassWindow==null){
            compass=new CompassDial();
            var win=compassWindow=new Window{
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false,
                AllowsTransparency=true,Background=Brushes.Transparent,Topmost=Topmost,IsHitTestVisible=false,
                Focusable=false,Title="Pip compass",Opacity=0,Width=CompassDial.Span,Height=CompassDial.Depth,
                Content=new System.Windows.Controls.Viewbox{Child=compass}
            };
            win.SourceInitialized+=(_,_)=>{
                var handle=new WindowInteropHelper(win).Handle;
                // WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW and WS_EX_TRANSPARENT.
                SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000A0);
            };
        }
        bool opening=!compassWindow.IsVisible;
        compass!.Update(value,opening?0:b.Now-compassFrame,phase==Stage.Online);
        compassFrame=b.Now;
        if(opening){compassWindow.Opacity=0;compassWindow.Show();}
        if(!opening&&b.Now<compassLayoutAt&&compassWindow.Topmost==Topmost)return;
        compassLayoutAt=b.Now+.4;
        var area=Forms.Screen.FromHandle(hwnd).WorkingArea;
        var scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width=Min(area.Width-12,(int)Round(CompassDial.Span*scale));
        int height=(int)Round(width*CompassDial.Depth/CompassDial.Span);
        int x=area.Left+(area.Width-width)/2,y=area.Top+(int)Round(8*scale);
        var w=new WindowInteropHelper(compassWindow).Handle;
        compassWindow.Topmost=Topmost;
        GetWindowRect(w,out var bounds);
        if(opening||bounds.L!=x||bounds.T!=y||bounds.R-bounds.L!=width||bounds.B-bounds.T!=height)
            SetWindowPos(w,IntPtr.Zero,x,y,width,height,0x14);
        if(!test)compassWindow.Opacity=1;
    }
}

// A foreshortened compass rose. The index stays fixed as the ship turns underneath it.
sealed class CompassDial : FrameworkElement {
    internal const double Span=560,Depth=90;
    const double Center=Span/2;
    static readonly string[] Winds={"N","NNE","NE","ENE","E","ESE","SE","SSE","S","SSW","SW","WSW","W","WNW","NW","NNW"};
    static readonly Typeface Face=new(new FontFamily("Bahnschrift, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static SolidColorBrush Ink(uint argb){
        var brush=new SolidColorBrush(Color.FromArgb((byte)(argb>>24),(byte)(argb>>16),(byte)(argb>>8),(byte)argb));
        brush.Freeze();return brush;
    }
    static Pen Stroke(Brush color,double width){
        var pen=new Pen(color,width);pen.Freeze();return pen;
    }
    static readonly Brush Ice=Ink(0xffedfbff),Sky=Ink(0xffa6dbff),Cyan=Ink(0xff6efbff),Shade=Ink(0xc6021c30);
    static readonly Pen Scale=Stroke(Ink(0xbc5eb5fa),1),Fine=Stroke(Ink(0xa685d5ff),1),
        Major=Stroke(Sky,1.7),Axis=Stroke(Cyan,2.3),Bloom=Stroke(Ink(0x3540d6ff),4);
    static readonly Brush Fade=Gradient(Colors.White),Glass=Gradient(Color.FromArgb(178,4,29,49));
    static Brush Gradient(Color middle){
        var g=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        var edge=Color.FromArgb(0,middle.R,middle.G,middle.B);
        g.GradientStops.Add(new(edge,0));g.GradientStops.Add(new(middle,.16));
        g.GradientStops.Add(new(middle,.84));g.GradientStops.Add(new(edge,1));
        g.Freeze();return g;
    }
    static Point At(double degrees,double lift=0){
        double a=degrees*PI/180;
        return new(Center+(281+lift*.32)*Sin(a),41+53*(1-Cos(a))-lift);
    }
    static StreamGeometry Path(params Point[] points){
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(points[0],true,true);
            for(int i=1;i<points.Length;i++)c.LineTo(points[i],true,false);
        }
        g.Freeze();return g;
    }
    static StreamGeometry Arc(bool fill){
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(At(-70),fill,fill);
            for(int n=-69;n<=70;n++)c.LineTo(At(n),true,false);
            if(fill)for(int n=70;n>=-70;n--)c.LineTo(At(n,36),true,false);
        }
        g.Freeze();return g;
    }
    static readonly Geometry Band=Arc(true),Rim=Arc(false),
        Pointer=Path(new(274,45),new(286,45),new(280,51)),
        Plate=Path(new(210,55),new(350,55),new(335,82),new(225,82));
    readonly Dictionary<(string,double,Brush),FormattedText> labels=new();
    double dpi;
    bool linked;
    int heading;
    internal double? Bearing{get;private set;}
    internal static int Rounded(double value)=>(int)Round(value,MidpointRounding.AwayFromZero)%360;
    internal static string Direction(int angle)=>Winds[(int)Round(angle/22.5)%16];
    internal static double Follow(double from,double to,double elapsed){
        double delta=IEEERemainder(to-from,360);
        if(elapsed<=0||elapsed>.35||Abs(delta)<.08||Abs(delta)>65)return to;
        return (from+delta*(1-Exp(-elapsed/.065))+360)%360;
    }
    internal CompassDial(){Width=Span;Height=Depth;IsHitTestVisible=false;}
    internal void Update(float? target,double elapsed,bool online){
        double? next=target is >=0 and <=360
            ?Bearing.HasValue?Follow(Bearing.Value,target.Value%360,elapsed):target.Value%360:null;
        int degrees=Rounded(target is >=0 and <=360?target.Value:0);
        if(Bearing==next&&linked==online&&heading==degrees)return;
        linked=online;Bearing=next;heading=degrees;InvalidateVisual();
    }
    void Text(DrawingContext dc,string text,double size,Brush color,Point at){
        var key=(text,size,color);
        if(!labels.TryGetValue(key,out var glyph)){
            glyph=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,size,color,dpi);
            labels.Add(key,glyph);
        }
        dc.DrawText(glyph,new Point(at.X-glyph.Width/2,at.Y-glyph.Height/2));
    }
    protected override void OnRender(DrawingContext dc){
        double scale=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if(scale!=dpi){labels.Clear();dpi=scale;}
        if(Bearing is not double course){
            dc.DrawRectangle(Glass,null,new Rect(124,11,312,31));
            dc.DrawLine(Scale,new(180,42),new(380,42));
            dc.DrawGeometry(Cyan,null,Pointer);
            Text(dc,linked?"Waiting for ship heading":"Waiting for telemetry",15,Ice,new(280,27));
            return;
        }
        dc.DrawGeometry(Glass,null,Band);
        dc.PushOpacityMask(Fade);
        dc.DrawGeometry(null,Bloom,Rim);
        dc.DrawGeometry(null,Scale,Rim);
        int first=(int)Ceiling((course-70)/2.5),last=(int)Floor((course+70)/2.5);
        for(int i=first;i<=last;i++){
            double offset=i*2.5-course;
            bool axis=i%18==0,major=i%6==0;
            double lift=axis?15:major?11:i%2==0?7:3.5;
            dc.DrawLine(axis?Axis:major?Major:Fine,At(offset,1),At(offset,lift));
            if(!major||Abs(offset)>64)continue;
            int degrees=(i*5/2+360)%360;
            string mark=axis?Direction(degrees):degrees.ToString("000",CultureInfo.InvariantCulture);
            Text(dc,mark,axis?16:13,axis?Cyan:Sky,At(offset,25));
        }
        dc.Pop();
        dc.DrawGeometry(Shade,null,Plate);
        dc.DrawLine(Scale,new(222,82),new(338,82));
        dc.DrawLine(Axis,new(209,55),new(216,68));
        dc.DrawLine(Axis,new(351,55),new(344,68));
        dc.DrawGeometry(null,Bloom,Pointer);
        dc.DrawGeometry(Cyan,null,Pointer);
        Text(dc,heading.ToString("000",CultureInfo.InvariantCulture)+"°",23,Ice,new(260,69));
        Text(dc,Direction(heading),16,Cyan,new(308,69));
    }
}
