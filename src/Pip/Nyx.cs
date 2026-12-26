using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace Pocket;

// Narrow snapshot only. No account, ship, contract, shard or raw frames enter the archive.
readonly record struct NyxPoint(long Server,long Universe,string Area,string Mode,float? Temp,float? Pressure,
    float? Density,float? ASL,float? AGL,float? Vertical,float? Speed,float? Core,float? Radiation,bool? Air,bool? Compensation){
    static string Key(string x)=>x.Trim().Replace(" ","").Replace("-","").Replace("_","").ToLowerInvariant();
    static bool IsSystem(string x)=>Key(x) is "nyx" or "nyxsystem";
    static bool IsPlanet(string x)=>Key(x) is "nyxi" or "nyx1" or "nyx01" or "nyxⅰ";
    public static bool SystemMatches(string id,string name)=>IsSystem(id)||IsSystem(name);
    public static bool PlanetMatches(string id,string name)=>IsPlanet(id)||IsPlanet(name);
    static string AreaName(string? area){
        if(string.IsNullOrWhiteSpace(area))return "";
        var s=new string(HudText.Clean(area).Where(c=>char.IsLetterOrDigit(c)||c is ' ' or '-' or '.' or '_' or '(' or ')').Take(84).ToArray()).Trim();
        return s.Length>0&&s[0]=='-'?"Site "+s:s;
    }
    public static NyxPoint? Read(Sample s){
        if(!s.HasPilot||!s.HasHeader||!s.HasLocation||!s.NyxOne||s.Quantum||s.World!=3)return null;
        if(s.Temperature==null&&s.Pressure==null&&s.Density==null)return null;
        var mode=s.HasFlight?s.Landed?"landed":"flying":s.Movement switch{1=>"foot",2=>"eva",3=>"seated",_=>"unknown"};
        return new(s.GameTime,s.UniverseTime,AreaName(s.LocalArea),mode,s.Temperature,s.Pressure,s.Density,
            s.SeaLevel,s.Ground,s.Vertical,s.AirSpeed,s.BodyC,s.Radiation,s.Breathable,s.WindCompensation);
    }
    public static string Number(float? n,string format="0.#######")=>n?.ToString(format,CultureInfo.InvariantCulture)??"";
    public string Reading{
        get{
            var parts=new List<string>();
            if(Temp!=null)parts.Add(Number(Temp,"0.#")+" °C");
            if(Pressure!=null)parts.Add(Number(Pressure,"0.####")+" atm");
            if(Density!=null)parts.Add(Number(Density,"0.####")+" kg/m³");
            if(ASL!=null)parts.Add(Number(ASL,"0")+" m ASL");
            return string.Join("    ·    ",parts);
        }
    }
}
enum SkyMark { Clear, Rain, Storm, Snow, Fog }
readonly record struct Drift(float? Temp,float? Pressure,float? Density);
readonly record struct SkyRow(DateTimeOffset Utc,NyxPoint Reading,SkyMark? Label,Drift Before,string Visit,long Age,
    SkyMark? Guess=null,int? Lead=null){
    public const string Header="utc,server_unix_ms,universe_unix_ms,planet,area,mode,visit,seconds,temperature_c,pressure_atm,density_kg_m3,altitude_asl_m,altitude_agl_m,vertical_m_s,speed_m_s,body_c,radiation_rate,breathable,wind_compensation,observed,prior_temp_delta_c,prior_pressure_delta_atm,prior_density_delta_kg_m3,experimental_guess,lead_seconds";
    static string N(float? n)=>NyxPoint.Number(n);
    static string Time(long t)=>t>0?t.ToString(CultureInfo.InvariantCulture):"";
    static string Flag(bool? b)=>b==null?"":b.Value?"1":"0";
    public string Csv(){
        var r=Reading;
        return string.Join(",",Utc.ToString("O",CultureInfo.InvariantCulture),Time(r.Server),Time(r.Universe),"Nyx I",r.Area,r.Mode,Visit,
            Age.ToString(CultureInfo.InvariantCulture),N(r.Temp),N(r.Pressure),N(r.Density),N(r.ASL),N(r.AGL),N(r.Vertical),
            N(r.Speed),N(r.Core),N(r.Radiation),Flag(r.Air),Flag(r.Compensation),Label?.ToString()??"",N(Before.Temp),N(Before.Pressure),N(Before.Density),
            Guess?.ToString()??"",Lead?.ToString(CultureInfo.InvariantCulture)??"");
    }
}

