using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace PipCommunity;

internal sealed record Place(string Id,string Name,string SystemName,string Planet,string Moon){
    public string Kind=>Id[0] switch{'s'=>"Station",'c'=>"City",_=>"Outpost"};
    public static readonly Dictionary<string,Place> All=Read();
    static Dictionary<string,Place> Read(){
        using var source=typeof(Place).Assembly.GetManifestResourceStream("Community.Places")!;
        using var input=new StreamReader(source);
        return input.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Select(line=>line.Split('|')).Select(v=>new Place(v[0],v[1],v[2],v[3],v[4])).ToDictionary(p=>p.Id);
    }
}

// Only these two fields are ever accepted from a pilot. Times come from the host.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record VisitRequest(string Token,string Place);
internal sealed record ActivityRow(string Place,int Visits,int Last5,int Last15,long Latest){
    // Visits aged 0–5, 5–15 and 15–30 minutes carry four, two and one points.
    [JsonIgnore] public int Score=>Visits+Last15+2*Last5;
}
internal sealed record HistoryRow(string Place,int Day,int Week,int Month,int Total);
internal sealed record DayCount(string Date,int Visits);
internal sealed record Snapshot(long Now,ActivityRow[] Rows,HistoryRow[] History,DayCount[] Days,bool Duplicate=false);
