using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.IO;

[DataContract] sealed class Card {
    [DataMember] public string Name="",Aliases="",Group="",Email="",Phone="",Notes="";
    [DataMember] public bool Person,Auto;
    [DataMember] public List<string> Links=new List<string>();
    public override string ToString(){return Name;}
    public string[] Names(){
        return new[]{Name}.Concat(Aliases.Split(';')).Select(x=>x.Trim()).Where(x=>x.Length>0)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x=>x.Length).ToArray();
    }
    public Regex Pattern(){
        return new Regex(@"(?<![\p{L}\p{N}_])(?:"+string.Join("|",Names().Select(Regex.Escape))+@")(?![\p{L}\p{N}_])",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));
    }
    public Entry Rewrite(Entry e,out int changes){
        int n=0;var re=Pattern();
        MatchEvaluator fix=m=>{if(m.Value!=Name)n++;return Name;};
        var copy=new Entry{Id=e.Id,When=e.When,Conversation=e.Conversation,Language=e.Language,
            Title=re.Replace(e.Title,fix),Source=re.Replace(e.Source,fix),English=re.Replace(e.English,fix)};
        changes=n;return copy;
    }
}

[DataContract] sealed class PersonalBook {
    [DataMember] public List<Card> Cards=new List<Card>();
    public string Rules(){
        var lookup=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(Card c in Cards.Where(x=>x.Auto)){
            foreach(string key in c.Names()){
                string old;
                if(lookup.TryGetValue(key,out old)&&old!=c.Name)
                    throw new ArgumentException("Two automatic entries use “"+key+"”. Use a full name or turn off automatic spelling for one.");
                lookup[key]=c.Name;
            }
        }
        return string.Join("\n",lookup.Select(x=>x.Key+"="+x.Value));
    }
    public void Validate(){
        foreach(var c in Cards){
            if(string.IsNullOrWhiteSpace(c.Name)||c.Name.Contains(";")||c.Names().Any(x=>x.Contains("=")||x.Contains("\n")||x.Contains("\r")))
                throw new ArgumentException("Enter a name or term. Separate aliases with semicolons and omit equals signs.");
        }
        Rules();
    }
}

partial class Archive {
    string BookPath{get{return Path.Combine(folder,"Personal","directory.vkp");}}
    public PersonalBook Book(){
        if(!File.Exists(BookPath))return new PersonalBook();
        using(var s=new MemoryStream(unprotect(File.ReadAllBytes(BookPath))))
            return (PersonalBook)new DataContractJsonSerializer(typeof(PersonalBook)).ReadObject(s);
    }
    public void WriteBook(PersonalBook book){
        book.Validate();
        using(var s=new MemoryStream()){
            new DataContractJsonSerializer(typeof(PersonalBook)).WriteObject(s,book);
            Atomic(BookPath,protect(s.ToArray()));
        }
    }
    public IEnumerable<Entry> ScanSaved(Func<bool> cancelled,Action skipped){
        if(!Directory.Exists(folder))yield break;
        foreach(string path in Directory.EnumerateFiles(folder,"*.vkt")){
            if(cancelled())yield break;
            Entry row;
            try{row=Read(path,false);}catch{skipped();continue;}
            yield return row;
        }
    }
    public Entry ReadCopy(string id){
        return Read(PathFor(new Entry{Id=id}),false);
    }
}

sealed class Usage {
    static readonly Regex token=new Regex(@"[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*",RegexOptions.CultureInvariant);
    public readonly Dictionary<string,int> Counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string,int> Pairs=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string,int> Documents=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public readonly List<int> Lengths=new List<int>();
    public int Total,Failed,Long;
    static void Count(Dictionary<string,int> map,string word){
        int value;map.TryGetValue(word,out value);map[word]=value+1;
    }
    public void Add(string s){
        string prior=null;int size=0;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(var match=token.Match(s);match.Success;match=match.NextMatch()){
            string word=match.Value.ToLowerInvariant().Replace('’','\'');
            Count(Counts,word);size++;
            if(seen.Add(word))Count(Documents,word);
            if(prior!=null){string pair=prior+" "+word;Count(Pairs,pair);if(seen.Add(pair))Count(Documents,pair);}
            prior=word;
        }
        if(size>0){Lengths.Add(size);Total+=size;if(size>=100)Long++;}
    }
    public double Median(){
        if(Lengths.Count==0)return 0;
        var a=Lengths.OrderBy(x=>x).ToArray();return (a[a.Length/2]+a[(a.Length-1)/2])/2.0;
    }
}