// Rebuild the experiment from the observation ledger, one label at a time.
// Score only guesses persisted BEFORE the observation. No path to alerts.
sealed class SkyStudy {
    sealed class Conditions {
        public int Count,WithDensity;
        double temperature,pressure,density;
        public void Include(double t,double p,float? d){
            Count++;temperature+=(t-temperature)/Count;pressure+=(p-pressure)/Count;
            if(d is float value){WithDensity++;density+=(value-density)/WithDensity;}
        }
        public double Distance(double t,double p,float? d){
            double dt=(t-temperature)/2.0,dp=(p-pressure)/.005,dd=d.HasValue?(d.Value-density)/.005:0;
            return dt*dt+dp*dp+dd*dd;
        }
    }
    sealed class Group {
        public readonly Conditions Calm=new(),Storm=new();
        public DateTimeOffset Last=DateTimeOffset.MinValue;
    }
    readonly Dictionary<string,Group> groups=new();
    public int Marks,Storms,Clear,CorrectStorm,CorrectClear,TestStorm,TestClear;
    public SkyMark? Compare(NyxPoint r,Drift change){
        if(change.Temp is not float t||change.Pressure is not float p||
           !groups.TryGetValue(r.Area+"/"+r.Mode,out var g)||g.Calm.Count<3||g.Storm.Count<3)return null;
        float? density=g.Calm.WithDensity>=3&&g.Storm.WithDensity>=3?change.Density:null;
        double dry=g.Calm.Distance(t,p,density),wet=g.Storm.Distance(t,p,density);
        if(!double.IsFinite(dry+wet)||Math.Abs(dry-wet)<1e-8)return null;
        return wet<dry?SkyMark.Storm:SkyMark.Clear;
    }
    public void Learn(string line){
        var f=line.Split(',');
        if(f.Length!=25||f[3]!="Nyx I"||!Enum.TryParse<SkyMark>(f[19],out var label)||
           !DateTimeOffset.TryParseExact(f[0],"O",CultureInfo.InvariantCulture,DateTimeStyles.None,out var stamp))return;
        Marks++;
        if(label is not (SkyMark.Clear or SkyMark.Storm)||f[5] is not ("foot" or "landed")||
            !float.TryParse(f[20],NumberStyles.Float,CultureInfo.InvariantCulture,out var t)||!float.IsFinite(t)||
            !float.TryParse(f[21],NumberStyles.Float,CultureInfo.InvariantCulture,out var p)||!float.IsFinite(p))return;
        string key=f[4]+"/"+f[5];
        if(!groups.TryGetValue(key,out var g))groups[key]=g=new();
        if((stamp-g.Last).TotalMinutes<10)return;
        g.Last=stamp;
        bool storm=label==SkyMark.Storm;
        if(g.Calm.Count>=3&&g.Storm.Count>=3&&f[23] is "Storm" or "Clear"&&int.TryParse(f[24],out int lead)&&lead is >=60 and <=70){
            if(storm){TestStorm++;if(f[23]=="Storm")CorrectStorm++;}
            else{TestClear++;if(f[23]=="Clear")CorrectClear++;}
        }
        float? d=float.TryParse(f[22],NumberStyles.Float,CultureInfo.InvariantCulture,out var raw)&&float.IsFinite(raw)?raw:null;
        if(storm){g.Storm.Include(t,p,d);Storms++;}
        else{g.Calm.Include(t,p,d);Clear++;}
    }
    public string Summary=>$"{Marks} marks   /   Usable    {Clear} clear   ·   {Storms} storm\n"+
        (TestClear+TestStorm==0?"First goal    3 clear and 3 storm in the same area and mode.":$"1 min ahead   ·   Storms matched {CorrectStorm}/{TestStorm}   ·   Clear matched {CorrectClear}/{TestClear}   ·   False alarms {TestClear-CorrectClear}");
}

