using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
namespace Pocket;

static class TradeLanguage {
    static readonly Dictionary<string,int> Numbers=MakeNumbers();
    static Dictionary<string,int> MakeNumbers(){
        Dictionary<string,int> words=new();
        int n=0;foreach(string w in "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split())words[w]=n++;
        n=20;foreach(string w in "twenty thirty forty fifty sixty seventy eighty ninety".Split()){words[w]=n;n+=10;}
        return words;
    }
    public static string Normalize(string input){
        string s=input.ToLowerInvariant().Replace('’','\'').Replace("'","").Replace("’","").Replace("-"," ");
        s=Regex.Replace(s,@"(?<=\d),(?=\d{3}\b)","");
        s=Regex.Replace(s,@"(?<!\d)\.|\.(?!\d)|[^a-z0-9. ]"," ");
        s=Regex.Replace(s,@"\barea (?:one eight|eighteen|18)\b","area18");
        s=Regex.Replace(s,@"(?<=\d)(?=scu\b)"," ");
        s=Regex.Replace(s,@"\bs *c *us?\b","scu");
        s=Regex.Replace(s,@"\br *m *c\b","rmc");
        s=Regex.Replace(s,@"\ba +(?=hundred|thousand|million)","one ");
        s=Regex.Replace(s,@"\b(\d+(?:\.\d+)?) *(k|m)\b",m=>Read(m.Groups[1].Value) is decimal v?(v*(m.Groups[2].Value=="k"?1000:1000000)).ToString(CultureInfo.InvariantCulture):m.Value);
        var parts=s.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var result=new List<string>();
        for(int i=0;i<parts.Length;i++){
            string word=parts[i];
            if(!Numbers.ContainsKey(word)&&Read(word)==null){result.Add(word);continue;}
            decimal small=0,total=0;
            for(;i<parts.Length;i++){
                word=parts[i];
                if(Numbers.TryGetValue(word,out int n))small+=n;
                else if(Read(word) is decimal value)small+=value;
                else if(word=="hundred"&&small is >0 and <100)small*=100;
                else if(word is "million" or "thousand"&&small is >0 and <100000){
                    total+=small*(word=="million"?1000000:1000);small=0;
                }
                else if(word=="and"&&i>0&&parts[i-1] is "hundred" or "thousand" or "million"&&i+1<parts.Length&&Numbers.ContainsKey(parts[i+1]))continue;
                else break;
            }
            result.Add((total+small).ToString(CultureInfo.InvariantCulture));i--;
        }
        return string.Join(" ",result);
    }
    public static decimal? Read(string s)=>decimal.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal n)&&n<=1000000000000m?n:null;
    public static bool Has(this string s,string pattern)=>Regex.IsMatch(s,@"\b(?:"+pattern+@")\b",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(120));
    public static List<(Good Good,int? Quantity)> GoodsIn(Market db,string s){
        string[] words=s.Split(' ');
        List<(Good,int?)> goods=new();
        for(int i=0;i<words.Length;i++){
            for(int size=Math.Min(words.Length-i,8);size>=1;size--){
                string key=string.Join(" ",words,i,size);
                if(!db.Goods.TryGetValue(key,out var good))continue;
                int j=i-1;
                while(j>=0&&words[j] is "scu" or "of" or "units" or "more" or "another" or "refined")j--;
                int? amount=null;
                if(j>=0&&Read(words[j]) is decimal qty)amount=Quantity(qty);
                else if(i+size+1<words.Length&&Read(words[i+size]) is decimal after&&words[i+size+1]=="scu")amount=Quantity(after);
                goods.Add((good,amount));i+=size-1;break;
            }
        }
        return goods;
    }
    public static int Quantity(decimal n)=>n is >=1 and <=100000&&n==decimal.Truncate(n)?(int)n:0;
    public static decimal? Capture(string text,string pattern){
        var match=Regex.Match(text,pattern,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));
        return match.Success?Read(match.Groups[1].Value):null;
    }
    public static string Spoken(string text){
        text=Regex.Replace(text,@"(?<=\d),(?=\d)","");
        text=Regex.Replace(text,@"\b\d{5,12}\b",m=>Large(long.Parse(m.Value,CultureInfo.InvariantCulture)));
        return text.Replace("TDD","T D D").Replace("CBD","C B D").Replace("RMC","R M C").Replace("SCU","S C U")
            .Replace("CMAT","construction materials").Replace("UEX","U E X").Replace("&","and").Replace("aUEC","credits");
    }
    static string Large(long value){
        foreach(var (step,word) in new[]{(1000000000,"billion"),(1000000,"million"),(1000,"thousand")})
            if(value>=step)return Large(value/step)+" "+word+(value%step==0?"":" "+Large(value%step));
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
