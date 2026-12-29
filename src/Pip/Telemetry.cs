using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Pocket;

// Minimal streaming client for the published sc.game.telemetry.v1 schema.
// Only the scalar fields used by Pip are decoded. Unknown fields are skipped.
ref struct Proto {
    ReadOnlySpan<byte> rest;
    public ReadOnlySpan<byte> Bytes;
    public ulong Number;
    public int Field,Wire;
    public float Float=>BitConverter.Int32BitsToSingle(unchecked((int)Number));
    public Proto(ReadOnlySpan<byte> input):this(){rest=input;}
    ulong Varint(){
        ulong n=0;
        for(int shift=0;shift<64;shift+=7){
            if(rest.IsEmpty)throw new InvalidDataException();
            byte v=rest[0];rest=rest[1..];
            if(shift==63&&v>1)throw new InvalidDataException();
            n|=((ulong)v&127)<<shift;
            if(v<128)return n;
        }
        throw new InvalidDataException();
    }
    ReadOnlySpan<byte> Take(ulong count){
        if(count>(ulong)rest.Length)throw new InvalidDataException();
        var taken=rest[..(int)count];rest=rest[(int)count..];return taken;
    }
    public bool Next(){
        if(rest.IsEmpty)return false;
        ulong tag=Varint();
        if(tag<8||tag>uint.MaxValue)throw new InvalidDataException();
        Field=(int)(tag>>3);Wire=(int)tag&7;
        Bytes=default;Number=0;
        switch(Wire){
            case 0:Number=Varint();break;
            case 1:Number=BinaryPrimitives.ReadUInt64LittleEndian(Take(8));break;
            case 2:Bytes=Take(Varint());break;
            case 5:Number=BinaryPrimitives.ReadUInt32LittleEndian(Take(4));break;
            default:throw new InvalidDataException();
        }
        return true;
    }
    public bool Child(int field,out Proto p){
        var reader=this;
        while(reader.Next())if(reader.Field==field&&reader.Wire==2){p=new Proto(reader.Bytes);return true;}
        p=default;return false;
    }
    public string Text(int field,int limit=256){
        var reader=this;
        while(reader.Next())if(reader.Field==field&&reader.Wire==2&&reader.Bytes.Length<=limit)return System.Text.Encoding.UTF8.GetString(reader.Bytes);
        return "";
    }
    public double? Precise(int field){
        var r=this;
        while(r.Next())if(r.Field==field&&r.Wire==1){
            var value=BitConverter.Int64BitsToDouble(unchecked((long)r.Number));
            return double.IsFinite(value)?value:null;
        }
        return null;
    }
    public float? Scalar(int field){
        var reader=this;while(reader.Next())if(reader.Field==field&&reader.Wire==5&&float.IsFinite(reader.Float))return reader.Float;
        return null;
    }
    // Heading is a non-optional proto3 float. Due north can be omitted on the wire.
    // An empty instrument packet or a corrupt value must never become a north indication.
    public float? CompassHeading(){
        var reader=this;
        bool populated=false;
        while(reader.Next()){
            if(reader.Field==10)return reader.Wire==5&&reader.Float is >=0 and <=360?reader.Float%360:null;
            if(reader.Field is >=1 and <=9&&reader.Wire==5&&float.IsFinite(reader.Float))populated=true;
        }
        return populated?0f:null;
    }
    public ulong UInt(int field){
        var reader=this;while(reader.Next())if(reader.Field==field&&reader.Wire==0)return reader.Number;
        return 0;
    }
    public float Real(int field){
        var reader=this;while(reader.Next())if(reader.Field==field&&reader.Wire==5)return float.IsFinite(reader.Float)?reader.Float:0;
        return 0;
    }
}
partial struct Sample {
    public Drive Jump;
    public long GameTime;
    public int? Decoys,Noise,Movement,Operator,CrewRole;
    public bool? Armistice,Breathable,DoorsOpen,BoostCritical,Coupled;
    public bool Tracked;
    public Contract? Job;
    public string? Craft;
    public ShipPower? Power;
    public int Master;
    public bool Spooling,ArmedPreset;
    public int Preset,PoweredGuns,Guns;
    public SystemGroup Normal,Offline,Major,Minor;
    public float? Temperature,Pulse,Boost,Shaker,Radiation,Heading;
    public float Gunfire;
    public bool Proximity;
    public ulong Sequence;
    public bool HasHeader,HasPilot,HasFlight,Landed,Quantum,Missile,Nav;
    public float? Vertical;
    public float? Shield,Oxygen,Health,Hunger,Thirst,Ship,Hydrogen,QuantumFuel,G;
    public float Speed,Altitude;
    public bool Hit,Pyro,HasLocation,GearDown;
    public long? Balance;
    public int? Crime,Intox;
    public string? Place;
    public LocalFix? TradingFix;
    public Event? Life;
    public static Sample Read(ReadOnlySpan<byte> bytes){
        Proto packet=new(bytes);Sample s=new();
        s.HasHeader=packet.Child(1,out var header);s.Sequence=header.UInt(1);s.GameTime=(long)header.UInt(2);s.ReadEquipment(packet);
        if(packet.Child(3,out var vehicle)&&vehicle.Child(2,out var state)){
            s.ReadShip(state);
            if(state.Child(8,out var flight)){
                if(flight.Child(1,out var mechanical)){
                    s.HasFlight=true;
                    s.Landed=mechanical.UInt(1)!=0;
                    s.GearDown=mechanical.UInt(2)==3;
                }
                // The compass does not need gear or landing state to read the instruments.
                bool available=flight.Child(3,out var instruments);
                if(available)s.Heading=instruments.CompassHeading();
                if(s.HasFlight&&available){
                    s.Vertical=instruments.Scalar(8);s.Speed=instruments.Real(1);
                    s.Hydrogen=instruments.Scalar(2);s.QuantumFuel=instruments.Scalar(3);
                    s.Altitude=instruments.Real(7);
                    if(instruments.Child(4,out var meter))s.G=meter.Real(1);
                }
            }
            if(state.Child(10,out var shields))s.Shield=shields.Real(1);
            s.Ship=state.Scalar(11);
            if(state.Child(7,out var warnings)){
                s.Missile=warnings.UInt(10) is >=3 and <=6;
                s.Hit=warnings.UInt(9) is >=3 and <=6;
            }
            if(state.Child(12,out var master)){
                s.Master=(int)master.UInt(1);s.Nav=s.Master==1;
                s.Spooling=s.Master!=0&&master.UInt(2)==0;
            }
            if(state.Child(13,out var travel)){
                s.Jump=Drive.Read(travel);s.Quantum=s.Jump.State==DriveState.Traveling;
            }
        }
        if(packet.Child(5,out var events)){
            while(events.Next())if(events.Field==1&&events.Wire==2){
                var ev=new Proto(events.Bytes);
                s.Life=ev.UInt(1) switch {2=>Event.Lost,6=>Event.Down,5=>Event.Safe,_=>s.Life};
            }
        }
        s.HasPilot=packet.Child(6,out var player);
        if(s.HasPilot)s.ReadSuit(player);
        if(s.HasPilot&&player.Child(1,out var vitals)){
            if(vitals.Child(1,out var hp)&&hp.Real(2)>0)s.Health=hp.Real(1)/hp.Real(2);
            if(vitals.Child(2,out var oxygen)&&oxygen.Real(2)>0)s.Oxygen=oxygen.Real(1)/oxygen.Real(2);
            if(vitals.Child(3,out var food)&&food.Real(2)>0)s.Hunger=food.Real(1)/food.Real(2);
            if(vitals.Child(4,out var water)&&water.Real(2)>0)s.Thirst=water.Real(1)/water.Real(2);
            s.Intox=(int)vitals.UInt(10);
        }
        if(s.HasPilot&&player.Child(2,out var actor)){
            s.Balance=unchecked((long)actor.UInt(4));
            if(actor.Child(6,out var location)){
                s.Armistice=location.UInt(3)!=0;
                s.Crime=(int)actor.UInt(8);
                int level=0;
                var names=new System.Text.StringBuilder();
                string system="";
                while(location.Next()){
                    if(location.Field!=1||location.Wire!=2)continue;
                    var place=new Proto(location.Bytes);
                    string id=place.Text(1),name=place.Text(2);
                    if(level<12){
                        if(id.Length>0)names.Append(id).Append('|');
                        if(name.Length>0)names.Append(name).Append('|');
                    }
                    if(level++==0){
                        foreach(var candidate in new[]{"Stanton","Pyro","Nyx"})
                            if(id.StartsWith(candidate,StringComparison.OrdinalIgnoreCase)||name.StartsWith(candidate,StringComparison.OrdinalIgnoreCase)){
                                system=candidate;break;
                            }
                        s.HasLocation=id.Length+name.Length>0;
                        s.Pyro=id.StartsWith("Pyro",StringComparison.OrdinalIgnoreCase)||name.Equals("Pyro",StringComparison.OrdinalIgnoreCase)||name.Equals("Pyro system",StringComparison.OrdinalIgnoreCase);
                    }else if(level>=3 && id.Length+name.Length>0){
                        s.Place=id.Length>0?id:name;
                    }
                }
                if(s.HasLocation&&!s.Quantum)s.TradingFix=new LocalFix(system,names.ToString());
            }
        }
        if(!s.HasHeader)throw new InvalidDataException("Missing stream header.");
        return s;
    }
}

