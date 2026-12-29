using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using static System.Math;
namespace Pocket;

enum Voice { Deadpan, Guardian, Daredevil, Dreamer, Cheerleader }
enum Talk { Off, Alerts, Verbose, NonVerbose }
enum Frequency { Off, Rare, Regular, Often }

sealed partial class Mind {
    // Only a name entered in Settings. Never infer it from pairing or telemetry.
    public string PilotName {get;set;}="";
    public const int PilotNameLimit=24;
    public static string CleanPilotName(string? input){
        if(string.IsNullOrWhiteSpace(input))return "";
        var name=HudText.Clean(Regex.Replace(input,@"\s+"," "));
        if(name.Length<=PilotNameLimit)return name;
        int end=PilotNameLimit;
        if(char.IsHighSurrogate(name[end-1]))end--;
        return name[..end].TrimEnd();
    }
    // Resolve templates only when a line is used. Never rescan an inserted callsign.
    // Custom sayings also accept direct address such as "Hey, pilot!" or "Pilot, ...".
    // A job title, "copilot", and "the pilot’s seat" are not forms of address.
    static readonly Regex Callsign=new(
        @"\{name\}|(?<=^|[,!?.:…]\s*|\b(?:hey|hi|hello|thanks|easy|morning|goodnight|welcome back|nice work|good job)\s+)pilot(?=\s*[,!?.:…]|$)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public string Address(string template)=>Address(template,PilotName);
    public static string Address(string template,string name)=>Callsign.Replace(template,match=>{
        if(name.Length>0)return name;
        if(match.Value[0]!='{')return match.Value;
        int i=match.Index-1;
        while(i>=0&&char.IsWhiteSpace(template[i]))i--;
        return i<0||".!?".Contains(template[i])?"Pilot":"pilot";
    });
    public MissionDisplay Missions {get;set;}
    public int Seed {get;set;}=Random.Shared.Next(1,int.MaxValue);
    public Voice Voice {get;set;}
    public Talk Speech {get;set;}=Talk.Verbose;
    public Frequency Remarks {get;set;}=Frequency.Regular;
    public string[] Sayings {get;set;}=Array.Empty<string>();
    public bool ShowReadings {get;set;}=true;
    public bool ArrivalChime {get;set;}=true;
    public bool Greet {get;set;}=true;
    public TravelDisplay Travel {get;set;}
    public ShipAlerts Alerts {get;set;}=new();
    public int Jumps {get;set;}
    public int SmoothStreak {get;set;}
    public bool AutoConnect {get;set;}
    public double[] Associations {get;set;}=new double[10];
    public double Trust {get;set;}=.08;
    public double Nerve {get;set;}=.5;
    public double Curiosity {get;set;}=.45;
    public double Energy {get;set;}=.86;
    public double Landing {get;set;}=.65;
    public double Spunk {get;set;}=.5;
    public static Mind New()=>new();
    public Mind(){
        Voice=(Voice)(Seed%5);
        Jumps=SmoothStreak=0;
        var rng=new Random(Seed);
        Associations=new double[10];
        Trust=.045+.05*rng.NextDouble();
        Nerve=.32+.34*rng.NextDouble();
        Curiosity=.27+.45*rng.NextDouble();
        Energy=.82+.15*rng.NextDouble();
        Landing=.55+.21*rng.NextDouble();
        Spunk=.13+.74*rng.NextDouble();
    }
    [JsonIgnore]public double Courage=>Clamp(Nerve+(Voice==Voice.Daredevil?.15:Voice==Voice.Guardian?-.12:0),0,1);
    [JsonIgnore]public string Description=>Voice switch{
        Voice.Deadpan=>"Keeps a straight face, even when he’s joking.",
        Voice.Guardian=>"Watches your vitals and notices when you make it home.",
        Voice.Daredevil=>"Loves a fast pass and bounces back after a scare.",
        Voice.Dreamer=>"Gets lost in the stars and wonders what’s over the horizon.",
        _=>"Celebrates small wins and cheers you through the rough bits."
    };
    [JsonIgnore]public bool Valid=>Seed>0&&(uint)Voice<5&&(uint)Speech<4&&
        Associations?.Length==10&&Array.TrueForAll(Associations,x=>Abs(x)<=1)&&
        Array.TrueForAll(new[]{Trust,Nerve,Curiosity,Energy,Landing,Spunk},v=>v>=0&&v<=1);
}

sealed class Profile {
    public int Format {get;set;}=4;
    public bool CheckUpdates {get;set;}=true;
    public bool Spoken {get;set;}=true;
    // Retain the closest legacy preset for people who reopen an older executable.
    public int VoiceVolumePercent {get;set;}=72;
    public int VoiceVolume=>VoiceVolumePercent<58?0:VoiceVolumePercent<86?1:2;
    public bool VoiceCommands {get;set;}
    public string[] VoiceShortcuts {get;set;}=Array.Empty<string>();
    public string? SkippedUpdate {get;set;}
    public bool ClickThrough {get;set;}
    public bool FollowCursor {get;set;}=true;
    public bool ShipMotion {get;set;}=true;
    public int Size {get;set;}=184;
    public int X {get;set;}=int.MinValue;
    public int Y {get;set;}=int.MinValue;
    public bool Chimes {get;set;}
    public bool Top {get;set;}=true;
    public int Theme {get;set;}
    public int Style {get;set;}
    public Mind Current {get;set;}=Mind.New();
    [JsonIgnore] bool archive;
    public static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PipFace","profile.json");
    public static Profile Parse(string json){
        var p=JsonSerializer.Deserialize<Profile>(json)??throw new JsonException();
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        if(p.Format>4)throw new InvalidDataException("This save needs a newer Pip. No data was changed.");
        if(root.ValueKind!=JsonValueKind.Object||!(root.TryGetProperty("Current",out _)||root.TryGetProperty("Pilots",out _)||
            root.TryGetProperty("Size",out _)||root.TryGetProperty("Seed",out _)||root.TryGetProperty("Trust",out _)||root.TryGetProperty("Associations",out _)))throw new JsonException();
        if(root.TryGetProperty("Pilots",out var list)){
            int count=list.GetArrayLength();
            int index=root.TryGetProperty("Active",out var active)?active.GetInt32():0;
            if(count==0)throw new JsonException();
            if(index<0||index>=count)index=0;
            p.Current=list[index].Deserialize<Mind>()??throw new JsonException();
            p.archive=count>1;
        }else if(!root.TryGetProperty("Current",out _)){
            p.Current=root.Deserialize<Mind>()??throw new JsonException();
        }
        if(p.Format==4&&root.TryGetProperty("Format",out _)&&root.TryGetProperty("Current",out var raw)&&
            (raw.ValueKind!=JsonValueKind.Object||!raw.TryGetProperty("Seed",out _)))throw new JsonException();
        var m=p.Current;
        if(m==null||!m.Valid)throw new JsonException();
        if(!root.TryGetProperty(nameof(VoiceVolumePercent),out _)&&
            root.TryGetProperty(nameof(VoiceVolume),out var legacy)&&legacy.ValueKind==JsonValueKind.Number&&legacy.TryGetInt32(out int level))
            p.VoiceVolumePercent=level switch{<=0=>43,>=2=>100,_=>72};
        p.VoiceVolumePercent=Clamp(p.VoiceVolumePercent,0,100);
        m.PilotName=Mind.CleanPilotName(m.PilotName);
        if((!root.TryGetProperty("Format",out var version)||version.GetInt32()<3)&&m.Speech==Talk.NonVerbose){
            m.Speech=Talk.Verbose;m.Remarks=Frequency.Often;
        }
        m.Alerts??=new();m.Sayings??=Array.Empty<string>();
        p.VoiceShortcuts??=Array.Empty<string>();
        // Retire aliases for removed commands individually, keeping unrelated bindings.
        p.VoiceShortcuts=Array.FindAll(p.VoiceShortcuts,line=>{
            if(line==null)return false;
            var parts=line.Split('=');
            // A newly reserved compass phrase must not invalidate the other saved shortcuts.
            if(parts.Length==2&&Array.Exists(PhraseBook.BuiltIn,item=>
                item.Command is VoiceAction.CompassOn or VoiceAction.CompassOff&&
                Array.IndexOf(item.Lines,PhraseBook.Clean(parts[0]))>=0))return false;
            return parts.Length!=2||Array.Exists(PhraseBook.BuiltIn,item=>Array.IndexOf(item.Lines,PhraseBook.Clean(parts[1]))>=0);
        });
        if(Array.Exists(p.VoiceShortcuts,x=>x==null)||!PhraseBook.Build(p.VoiceShortcuts,out _,out _)){
            p.VoiceCommands=false;p.VoiceShortcuts=Array.Empty<string>();
        }
        if((uint)m.Remarks>3)m.Remarks=Frequency.Regular;
        if((uint)m.Travel>2)m.Travel=TravelDisplay.Live;
        if((uint)m.Missions>2)m.Missions=MissionDisplay.Automatic;
        m.Sanitize();
        p.Format=4;
        p.Size=Clamp(p.Size,112,400);p.Theme=Clamp(p.Theme,0,5);p.Style=Clamp(p.Style,0,2);
        return p;
    }
    public static Profile Read()=>Load(FileName);
    internal static Profile Load(string file){
        try{return Parse(File.ReadAllText(file));}
        catch(FileNotFoundException){return new();}
        catch(DirectoryNotFoundException){return new();}
        catch(InvalidDataException){throw;}
        catch(Exception ex){
            throw new InvalidDataException("Pip couldn’t read your save. Your files are unchanged. Check access to %LOCALAPPDATA%\\PipFace before restarting.",ex);
        }
    }
    public bool Save()=>Write(FileName);
    internal bool Write(string path,bool reset=false){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if(archive&&File.Exists(path)){
                File.Copy(path,path+".legacy-"+DateTime.Now.Ticks);
                archive=false;
            }
            Current.LastSeen=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            File.WriteAllText(path+".new",JsonSerializer.Serialize(this));
            if(File.Exists(path))File.Replace(path+".new",path,reset?null:path+".previous");
            else File.Move(path+".new",path);
            return true;
        }catch{return false;}
    }
    // Only the exact names produced by Pip in its own directory are eligible.
    internal static bool FreshStart(string path){
        try{
            string folder=Path.GetDirectoryName(path)!;
            if(Path.GetFileName(path)!="profile.json")return false;
            if(Directory.Exists(folder)){
                foreach(var file in Directory.GetFiles(folder)){
                    if(Regex.IsMatch(Path.GetFileName(file),@"\A(?:profile\.json\.(?:new|previous|(?:legacy|recovery)-[0-9]+)|community\.bin(?:\.new)?|telemetry-[0-9A-F]{8}\.bin(?:\.new)?)\z"))
                        File.Delete(file);
                }
            }
            return new Profile().Write(path,true);
        }catch{return false;}
    }
}
