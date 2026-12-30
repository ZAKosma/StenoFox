using System;
using System.IO;

// Dictation language is independent of the conversation language.
static class LanguageSupport {
    public static string Normalize(string code){return string.Equals(code,"it",StringComparison.OrdinalIgnoreCase)?"it":"en";}
    public static string Name(string code){return Normalize(code)=="it"?"Italiano":"English";}
    public static string Model(string root,string code){return Path.Combine(root,Normalize(code)=="it"?"model-it":"model");}
    public static bool Installed(string root,string code){return File.Exists(Path.Combine(Model(root,code),"am","final.mdl"));}
    public enum Edit { None, Line, Paragraph, Undo }
    public static Edit Command(string raw,string code){
        string s=raw.Trim().ToLowerInvariant();
        if(Normalize(code)=="it"){
            switch(s){
                case "a capo": return Edit.Line;
                case "nuovo paragrafo": return Edit.Paragraph;
                case "cancella ultima frase": case "cancella l'ultima frase": case "cancella l’ultima frase": case "cancella l ultima frase": return Edit.Undo;
            }
        }else{
            switch(s){
                case "new line": return Edit.Line;
                case "new paragraph": return Edit.Paragraph;
                case "scratch that": return Edit.Undo;
            }
        }
        return Edit.None;
    }
}
