using System;
using System.Windows.Media;
using static System.Math;
namespace Pocket;

sealed partial class Portrait {
    // Previews can inspect locked art. Live portraits only draw the saved selection.
    internal Accessory? PreviewAccessory;
    bool solid;
    Brush Trim(string color,string highlight)=>solid?Ink(color):Led(color,highlight);
    void Panel(string path,double width=4.7){
        Fill(path,depth);
        d.PushOpacity(.22);Fill(path,main);Pop();
        Trace(path,width);
    }
    void DrawAccessory(Accessory item){
        bool relaxed=f is Face.Snug or Face.Sleep or Face.Shy or Face.Sulk or Face.Teary;
        bool alert=f is Face.Curious or Face.Wonder;
        bool hold=f is Face.Alarm or Face.Flinch;
        double bounce=hold?0:Sin(age*15)*Exp(-age*3);
        var rose=Trim("F58FAE","FFD9E7");
        var brass=Trim("FFB955","FFE2A9");
        if(item is Accessory.Cat or Accessory.Puppy or Accessory.Bunny){
            for(int side=-1;side<=1;side+=2){
                Scale(side,1);
                // A short twitch at a time, at a slightly different cadence for each Pip.
                double beat=(t*(.9+.2*B.M.Spunk)+B.M.Seed%13+side*2.73)%7.2;
                if(beat<0)beat+=7.2;
                double flick=beat<.36&&f!=Face.Sleep?Sin(beat*24)*Sin(beat*PI/.36):0;
                double focus=alert&&side>0?-7:0;
                if(item==Accessory.Cat){
                    Move(51,-55);
                    Rotate(hold?0:(relaxed?16:0)+focus+11*flick+6*bounce+1.8*Sin(t*2.4+side));
                    Dot(2,-10,43,40,Halo(tone));
                    Panel("M-29 -2 Q-10 -26 18 -41 Q24 -44 26 -34 Q32 -10 27 6 Q0 -4 -29 -2Z",5);
                    Fill("M-9 -10 Q0 -20 16 -28 L18 -9 Q4 -13 -9 -10Z",rose);
                }else if(item==Accessory.Puppy){
                    Move(65,-53);
                    Rotate(hold?0:(relaxed?4:0)+focus*.45+3*flick+7*bounce+3*Sin(t*2.8+side)-side*Bank*.25);
                    Dot(26,12,40,50,Halo(tone));
                    Panel("M-11 -3 C-4 -14 15 -17 27 -7 C39 3 48 22 47 36 C46 49 36 55 24 48 C14 42 19 15 11 6 Q6 0 -7 4 Q-16 5 -11 -3Z");
                    Line("M-4 -3 Q15 -10 22 6",main,3.6);
                    Line("M27 33 Q27 41 34 41",rose,3.8);
                }else{
                    Move(28,-51);
                    Rotate(hold?0:(relaxed?20:0)+focus+7*flick+6*bounce+side*3*Sin(t*2.2));
                    Dot(7,-25,30,45,Halo(tone));
                    Panel("M-11 -1 C-17 -25 -13 -61 7 -61 C28 -60 17 -18 9 -2 Q-1 4 -11 -1Z");
                    Line("M-2 -10 Q-5 -32 6 -48",rose,6.5);
                }
                Pop(3);
            }
            return;
        }
        Move(0,-54+2*bounce);
        Dot(0,-18,85,42,Halo(tone));
        switch(item){
            case Accessory.Cap:
                Rotate(-3);
                Panel("M-50 -5 C-51 -47 -20 -49 2 -47 Q44 -44 47 -6 Q5 -14 -50 -5Z");
                Line("M-11 -44 Q7 -39 11 -13",main,3);
                Lozenge(-8,-49,14,6,3);
                Lit("M-50 1 Q7 -7 47 0 L73 12 Q77 17 66 17 Q42 17 8 6 Q-19 3 -49 8 Z");
                Line("M-31 -26 l7 7 12 -13",main,5);
                Pop();break;
            case Accessory.Beanie:
                Rotate(3);
                Move(-4+(hold?0:Sin(t*2.7)*1.6),-49);Ring(0,0,10,10,4);Pop();
                Panel("M-45 -12 Q-42 -45 -2 -45 Q40 -44 45 -12Z");
                Line("M-22 -13 Q-20 -32 -8 -41 M23 -13 Q20 -32 8 -41 M0 -13 V-40",main,2.8);
                Panel("M-49 -14 H49 Q53 -14 53 -10 V1 Q53 6 49 6 H-49 Q-53 6 -53 1 V-10 Q-53 -14 -49 -14Z",4.5);
                Line("M23 -8 H36 V0 H23 Z",rose,3.8);Pop();break;
            case Accessory.Western:
                Rotate(hold?0:2*Sin(t*1.25)+4*bounce);
                var primary=main;main=brass;
                Panel("M-43 -9 L-34 -40 Q-31 -51 -15 -45 Q0 -38 16 -45 Q34 -52 36 -37 L43 -9Z");
                Line("M-39 -22 Q0 -15 40 -22",primary,5);
                Panel("M-88 -18 Q-74 -9 -43 -10 Q0 -5 43 -10 Q74 -9 88 -18 Q80 8 43 5 Q0 0 -43 5 Q-80 9 -88 -18Z");
                main=primary;Fill("M0 -29 L8 -19 L0 -9 L-8 -19Z",main);Pop();break;
            case Accessory.Captain:
                Panel("M-49 -13 L-68 -32 Q-71 -38 -61 -41 Q-7 -49 0 -51 Q8 -49 61 -41 Q71 -38 68 -32 L49 -13Z");
                Line("M-22 -32 L0 -23 L22 -32 M-11 -33 L0 -42 L11 -33 L0 -25Z",brass,4);
                Line("M-46 -6 H46",brass,4);
                Panel("M-43 1 Q0 -1 43 1 Q30 14 0 13 Q-30 14 -43 1Z",4);break;
            case Accessory.Crown:
                Rotate(5);
                Panel("M-39 -9 L-52 -43 L-25 -26 L-2 -50 L21 -26 L46 -43 L37 -9Z");
                Lozenge(-1,0,79,8,4);
                Fill("M-2 -36 L6 -25 L-2 -15 L-10 -25Z",brass);
                Dot(-52,-43,5.6,5.6,brass);Dot(-2,-50,5.6,5.6,brass);Dot(46,-43,5.6,5.6,brass);
                Pop();break;
        }
        Pop();
    }
}