// Ephemeral baselines belong to one local session. No names or balances are saved.
sealed partial class Reactions {
    Sample? previous;
    double lowAlert=-60,lastMissile=-30,lastLand=-4;
    double airborneAt=double.NaN,fallAt=double.NaN,speedAt=double.NaN;
    // A sample-based estimate of descent, never a damage or impact reading.
    Event? Touchdown(Sample s,Sample? prior,double time){
        const double window=.32,fastDescent=-4.5;
        double stamp=s.GameTime>0?s.GameTime*.001:time;
        if(!s.HasFlight||prior is not Sample old||!old.HasFlight||old.Landed||
           (old.GameTime>0)!=(s.GameTime>0)||old.GameTime>s.GameTime)
            airborneAt=fallAt=speedAt=double.NaN;
        if(!s.HasFlight)return null;
        if(!s.Landed){
            if(double.IsNaN(airborneAt))airborneAt=stamp;
            if(s.Vertical is float rate&&!s.Quantum){
                speedAt=stamp;
                if(rate<fastDescent)fallAt=stamp;
            }
            return null;
        }
        if(prior is not {HasFlight:true,Landed:false})return null;
        bool bounce=time-lastLand<1.5;
        lastLand=time;RestartService(s,time);
        bool measured=!bounce&&stamp-airborneAt>.6&&stamp-speedAt<window&&!s.Quantum;
        bool fast=stamp-fallAt<window;
        airborneAt=fallAt=speedAt=double.NaN;
        return measured?(fast?Event.Bump:Event.Land):null;
    }
    double jumpAt=double.NaN,hitAt=-50,threatAt=-50,serviceAt=-1,quietAt=-50;
    bool combat,cruised,underFire,shipLow;
    float? baseH,baseQ,baseShip;
    bool? wasPyro;
    string? currentPlace;
    readonly System.Collections.Generic.HashSet<string> visited=new(StringComparer.OrdinalIgnoreCase);
    readonly System.Collections.Generic.Dictionary<Event,double> delivered=new();
    static bool Cross(float? before,float? after,float low)=>before>low&&after<=low;
    static bool Gain(float? now,float? start)=>now.HasValue&&start.HasValue&&now-start>=.015f;
    bool Ready(Event e,double seconds,double t){
        if(delivered.TryGetValue(e,out var prev)&&t-prev<seconds)return false;
        delivered[e]=t;return true;
    }
    void RestartService(Sample s,double time){
        baseH=s.Hydrogen;baseQ=s.QuantumFuel;baseShip=s.Ship;serviceAt=time;
    }
    Event? ReadCore(Sample s,double time,bool shieldDrop){
        var prior=previous;previous=s;
        var touchdown=Touchdown(s,prior,time);
        if(s.Quantum){
            if(double.IsNaN(jumpAt))jumpAt=time;
        }else{jumpAt=double.NaN;cruised=false;}
        bool enteredPyro=false,home=false;
        if(s.HasLocation){
            enteredPyro=s.Pyro&&wasPyro==false;
            wasPyro=s.Pyro;
            if(!s.Quantum&&s.Place!=currentPlace){
                currentPlace=s.Place;
                if(s.Place!=null){
                    if(visited.Count>=64)visited.Clear();
                    home=!visited.Add(s.Place);
                }
            }
        }
        if(!s.HasPilot && prior?.HasPilot==true){currentPlace=null;wasPyro=null;combat=false;underFire=false;}
        if(!s.HasFlight||prior?.HasFlight!=true||serviceAt<0||time-serviceAt>15)RestartService(s,time);
        if(s.Ship is >.32f)shipLow=false;
        if(s.Life.HasValue){combat=false;underFire=false;RestartService(s,time);return s.Life;}
        if(prior is not Sample old)return null;
        if(old.HasPilot&&s.HasPilot&&time-lowAlert>12){
            if(Cross(old.Oxygen,s.Oxygen,.75f)){lowAlert=time;return Event.Danger;}
            if(Cross(old.Health,s.Health,.4f)){lowAlert=time;return Event.Health;}
        }
        if(s.Hit||s.Missile){threatAt=time;combat=true;}
        if(!shipLow&&Cross(old.Ship,s.Ship,.2f)){shipLow=true;return Event.Critical;}
        if(s.Missile&&!old.Missile&&time-lastMissile>3){lastMissile=time;return Event.Missile;}
        if(shieldDrop)return Event.Shields;
        if(s.Hit){
            bool fresh=!old.Hit;
            if(fresh && time-hitAt>4){hitAt=time;underFire=false;return Event.Hit;}
            if(!underFire && time-hitAt<4 && (fresh||time-hitAt>1.5)){underFire=true;return Event.Barrage;}
        }
        if((Cross(old.Hydrogen,s.Hydrogen,.15f)||Cross(old.QuantumFuel,s.QuantumFuel,.15f))&&Ready(Event.LowFuel,65,time))return Event.LowFuel;
        if(!old.Quantum&&s.Quantum)return Event.Jump;
        if(s.HasFlight&&old.HasFlight){
            if(!s.Landed&&old.Landed&&time-lastLand>1.3)return Event.Launch;
            if(touchdown!=null)return touchdown;
        }
        if(combat&&time-threatAt>16&&s.HasFlight&&!s.Hit&&!s.Missile&&!s.Nav&&s.Ship is not <=.2f){
            combat=false;underFire=false;
            if(time-quietAt>30){quietAt=time;return Event.Recovered;}
        }
        if(s.HasPilot&&old.HasPilot){
            if(s.Crime>old.Crime&&Ready(Event.Crime,15,time))return Event.Crime;
            if(s.Intox is >0 && old.Intox==0 && Ready(Event.Tipsy,30,time))return Event.Tipsy;
            if(Cross(old.Hunger,s.Hunger,.2f)&&Ready(Event.Hungry,75,time))return Event.Hungry;
            if(Cross(old.Thirst,s.Thirst,.2f)&&Ready(Event.Thirsty,75,time))return Event.Thirsty;
            if(enteredPyro&&Ready(Event.Pyro,120,time))return Event.Pyro;
        }
        if(s.HasFlight&&old.HasFlight&&!s.Quantum){
            if(!s.Landed&&s.GearDown&&!old.GearDown&&Ready(Event.Approach,12,time))return Event.Approach;
            if(s.G.HasValue&&Math.Abs(s.G.Value)>6&&Math.Abs(old.G??0)<=6&&Ready(Event.Strain,20,time))return Event.Strain;
            if(!s.Landed&&!s.GearDown&&s.Altitude is >0 and <50&&s.Speed>100&&
               (old.Altitude>=50||old.Speed<=100)&&Ready(Event.Low,25,time))return Event.Low;
            bool filling=Gain(s.Hydrogen,baseH)||Gain(s.QuantumFuel,baseQ);
            bool repaired=Gain(s.Ship,baseShip);
            if(!s.Ship.HasValue||!baseShip.HasValue||s.Ship<baseShip)baseShip=s.Ship;
            if(!s.Hydrogen.HasValue||!baseH.HasValue||s.Hydrogen<baseH)baseH=s.Hydrogen;
            if(!s.QuantumFuel.HasValue||!baseQ.HasValue||s.QuantumFuel<baseQ)baseQ=s.QuantumFuel;
            if(repaired){baseShip=s.Ship;if(Ready(Event.Repair,35,time))return Event.Repair;}
            if(filling){baseH=s.Hydrogen;baseQ=s.QuantumFuel;if(Ready(Event.Refill,35,time))return Event.Refill;}
        }
        if(s.HasPilot&&old.HasPilot&&s.Balance is >0&&old.Balance is >0){
            decimal delta=(decimal)s.Balance.Value-old.Balance.Value;
            if(delta>=50000&&Ready(Event.Gain,12,time))return Event.Gain;
            if(delta<=-50000&&Ready(Event.Spend,12,time))return Event.Spend;
        }
        if(home&&Ready(Event.Home,100,time))return Event.Home;
        if(s.Quantum&&!cruised&&time-jumpAt>32&&s.Jump.Eta is not <=45){cruised=true;return Event.Cruise;}
        return null;
    }
}

