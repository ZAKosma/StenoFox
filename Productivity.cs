using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

[DataContract] sealed class AppProfile {
    [DataMember] public string App="",Rules="";
    [DataMember] public int Output=-1,Format=-1,Refine=-1;
    public Options Apply(Options defaults){
        var o=defaults.Copy();
        if(Output>=0){o.InsertMethod=Output==2?2:0;o.Buffer=Output!=0;}
        if(Format>=0)o.TextFormat=Format;
        if(Refine>=0)o.WhisperFinal=Refine==1;
        return o;
    }
    public string Replacements(){return (Rules??"").Replace(';','\n');}
}
[DataContract] sealed class VoiceShortcut {
    [DataMember] public string Spoken="",Text="";
}
[DataContract] sealed class ProductivityBook {
    [DataMember] public List<AppProfile> Profiles=new List<AppProfile>();
    [DataMember] public List<VoiceShortcut> Shortcuts=new List<VoiceShortcut>();
    public AppProfile Profile(string app){return Profiles.FirstOrDefault(p=>string.Equals(p.App,app,StringComparison.OrdinalIgnoreCase));}
    public void Validate(){
        if(Profiles==null||Shortcuts==null||Profiles.Count>100||Shortcuts.Count>200)throw new ArgumentException("Too many profiles or shortcuts.");
        var apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Profiles){
            p.App=(p.App??"").Trim();if(!Regex.IsMatch(p.App,@"^[\p{L}\p{N} _.-]{1,80}\.exe$",RegexOptions.IgnoreCase)||!apps.Add(p.App))throw new ArgumentException("Use unique executable names such as notepad.exe.");
            if(p.Output< -1||p.Output>2||p.Format< -1||p.Format>2||p.Refine< -1||p.Refine>1)throw new ArgumentException("Invalid profile setting.");
            if((p.Rules??"").Length>2000)throw new ArgumentException("Profile replacements are limited to 2000 characters.");
            new Vocabulary(p.Replacements());
        }
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var s in Shortcuts){
            s.Spoken=(s.Spoken??"").Trim();s.Text=(s.Text??"").Trim();
            if(s.Spoken.Length==0||s.Spoken.Length>100||s.Text.Length==0||s.Text.Length>2000||s.Spoken.Any(char.IsControl)||s.Text.Any(char.IsControl)||!seen.Add(s.Spoken))
                throw new ArgumentException("Use unique spoken phrases and nonempty single-line text expansions.");
            foreach(var code in LanguageSupport.Codes)if(LanguageSupport.Command(s.Spoken,code)!=LanguageSupport.Edit.None)throw new ArgumentException("A shortcut conflicts with a built-in editing command: "+s.Spoken);
        }
    }
    public Dictionary<string,string> ExpansionMap(){return Shortcuts.ToDictionary(x=>x.Spoken,x=>x.Text,StringComparer.OrdinalIgnoreCase);}
}
partial class Archive {
    string ProductivityPath{get{return Path.Combine(folder,"Personal","productivity.vkp");}}
    public ProductivityBook Productivity(){
        if(!File.Exists(ProductivityPath))return new ProductivityBook();
        using(var s=new MemoryStream(unprotect(File.ReadAllBytes(ProductivityPath)))){
            var b=(ProductivityBook)new DataContractJsonSerializer(typeof(ProductivityBook)).ReadObject(s);b.Validate();return b;
        }
    }
    public void SaveProductivity(ProductivityBook b){
        b.Validate();using(var s=new MemoryStream()){
            new DataContractJsonSerializer(typeof(ProductivityBook)).WriteObject(s,b);Atomic(ProductivityPath,protect(s.ToArray()));
        }
    }
}

sealed class SearchPlan {
    sealed class Term {public string Field,Value;}
    readonly List<Term> terms=new List<Term>();
    public SearchPlan(string query){
        if(query.Length>500)throw new ArgumentException("Search accepts up to 500 characters.");
        // Spaces separate AND terms; quotes preserve phrases. Field prefix is optional.
        foreach(Match m in Regex.Matches(query,@"(?:(title|lang|speaker|contact|type|has):)?(?:""([^""]+)""|([^\s""]+))",RegexOptions.IgnoreCase)){
            string field=m.Groups[1].Value.ToLowerInvariant();
            string value=m.Groups[2].Success?m.Groups[2].Value:m.Groups[3].Value;
            terms.Add(new Term{Field=field,Value=value});if(terms.Count>25)throw new ArgumentException("Search accepts up to 25 terms.");
        }
    }
    static bool Contains(string text,string term){return (text??"").IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;}
    public bool Match(Entry e,bool audio,PersonalBook contacts){
        foreach(var t in terms){
            bool ok;
            switch(t.Field){
                case "title":ok=Contains(e.Title,t.Value);break;
                case "lang":ok=Contains(e.Language,t.Value)||TurnTags.Tag.Matches(e.Source).Cast<Match>().Any(m=>Contains(m.Groups[4].Value,t.Value));break;
                case "speaker":ok=TurnTags.Tag.Matches(e.Source+"\n"+e.English).Cast<Match>().Any(m=>string.Equals(m.Groups[2].Value,t.Value,StringComparison.OrdinalIgnoreCase)||Contains(m.Groups[3].Value,t.Value));break;
                case "type":ok=t.Value.Equals(e.Conversation?"conversation":"dictation",StringComparison.OrdinalIgnoreCase);break;
                case "has":ok=t.Value.Equals("audio",StringComparison.OrdinalIgnoreCase)&&audio;break;
                case "contact":
                    ok=contacts!=null&&contacts.Cards.Any(c=>c.Person&&c.Names().Any(n=>Contains(n,t.Value))&&(c.Links.Contains(e.Id)||c.Pattern().IsMatch(e.Title+"\n"+e.Source+"\n"+e.English)));break;
                default:ok=e.Match(t.Value);break;
            }
            if(!ok)return false;
        }
        return true;
    }
}
partial class Archive {
    public bool Search(Entry e,SearchPlan plan,PersonalBook contacts){
        try{return plan.Match(Read(PathFor(e),false),HasAudio(e),contacts);}catch{return false;}
    }
}
