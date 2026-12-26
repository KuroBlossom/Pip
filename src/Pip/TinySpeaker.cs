using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using static System.Math;

namespace Pocket;

// English frontend for the bundled KittenTTS 2 Nano graph. No downloads or microphone input.
enum Delivery { Normal, Happy, Bashful, Grumpy, Warning }
sealed class TinySpeaker : IDisposable {
    static Stream Resource(string key)=>typeof(TinySpeaker).Assembly.GetManifestResourceStream("Talk."+key)??throw new InvalidDataException(key);
    readonly Dictionary<string,string> words;
    readonly Dictionary<string,int> vocab;
    readonly byte[] relay;
    readonly InferenceSession session;
    public TinySpeaker(){
        using(var f=Resource("Words"))words=JsonSerializer.Deserialize<Dictionary<string,string>>(f)!;
        using(var f=Resource("Tokens"))vocab=JsonSerializer.Deserialize<Dictionary<string,int>>(f)!;
        foreach(var pair in new Dictionary<string,string>{
            ["pip"]="pˈɪp",["nyx"]="nˈɪks",["hurston"]="hˈɜɹstən",["arccorp"]="ˈɑɹk kˌɔɹp",
            ["microtech"]="mˈIkɹO tˌɛk",["stanton"]="stˈæntən",["kuro"]="kˈʊɹO",["lorville"]="lˈɔɹvɪl",
            ["grimhex"]="ɡɹˈɪm hˌɛks",["orison"]="ˈɔɹɪsən",["pyro"]="pˈIɹO",["quantum"]="kwˈɑntəm",
            ["megameter"]="mˈɛɡəmˌiTəɹ",["gigameter"]="ɡˈɪɡəmˌiTəɹ",["terameter"]="tˈɛɹəmˌiTəɹ",
            ["petameter"]="pˈɛtəmˌiTəɹ",["exameter"]="ˈɛksəmˌiTəɹ",
            ["mhm"]="mhm",["mm"]="mː",["mmm"]="mː",["shh"]="ʃː",["woo"]="wˈu",["yay"]="jˈA",
            ["it"]="ɪt",["with"]="wɪð",["in"]="ɪn",["me"]="mi",["do"]="du",["have"]="hæv",
            ["but"]="bət",["can"]="kæn",["on"]="ɑn",["was"]="wəz",["than"]="ðən",["that"]="ðæt",
            ["him"]="hɪm",["them"]="ðɛm",["as"]="æz",["just"]="ʤʌst",["this"]="ðɪs",["us"]="ʌs",
            ["i"]="I",["my"]="mI",["your"]="jɔɹ",["you"]="ju",["and"]="ænd",["to"]="tə",
            ["another"]="ənˈʌðəɹ",["we"]="wi",["for"]="fɔɹ",["are"]="ɑɹ",["of"]="əv",["is"]="ɪz",["at"]="æt",
            ["i've"]="Iv",["we've"]="wiv",["we'll"]="wil",["you'll"]="jul",["you've"]="juv",
            ["i'm"]="Im",["we're"]="wɪɹ",["i'll"]="Il",["you're"]="jʊɹ",["it's"]="ɪts"
        })words[pair.Key]=pair.Value;
        using(var voices=new ZipArchive(Resource("Relay"),ZipArchiveMode.Read)){
            if(voices.Entries.Count!=1||voices.Entries[0].FullName!="vincent.npy")throw new InvalidDataException("Relay voice pack");
            using var r=new BinaryReader(voices.Entries[0].Open());
            if(r.ReadByte()!=147||Encoding.ASCII.GetString(r.ReadBytes(5))!="NUMPY"||r.ReadUInt16()!=1)throw new InvalidDataException();
            string header=Encoding.ASCII.GetString(r.ReadBytes(r.ReadUInt16()));
            if(!header.Contains("<f4")||!header.Contains("(510, 256)")||!header.Contains("False"))throw new InvalidDataException();
            relay=r.ReadBytes(510*256*4);
            if(relay.Length!=510*256*4)throw new InvalidDataException("Incomplete Relay voice");
        }
        using var opts=new SessionOptions{IntraOpNumThreads=2,InterOpNumThreads=1,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel=GraphOptimizationLevel.ORT_ENABLE_EXTENDED,EnableCpuMemArena=false,EnableMemoryPattern=false};
        opts.AddSessionConfigEntry("session.intra_op.allow_spinning","0");
        OrtEnv.Instance().DisableTelemetryEvents();
        using var model=Resource("Model");
        byte[] bytes=new byte[model.Length];model.ReadExactly(bytes);
        session=new InferenceSession(bytes,opts);
    }
    static readonly string[] digits="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    static readonly string[] tens="zero ten twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    static string Number(string s){
        if(s.Length>4)return string.Join(" ",s.Select(c=>digits[c-'0']));
        int n=int.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
        if(n<20)return digits[n];
        int unit=n>=1000?1000:n>=100?100:10;
        string first=unit==10?tens[n/10]:digits[n/unit]+(unit==100?" hundred":" thousand");
        return n%unit==0?first:first+" "+Number((n%unit).ToString());
    }
    static readonly string[] letters={"A","bi","si","di","i","ɛf","ʤi","Aʧ","I","ʤA","kA","ɛl","ɛm","ɛn","O","pi","kju","ɑɹ","ɛs","ti","ju","vi","dˈʌbəlju","ɛks","wI","zi"};
    string Word(string w){
        if(words.TryGetValue(w,out var p))return p;
        if(w.EndsWith("meters",StringComparison.Ordinal)&&words.TryGetValue(w[..^1],out var distance))return distance+"z";
        foreach(var (suffix,tail) in new[]{("'s","z"),("'ll","l"),("'re","ɹ"),("'ve","v"),("'d","d"),("ing","ɪŋ"),("s","s"),("ed","d")}){
            if(w.EndsWith(suffix,StringComparison.Ordinal)&&words.TryGetValue(w[..^suffix.Length],out var basis))return basis+tail;
        }
        if(w.Length<=3)return string.Join(" ",w.Where(char.IsAsciiLetter).Select(c=>letters[c-'a']));
        // Only unknown names and invented words reach this lightweight grapheme fallback.
        var result=new StringBuilder();
        for(int i=0;i<w.Length;i++){
            string pair=i+1<w.Length?w.Substring(i,2):"";
            var sound=pair switch{"sh"=>"ʃ","th"=>"θ","ch"=>"ʧ","ph"=>"f","oo"=>"u","ee"=>"i","ou"=>"W","ai"=>"A",
                "ck"=>"k","ng"=>"ŋ","ow"=>"O","qu"=>"kw","er"=>"ɜɹ","ea"=>"i","ei"=>"A","oi"=>"Y",_=>""};
            if(sound.Length>0){result.Append(sound);i++;continue;}
            if(i>0&&w[i]==w[i-1])continue;
            result.Append(w[i] switch{'c'=>"k",'r'=>"ɹ",'g'=>"ɡ",'x'=>"ks",'j'=>"ʤ",'y'=>i==0?"j":"i",'o'=>"O",
                'i'=>"ɪ",'e'=>i==w.Length-1?"":"ɛ",'a'=>"æ",'u'=>"ʌ",'\''=>"",_=>w[i].ToString()});
        }
        return result.ToString();
    }
    internal static string Expand(string text){
        // Preserve the short written HUD labels while speaking them as a sentence.
        text=Regex.Replace(text,@"\bH₂\s+(\d+%|N/A)\s+QT\s+(\d+%|N/A)", "Hydrogen, $1. Quantum fuel, $2.");
        text=Regex.Replace(text,@"\bHEALTH\s+(\d+%|N/A)\s+O₂\s+(\d+%|N/A)", "Health, $1. Oxygen, $2.");
        text=Regex.Replace(text,@"\bETA\s+(\d{1,2}:\d{2}(?::\d{2})?)\b","$1 to go");
        text=Regex.Replace(text,@"\.{3,}","…");
        text=Regex.Replace(text,@"\b([0-9]+(?:\.[0-9]+)?)\s*(m|km|MM|GM|TM|PM|EM)\b",m=>{
            string n=m.Groups[1].Value;
            if(m.Groups[2].Value=="PM"&&!text.AsSpan(m.Index+m.Length).StartsWith(" left"))return m.Value;
            string unit=m.Groups[2].Value switch{
                "MM"=>"megameter","GM"=>"gigameter","TM"=>"terameter","PM"=>"petameter","EM"=>"exameter",
                "km"=>"kilometer",_=>"meter"
            };
            return n+" "+unit+(n=="1"?"":"s");
        });
        string clean=text.Replace('’','\'').Replace("Nyx I","Nyx one").Replace("O₂","oxygen").Replace("H₂","hydrogen")
            .Replace("QT","quantum").Replace("N/A","unavailable").Replace("ETA","time remaining").Replace("EVA","E V A")
            .Replace("°C"," degrees Celsius").Replace("%"," percent").Replace("·",",").Replace("−"," minus ").Replace("—",",");
        clean=Regex.Replace(clean,@"\b([0-9]{1,2}):([0-9]{2})(?::([0-9]{2}))?\b",m=>{
            var vals=m.Value.Split(':');
            string[] units={"hour","minute","second"};
            var list=vals.Select((v,i)=>(v:int.Parse(v),unit:units[3-vals.Length+i])).Where(a=>a.v>0).Select(a=>a.v+" "+a.unit+(a.v==1?"":"s")).ToArray();
            return list.Length>0?string.Join(", ",list):"zero seconds";
        });
        clean=Regex.Replace(clean,@"[0-9]+(?:\.[0-9]+)?",m=>{
            var parts=m.Value.Split('.');
            return " "+Number(parts[0])+(parts.Length==2?" point "+string.Join(" ",parts[1].Select(c=>digits[c-'0'])):"")+" ";
        });
        return Regex.Replace(Regex.Replace(clean,@"\s+"," "),@" +(?=[.,!?])","").Trim();
    }
    internal string Phonemes(string text){
        var b=new StringBuilder();
        // The model's English tokenizer would split "Éli" into just "li".
        // Keep the original spelling in the display and fold accents for speech.
        var input=Expand(text).ToLowerInvariant();
        if(!input.All(char.IsAscii))
            input=Regex.Replace(input.Normalize(NormalizationForm.FormD),@"\p{Mn}","");
        foreach(Match m in Regex.Matches(input,@"[a-z]+(?:'[a-z]+)*|[.,!?:;…]")){
            if(!char.IsAsciiLetter(m.Value[0])){
                if(b.Length>0&&".,;:!?…".IndexOf(b[^1])<0)b.Append(m.Value);
                continue;
            }
            // Reduce unstressed connecting words while keeping stressed endings
            // (e.g. "there you are!" or "what for?") clear.
            int after=m.Index+m.Length;
            bool linked=after+1<input.Length&&input[after]==' '&&char.IsAsciiLetter(input[after+1]);
            var word=linked?m.Value switch{
                "and"=>"ənd","your"=>"jəɹ","are"=>"əɹ","at"=>"ət","can"=>"kən","for"=>"aeiou".Contains(input[after+1])?"fɔɹ":"fəɹ",
                "the"=>"aeiou".Contains(input[after+1])?"ði":"ðə",_=>Word(m.Value)
            }:m.Value switch{"for"=>"fˈɔɹ","to"=>"tˈu",_=>Word(m.Value)};
            if(b.Length+word.Length>290)break;
            if(b.Length>0)b.Append(' ');
            b.Append(word);
        }
        if(b.Length==0)throw new InvalidDataException("Empty line");
        if(".!?…".IndexOf(b[^1])<0)b.Append('.');
        return b.ToString();
    }
    // Give each sentence its own cadence. A single synthesis pass tends to
    // rush straight through a full stop, especially after a short greeting.
    public byte[] Render(string text,Delivery mood,int volume){
        var (pace,shift)=mood switch{
            Delivery.Happy=>(.94,1.126),Delivery.Bashful=>(.885,1.095),
            Delivery.Grumpy=>(.93,1.051),Delivery.Warning=>(1.025,1.074),_=>(.94,1.096)
        };
        string phones=Phonemes(text);
        var wave=new List<float>();
        int start=0,parts=0;
        for(int i=0;i<phones.Length;i++){
            bool last=i==phones.Length-1;
            if(!last&&(parts>=2||!".!?…".Contains(phones[i])))continue;
            string phrase=phones[start..(i+1)].Trim();
            // Give questions a little more time without delaying warnings.
            double speed=pace/shift;
            if(mood!=Delivery.Warning&&phrase.EndsWith('?'))speed*=.978;
            var raw=Synthesize(phrase,speed);
            int first=Array.FindIndex(raw,v=>Abs(v)>.004f);
            if(first<0)throw new InvalidDataException("No signal");
            int stop=Array.FindLastIndex(raw,v=>Abs(v)>.004f)+1;
            // Keep consonants and fade only the edges of each quiet margin.
            int lo=Max(0,first-720),hi=Min(raw.Length,stop+1440);
            if(wave.Count>0){
                int gap=phones[start-1]=='…'?270:mood==Delivery.Warning?42:mood==Delivery.Grumpy?185:120;
                wave.AddRange(new float[gap*24]);
            }
            for(int j=lo;j<hi;j++)
                wave.Add(raw[j]*Min(1f,Min(j-lo,hi-j-1)/72f));
            parts++;
            start=i+1;
        }
        return Finish(wave.ToArray(),shift,mood,volume,phones.EndsWith('?'));
    }
    float[] Synthesize(string phrase,double speed){
        var ids=new List<long>{0};
        foreach(char c in phrase)if(vocab.TryGetValue(c.ToString(),out int token))ids.Add(token);
        ids.Add(10);ids.Add(0);
        var style=new float[256];
        Buffer.BlockCopy(relay,(ids.Count-1)*1024,style,0,1024);
        var feed=new[]{
            NamedOnnxValue.CreateFromTensor("input_ids",new DenseTensor<long>(ids.ToArray(),new[]{1,ids.Count})),
            NamedOnnxValue.CreateFromTensor("style",new DenseTensor<float>(style,new[]{1,256})),
            NamedOnnxValue.CreateFromTensor("speed",new DenseTensor<float>(new[]{(float)speed},new[]{1}))
        };
        using var result=session.Run(feed);
        var samples=result.First(x=>x.Name=="waveform").AsTensor<float>().ToArray();
        if(samples.Length<1200||samples.Length>24000*40||samples.Any(x=>!float.IsFinite(x)))throw new InvalidDataException("No speech");
        return samples;
    }
#if TESTING
    internal static void VerifyGain(){
        var input=Enumerable.Range(0,12000).Select(i=>(float)(.45*Sin(i*.017))).ToArray();
        double peak=0;
        foreach(int level in new[]{100,72,57,43,2,1,0}){
            var bytes=Finish(input,1.0,Delivery.Normal,level,false);
            int maximum=0;
            for(int i=44;i<bytes.Length;i+=2)maximum=Max(maximum,Abs((int)BitConverter.ToInt16(bytes,i)));
            if(level==100)peak=maximum;
            if(peak==0||Abs(maximum-peak*level/100d)>1)throw new Exception("Voice gain "+level);
        }
    }
#endif
    static byte[] Finish(float[] wave,double shift,Delivery mood,int volume,bool question){
        const int hz=24000;
        int start=Array.FindIndex(wave,v=>Abs(v)>.006f);
        if(start<0)throw new InvalidDataException("No signal");
        int end=Min(wave.Length-2,Array.FindLastIndex(wave,v=>Abs(v)>.006f)+3000);
        start=Max(0,start-950);
        int size=(int)Ceiling((end-start)/shift*1.2)+1;
        var voiced=new double[size];
        double low=0,hp=0,high=0,body=0,env=0,power=0,peak=0;
        var speaker=new double[size];
        // The dry center carries the inflections. A short, darker double gives
        // vowels a mechanical texture without shifting the entire voice.
        double wet=.43*(mood==Delivery.Warning?.72:1);
        double presence=mood==Delivery.Happy?.265:.205;
        double energy=Sqrt(wave.Sum(v=>(double)v*v)/wave.Length);
        double drive=Min(9,.134/Max(.002,energy));
        // Let an excited greeting lift and settle, with a separate upward inflection
        // on questions. Continuous phase avoids clicks across syllable boundaries.
        int count=0;
        double at=start;
        while(at<end&&count<size){
            int i=count++,j=(int)at;
            double sample=wave[j]+(wave[j+1]-wave[j])*(at-j);
            double t=i/(double)hz;
            double progress=(at-start)/(end-start);
            double lead=t<.56?Pow(Sin(PI*t/.56),2):0;
            double tail=Clamp(1-(end-at-1500)/9200,0,1);
            // Dip just before a question's final accent, then lift on the vowel.
            double ending=question?.123*tail*tail-.034*Sin(PI*tail):-.018*tail;
            double contour=mood switch{
                Delivery.Happy=>.065*lead-.02*progress,
                Delivery.Bashful=>-.025*lead,
                Delivery.Grumpy=>.018-progress*.043,
                _=>0
            };
            at+=shift*(1+contour+ending);
            low+=.016*(sample-low);
            hp+=.76*(sample-low-hp);
            body+=.082*(hp-body);
            high+=.32*(hp-high);
            // Faster attack than release for consistent quiet and emphatic lines.
            double x=(hp+presence*(hp-high)+body*.23)*drive;
            env+=(Abs(x)>env?.012:.00053)*(Abs(x)-env);
            speaker[i]=Tanh(x/(.84+Max(0,env-.19)*1.3));
            double d=112+11*Sin(2*PI*.65*t)+4*Sin(2*PI*1.7*t);
            int delay=(int)d;
            double tapped=i>delay?speaker[i-delay]*(1-(d-delay))+speaker[i-delay-1]*(d-delay):0;
            double reflection=(i>=331?speaker[i-331]:0)*.58+(i>=557?speaker[i-557]:0)*.39+
                              (i>=853?speaker[i-853]:0)*.25+(i>=1271?speaker[i-1271]:0)*.14;
            double harmonics=.53*Sin(2*PI*38*t)+.31*Sin(2*PI*77*t);
            double y=(speaker[i]*(1+wet*harmonics)+wet*(tapped*.74+reflection))*
                Min(1,Min(i,Max(0,(end-at)/shift))/135.0);
            voiced[i]=y;power+=y*y;peak=Max(peak,Abs(y));
        }
        var gain=Min(.88/Max(.001,peak),.133/Max(.001,Sqrt(power/count)))*(Clamp(volume,0,100)/100d);
        using var ms=new MemoryStream();using var writer=new BinaryWriter(ms);
        writer.Write(0x46464952);writer.Write(36+2*count);writer.Write(0x45564157);
        writer.Write(0x20746d66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
        writer.Write(hz);writer.Write(hz*2);writer.Write((short)2);writer.Write((short)16);
        writer.Write(0x61746164);writer.Write(count*2);
        for(int i=0;i<count;i++)writer.Write((short)Round(32767*gain*voiced[i]));
        return ms.ToArray();
    }
    public void Dispose()=>session.Dispose();
}
