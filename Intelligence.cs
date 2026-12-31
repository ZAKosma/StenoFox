using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Bounded vocabulary hint only: never includes historical transcripts, notes, emails or phone numbers.
static class ContextHint {
    public const int MaxBytes=240;
    public static string Build(string custom,IEnumerable<string> terms){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list=new List<string>();
        foreach(string raw in (custom??"").Split(new[]{',',';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Concat(terms??new string[0])){
            string term=(raw??"").Trim();
            if(term.Length==0||term.Length>64||term.Any(char.IsControl)||!seen.Add(term))continue;
            string next=string.Join(", ",list.Concat(new[]{term}));
            if(Encoding.UTF8.GetByteCount(next)>MaxBytes)continue;
            list.Add(term);
            if(list.Count>=24)break;
        }
        return string.Join(", ",list);
    }
}
static class ConfidenceScore {
    public static float Mean(IEnumerable<float> values){
        double sum=0;int count=0;
        foreach(float x in values){if(float.IsNaN(x)||float.IsInfinity(x)||x<0||x>1)continue;sum+=x;count++;}
        return count==0?-1f:(float)(sum/count);
    }
    public static bool Low(float value,int threshold){return value>=0&&value<=1&&value*100<threshold;}
}
// Only explicit opt-in spoken forms, in the selected dictation language.
sealed class TextPolish {
    readonly CultureInfo culture;
    readonly int mode;
    readonly Regex spoken;
    readonly Dictionary<string,string> symbols;
    public TextPolish(string code,int format,bool punctuation){
        mode=format;culture=CultureInfo.GetCultureInfo(LanguageSupport.Normalize(code));
        if(!punctuation)return;
        string[] phrases;
        switch(LanguageSupport.Normalize(code)){
            case "it":phrases=new[]{"inserisci virgola","inserisci punto","inserisci punto interrogativo","inserisci punto esclamativo","inserisci due punti","inserisci punto e virgola"};break;
            case "es":phrases=new[]{"insertar coma","insertar punto","insertar signo de interrogación","insertar signo de exclamación","insertar dos puntos","insertar punto y coma"};break;
            case "fr":phrases=new[]{"insérer virgule","insérer point","insérer point d'interrogation","insérer point d'exclamation","insérer deux points","insérer point virgule"};break;
            case "de":phrases=new[]{"komma einfügen","punkt einfügen","fragezeichen einfügen","ausrufezeichen einfügen","doppelpunkt einfügen","semikolon einfügen"};break;
            case "pt":phrases=new[]{"inserir vírgula","inserir ponto","inserir ponto de interrogação","inserir ponto de exclamação","inserir dois pontos","inserir ponto e vírgula"};break;
            default:phrases=new[]{"insert comma","insert period","insert question mark","insert exclamation mark","insert colon","insert semicolon"};break;
        }
        symbols=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string[] marks={",",".","?","!",":",";"};
        for(int i=0;i<phrases.Length;i++)symbols.Add(phrases[i],marks[i]);
        spoken=new Regex(@"(?<!\w)(?:"+string.Join("|",phrases.OrderByDescending(x=>x.Length).Select(Regex.Escape))+@")(?!\w)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    }
    public bool HasSpoken(string s){return spoken!=null&&spoken.IsMatch(s);}
    public string Spoken(string s){
        if(spoken==null)return s;
        // Consume whitespace immediately before an explicit punctuation command, not normal text.
        var result=new StringBuilder();int pos=0;
        foreach(Match m in spoken.Matches(s)){
            result.Append(s,pos,m.Index-pos);
            while(result.Length>0&&(result[result.Length-1]==' '||result[result.Length-1]=='\t'))result.Length--;
            result.Append(symbols[m.Value]);pos=m.Index+m.Length;
        }
        result.Append(s,pos,s.Length-pos);
        return result.ToString();
    }
    string Capitalize(string s){
        return Regex.Replace(s,@"(^|[.!?]\s+|\n\s*)(\p{Ll})",m=>m.Groups[1].Value+m.Groups[2].Value.ToUpper(culture));
    }
    string Sentence(string s){
        if(s.Length==0)return s;
        s=Capitalize(s);
        if(char.IsLetterOrDigit(s[s.Length-1]))s+=".";
        return s;
    }
    public bool SeparatePhrases{get{return mode==2;}}
    public string Phrase(string raw,Vocabulary words,bool final){
        string s=words.Apply(Spoken(raw));
        return formatPhrase(s,final);
    }
    string formatPhrase(string s,bool final){
        return mode==2&&final?Sentence(s):s;
    }
    public string Finish(string s){return mode==1?Sentence(s):s;}
    public static bool Space(char previous,char next){
        return previous!='\n'&&previous!='\r'&&next!='\n'&&next!='\r'&&".,;:!?".IndexOf(next)<0;
    }
}
