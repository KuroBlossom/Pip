#if TESTING
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace Pocket;

sealed partial class Pet {
    void CheckCompass(){
        static void Check(bool condition,string message){
            if(!condition)throw new InvalidOperationException("Compass: "+message);
        }
        static byte[] Field(int number,params byte[] contents)=>[(byte)(number*8+2),(byte)contents.Length,..contents];
        static Sample Read(byte[] instruments,byte movement=3,byte role=1){
            var flight=Field(8,[..Field(1,8,1),..Field(3,instruments)]);
            return Sample.Read([..Field(1,8,1),..Field(3,Field(2,flight)),..Field(6,Field(2,8,movement,16,role))]);
        }
        static byte[] Heading(float value)=>[0x55,..BitConverter.GetBytes(value)];
        static Impression View(Sample s)=>Impression.Read(s,null,null);
        var sample=Read(Heading(247));
        var instrumentsOnly=Sample.Read([..Field(1,8,1),..Field(3,Field(2,Field(8,Field(3,Heading(123))))),..Field(6,Field(2,8,3,16,1))]);
        Check(View(instrumentsOnly).Heading==123&&!instrumentsOnly.HasFlight,"instruments without landing state");
        var reactions=new Reactions();
        reactions.Read(sample,1);
        Check(reactions.Senses?.Heading==247&&CompassDial.Direction(247)=="WSW","telemetry to dial");
        Check(View(Read(Heading(0))).Heading==0&&View(Read(Heading(360))).Heading==0&&
            View(Read([0x0d,..BitConverter.GetBytes(20f)])).Heading==0,"due north on the wire");
        Check(View(Read([])).Heading==null&&View(Read(Heading(float.NaN))).Heading==null&&
            View(Read(Heading(-1))).Heading==null&&View(Read(Heading(361))).Heading==null,"invalid readings");
        Check(View(Read(Heading(247),1,0)).Heading==null&&View(Read(Heading(247),2,0)).Heading==null&&
            View(Read(Heading(247),3,2)).Heading==null&&View(Read(Heading(247),3,3)).Heading==null,"walking, EVA and crew");
        Check(CompassDial.Rounded(359.6)==0&&CompassDial.Follow(359,1,.05)<1&&CompassDial.Follow(1,359,.05)>359,
            "shortest turn across north");
        var oldStage=phase;var oldFlight=b.InFlight;var oldMode=b.M.Speech;
        b.M.Speech=Talk.Off;phase=Stage.Online;b.InFlight=true;
        var update=new LinkUpdate(Stage.Online,"",Playing:true,Senses:reactions.Senses);
        ApplyTelemetry(update);TickCompass();
        Check(!compassEnabled&&compassWindow==null,"off by default");
        speech.Priority=3;speech.Until=b.Now+4;
        Respond(VoiceAction.CompassOn);
        Check(compassWindow?.IsVisible==true&&compass?.Bearing==247&&speech.Priority==3,"turn on without taking over alerts");
        var win=compassWindow!;
        var w=new WindowInteropHelper(win).Handle;
        Check(!win.ShowActivated&&!win.Focusable&&!win.IsHitTestVisible&&!win.ShowInTaskbar&&
            (GetWindowLong(w,-20)&0x080000a0)==0x080000a0,"non-activating click-through");
        GetWindowRect(w,out var rect);
        var area=Forms.Screen.FromHandle(hwnd).WorkingArea;
        Check(Math.Abs((rect.L+rect.R)-(area.Left+area.Right))<=2&&rect.T>=area.Top&&rect.T-area.Top<40,"top center");
        Respond(VoiceAction.CompassOn);
        Check(win==compassWindow&&win.IsVisible,"idempotent activation");
        void Preview(string file){
            win.UpdateLayout();
            var frame=new RenderTargetBitmap(1120,180,192,192,PixelFormats.Pbgra32);
            frame.Render(compass!);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(frame));
            using var output=File.Create("../hud-review/compass-"+file+".png");
            png.Save(output);
        }
        Preview("247");
        ApplyTelemetry(update with {Senses=View(Read(Heading(359)))});TickCompass();Preview("359");
        ApplyTelemetry(update with {Senses=View(Read(Heading(90)))});TickCompass();Preview("090");
        ApplyTelemetry(update with {Senses=View(Read(Heading(42),1,0))});TickCompass();
        Check(compass!.Bearing==null,"discard bearing after leaving seat");
        Preview("waiting");
        compassNoticeUntil=b.Now-1;TickCompass();
        Check(!win.IsVisible&&compassEnabled,"quiet standby");
        ApplyTelemetry(update);TickCompass();
        Check(win.IsVisible&&compass.Bearing==247,"reacquire");
        sensedAt=b.Now-3;TickCompass();Check(compass.Bearing==null,"stale");
        ApplyTelemetry(update);TickCompass();
        ApplyTelemetry(new(Stage.Retry,"Disconnected"));TickCompass();
        Check(compass.Bearing==null,"disconnect");
        ApplyTelemetry(update);TickCompass();
        Respond(VoiceAction.CompassOff);TickCompass();
        Check(!compassEnabled&&!win.IsVisible,"hide command");
        phase=oldStage;b.InFlight=oldFlight;b.M.Speech=oldMode;ClearTelemetry();Dismiss(true);
    }
}
#endif
