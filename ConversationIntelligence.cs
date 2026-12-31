using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Per-session vocabulary is explicitly assigned by speaker number, not inferred identity.
sealed class TurnVocabulary {
    readonly Dictionary<int,string> hints=new Dictionary<int,string>();
    public void Set(int id,string value){if(id<1||id>16)throw new ArgumentOutOfRangeException("id");hints[id]=ContextHint.Build(value,null);}
    public string Get(int id){string s;return hints.TryGetValue(id,out s)?s:"";}
}
sealed class TurnPoint {
    public int Index,Length,Speaker;public long Seconds;public string Language,Label,Preview;
    public override string ToString(){return Preview;}
}
static class TurnIndex {
    public static TurnPoint Partner(string left,string right,TurnPoint point){
        string key=left.Substring(point.Index,point.Length);
        int ordinal=Read(left).Count(p=>p.Index<point.Index&&left.Substring(p.Index,p.Length)==key);
        return Read(right).Where(p=>right.Substring(p.Index,p.Length)==key).Skip(ordinal).FirstOrDefault();
    }
    public static List<TurnPoint> Read(string text,string query=""){
        var list=new List<TurnPoint>();
        foreach(Match m in TurnTags.Tag.Matches(text??"")){
            var parts=m.Groups[1].Value.Split(':');long h;int minute,second;
            if(!long.TryParse(parts[0],out h)||h>100000||!int.TryParse(parts[1],out minute)||!int.TryParse(parts[2],out second)||minute>=60||second>=60)continue;
            int n;int.TryParse(m.Groups[2].Value,out n);
            int end=text.IndexOf('\n',m.Index);if(end<0)end=text.Length;
            var line=text.Substring(m.Index,end-m.Index).TrimEnd();
            if(query!=""&&line.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
            list.Add(new TurnPoint{Index=m.Index,Length=m.Length,Speaker=n,Seconds=h*3600+minute*60+second,Language=m.Groups[4].Value,Label=m.Groups[3].Value,Preview=line});
        }
        return list.OrderBy(p=>p.Seconds).ThenBy(p=>p.Index).ToList();
    }
}

// The original remains available if translation returns nothing or fails.
static class ConversationDecode {
    public static string Language(string selected,string detected){
        string code=selected=="auto"?detected:selected;
        return !string.IsNullOrEmpty(code)&&Regex.IsMatch(code,@"^[a-z]{2,3}(?:-[a-z]+)?$")?code:"auto";
    }
    public static string English(string original,string language,Func<string,string> translate,out Exception error){
        error=null;
        if(language=="en")return original;
        string translated="";
        try{translated=translate(language);}catch(Exception ex){error=ex;}
        return string.IsNullOrWhiteSpace(translated)?"[Translation unavailable]":translated;
    }
}