sealed class NyxStation:IDisposable {
    public static string Folder=>Path.Combine(Path.GetDirectoryName(Profile.FileName)!,"Nyx-I");
    readonly string directory;
    const string Samples="readings.csv",Marks="observations.csv";
    readonly List<(long Ms,NyxPoint Point)> window=new();
    readonly Channel<SkyRow> queue=Channel.CreateBounded<SkyRow>(new BoundedChannelOptions(64){SingleReader=true,SingleWriter=true});
    readonly Task worker;
    readonly TimeProvider clock;
    readonly SkyStudy study=new();
    long lastSeen=-10000,sampled=-10000,arrived,lastMark=-10000;
    NyxPoint? live;
    string visit="";
    int count;
    volatile string problem="",summary="Loading local observations…";
    bool closed;
    public bool Enabled{get;private set;}
    public string Summary=>summary;
    public string Problem=>problem;
    public int Count=>Volatile.Read(ref count);
    public NyxStation(bool enabled,string root,bool offline=false,TimeProvider? time=null){
        Enabled=enabled;directory=root;clock=time??TimeProvider.System;
        worker=offline?Task.CompletedTask:Task.Run(WriteLoop);
        if(offline)summary=study.Summary;
    }
    public void Enable(bool value){if(value!=Enabled){Leave();Enabled=value;}}
    public void Leave(){live=null;window.Clear();sampled=lastSeen=lastMark=-10000;}
    public NyxPoint? Current(long now)=>!closed&&Enabled&&now>=lastSeen&&now-lastSeen<2500?live:null;
    public void Observe(NyxPoint? input,long received,long now){
        if(!Enabled||closed||input is not NyxPoint r||now<received||now-received>=2500){Leave();return;}
        if(live is NyxPoint prior&&(received-lastSeen>=2500||received<lastSeen||r.Server>0&&prior.Server>r.Server||
             prior.Area!=r.Area||prior.Mode!=r.Mode||prior.Air!=r.Air))Leave();
        if(live==null){arrived=received;visit=Guid.NewGuid().ToString("N")[..12];}
        live=r;lastSeen=received;
        if(received-sampled<5000)return;
        sampled=received;
        window.Add((received,r));
        window.RemoveAll(item=>received-item.Ms>210000);
        Push(r,null,received);
    }
    Drift Trend(long now,NyxPoint latest,bool marking){
        long end=marking?now-60000:now;
        if(latest.Mode is not ("foot" or "landed")||end-arrived<120000)return default;
        var earlier=window.Where(x=>end-x.Ms is >=105000 and <=135000).ToArray();
        var recent=window.Where(x=>end-x.Ms is >=0 and <=30000).ToArray();
        if(earlier.Length<3||recent.Length<3)return default;
        var heights=window.Where(x=>x.Point.ASL.HasValue).Select(x=>x.Point.ASL!.Value).ToArray();
        if(heights.Length>0&&heights.Max()-heights.Min()>15)return default;
        // Avoid vacuum, airlock and pressurization jumps masquerading as weather changes.
        var press=window.Where(x=>x.Point.Pressure.HasValue).Select(x=>x.Point.Pressure!.Value).ToArray();
        if(press.Length>0&&(press.Min()<=0||press.Max()-press.Min()>.12f))return default;
        float? Delta(Func<NyxPoint,float?> f){
            var x=earlier.Select(i=>f(i.Point)).ToArray();var y=recent.Select(i=>f(i.Point)).ToArray();
            if(x.Count(a=>a.HasValue)<3||y.Count(a=>a.HasValue)<3)return null;
            return y.Average()-x.Average();
        }
        return new(Delta(p=>p.Temp),Delta(p=>p.Pressure),Delta(p=>p.Density));
    }
    bool Push(NyxPoint point,SkyMark? mark,long now){
        var row=new SkyRow(clock.GetUtcNow(),point,mark,Trend(now,point,mark.HasValue),visit,(now-arrived)/1000);
        if(queue.Writer.TryWrite(row))return true;
        problem="Local write queue full. A reading was missed.";return false;
    }
    public string Mark(SkyMark mark,long now){
        if(Current(now) is not NyxPoint r)return "No fresh Nyx I reading.";
        if(now-lastMark<3000)return "Wait a moment between marks.";
        if(!Push(r,mark,now))return "Couldn’t queue that mark.";
        lastMark=now;return mark+" marked.";
    }
    async Task WriteLoop(){
        string labels=Path.Combine(directory,Marks);
        try{
            if(File.Exists(labels)){
                using var fs=new FileStream(labels,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                using var reader=new StreamReader(fs);
                while(reader.ReadLine() is string line)study.Learn(line);
            }
        }catch{problem="Can’t read the local observation history.";}
        summary=study.Summary;
        var guesses=new Queue<(SkyRow Row,DateTimeOffset Written)>();
        await foreach(var input in queue.Reader.ReadAllAsync().ConfigureAwait(false)){
            try{
                var row=input;
                while(guesses.TryPeek(out var first)&&(first.Row.Visit!=row.Visit||(row.Utc-first.Written).TotalSeconds>70))guesses.Dequeue();
                if(row.Label==null){
                    if(study.Compare(row.Reading,row.Before) is SkyMark guess)
                        row=row with {Guess=guess,Lead=60};
                }else if(row.Before.Temp.HasValue&&row.Before.Pressure.HasValue){
                    foreach(var past in guesses){
                        double lead=(row.Utc-past.Written).TotalSeconds;
                        if(lead is >=60 and <=70 && row.Age-past.Row.Age is >=60 and <=70)
                            row=row with {Before=past.Row.Before,Guess=past.Row.Guess,Lead=(int)lead};
                    }
                }
                Directory.CreateDirectory(directory);
                string path=row.Label.HasValue?labels:Path.Combine(directory,Samples);
                using var file=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read);
                if(file.Length>=(row.Label.HasValue?8L:128L)*1024*1024){
                    problem="Archive full. Move the CSV files with Pip closed.";continue;
                }
                string csv=row.Csv();
                using(var sw=new StreamWriter(file,new UTF8Encoding(false),1024,true)){
                    if(file.Length==0)sw.WriteLine(SkyRow.Header);
                    sw.WriteLine(csv);
                }
                if(row.Label.HasValue){study.Learn(csv);summary=study.Summary;}
                else{
                    if(row.Guess!=null){
                        guesses.Enqueue((row,clock.GetUtcNow()));
                        while(guesses.Count>16)guesses.Dequeue();
                    }
                    Interlocked.Increment(ref count);
                }
                problem="";
            }catch{problem="Can’t save the local weather log. Check folder access and disk space.";}
        }
    }
    public void Dispose(){
        if(closed)return;
        closed=true;Leave();queue.Writer.TryComplete();worker.GetAwaiter().GetResult();
    }
    public static void ClearFiles(string root){
        if(!Directory.Exists(root))return;
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected folder");
        File.Delete(Path.Combine(root,Samples));File.Delete(Path.Combine(root,Marks));
    }
}