sealed class SessionError:Exception {
    public string Code {get;}
    public SessionError(string message,string code):base(message){Code=code;}
}

static class LocalStream {
    internal const string Path="/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream";
    static async Task<bool> ReadChunk(Stream stream,Memory<byte> bytes,CancellationToken token){
        int total=0;
        while(total<bytes.Length){
            int n=await stream.ReadAsync(bytes[total..],token).ConfigureAwait(false);
            if(n==0){if(total==0)return false;throw new EndOfStreamException();}
            total+=n;
        }
        return true;
    }
    static void CheckStatus(HttpHeaders headers){
        if(!headers.TryGetValues("grpc-status",out var values))return;
        foreach(string value in values){
            if(value=="0")continue;
            string message=value switch{
                "16"=>"Check the telemetry passphrase",
                "8"=>"Wait a moment before retrying",
                "12"=>"Incompatible telemetry version",
                "14"=>"Game telemetry unavailable",
                _=>"Game ended the stream"
            };
            throw new SessionError(message,value);
        }
    }
    public static async Task Read(string pass,Action<Sample> receive,CancellationToken cancel
#if TESTING
        ,int port=2942
#endif
    ){
#if !TESTING
        const int port=2942;
#endif
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        using var http=new HttpClient(new SocketsHttpHandler{
            AllowAutoRedirect=false,UseProxy=false,UseCookies=false,
            ConnectTimeout=TimeSpan.FromSeconds(4)
        }){Timeout=Timeout.InfiniteTimeSpan};
        using var message=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:"+port+Path){
            Version=HttpVersion.Version20,VersionPolicy=HttpVersionPolicy.RequestVersionExact,
            Content=new ByteArrayContent(new byte[5])
        };
        message.Content.Headers.ContentType=new MediaTypeHeaderValue("application/grpc");
        message.Headers.Authorization=new AuthenticationHeaderValue("Bearer",pass);
        message.Headers.TE.ParseAdd("trailers");
        cts.CancelAfter(6500);
        using var response=await http.SendAsync(message,HttpCompletionOption.ResponseHeadersRead,cts.Token).ConfigureAwait(false);
        CheckStatus(response.Headers);
        if((int)response.StatusCode is 401 or 403)throw new SessionError("Check the telemetry passphrase","16");
        if((int)response.StatusCode==429)throw new SessionError("Wait a moment before retrying","8");
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentType?.MediaType?.StartsWith("application/grpc",StringComparison.OrdinalIgnoreCase)!=true)throw new InvalidDataException();
        using var stream=await response.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
        byte[] header=new byte[5],body=new byte[4096];
        ulong? seq=null;
        while(await ReadChunk(stream,header,cts.Token).ConfigureAwait(false)){
            int count=BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1));
            if(count<=0||count>1048576||header[0]!=0)throw new InvalidDataException();
            if(body.Length<count)body=new byte[count];
            if(!await ReadChunk(stream,body.AsMemory(0,count),cts.Token).ConfigureAwait(false))throw new EndOfStreamException();
            var sample=Sample.Read(body.AsSpan(0,count));
            Array.Clear(body,0,count);
            if(sample.Sequence==seq)continue;
            seq=sample.Sequence;
            cts.CancelAfter(8500);
            receive(sample);
        }
        CheckStatus(response.TrailingHeaders);
    }
}
