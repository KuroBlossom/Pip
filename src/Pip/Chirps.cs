using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;
using static System.Math;

namespace Pocket;

static class Chirps {
    internal const double Gain=3000;
    public static void Play(Event e,bool angry){
        var notes=e switch{
            Event.Missile or Event.Shields => new[]{960,720,515},
            Event.Bump when angry => new[]{510,410,485,278},
            Event.Danger or Event.Bump => new[]{524,439,323},
            Event.Pat => new[]{742,934,1111},
            Event.Final => new[]{990,1320,990},
            Event.Aligned => new[]{710,1065},
            Event.Drop => new[]{1175,881,588},
            Event.Jump => new[]{588,881,1175,1567},
            Event.Land or Event.Snack =>new[]{523,659,780,1047},
            Event.Lost or Event.Down =>new[]{440,329,293},
            _=>new[]{660,880}
        };
        _=Task.Run(()=>{
            try{
                const int rate=22050, len=2700;
                using var ms=new MemoryStream();using var w=new BinaryWriter(ms);
                w.Write(0x46464952);w.Write(36+notes.Length*len*2);w.Write(0x45564157);
                w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
                w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
                w.Write(0x61746164);w.Write(notes.Length*len*2);
                foreach(int hz in notes)for(int j=0;j<len;j++){
                    double a=(double)j/len,phase=2*PI*hz*j/rate*(.96+.07*a);
                    w.Write((short)(Gain*Sin(phase)*Min(1,a*10)*Pow(1-a,1.5)));
                }
                ms.Position=0;using var player=new SoundPlayer(ms);player.PlaySync();
            }catch{}
        });
    }
}
