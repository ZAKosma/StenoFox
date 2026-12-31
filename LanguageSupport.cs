using System;
using System.IO;
using System.Linq;

sealed class SpeechModel {
    public readonly string Id,Code,Title,FileName,Hash,Legacy,Url;
    public readonly long Bytes;
    public readonly bool Final;
    public SpeechModel(string id,string code,string title,string file,long bytes,string hash,string legacy,bool final=false){
        Id=id;Code=code;Title=title;FileName=file;Bytes=bytes;Hash=hash;Legacy=legacy;Final=final;
        Url=(final?"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/":"https://alphacephei.com/vosk/models/")+file;
    }
    public override string ToString(){return Title;}
    public string Managed(string storage){return Path.Combine(storage,Id);}
    public bool Valid(string path){
        if(Id==Parakeet.Id)return Parakeet.Installed(path);
        if(Final)return File.Exists(path)&&new FileInfo(path).Length==Bytes;
        if(Id=="pt-small"&&File.Exists(Path.Combine(path,"final.mdl"))&&File.Exists(Path.Combine(path,"HCLr.fst"))&&File.Exists(Path.Combine(path,"Gr.fst"))&&File.Exists(Path.Combine(path,"mfcc.conf")))return true;
        return File.Exists(Path.Combine(path,"am","final.mdl"))&&File.Exists(Path.Combine(path,"conf","model.conf"))&&Directory.Exists(Path.Combine(path,"graph"));
    }
    public string Resolve(string root,string storage){
        string managed=Managed(storage);
        if(Valid(managed))return managed;
        return Path.Combine(root,Legacy);
    }
}
static class LanguageSupport {
    public static readonly string[] Codes={"en","it","es","fr","de","pt"};
    public static readonly string[] Names={"English","Italiano","Español","Français","Deutsch","Português"};
    public static readonly SpeechModel[] Models={
        new SpeechModel("en-small","en","English · lightweight","vosk-model-small-en-us-0.15.zip",41205931,"30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498","model"),
        new SpeechModel("en-plus","en","English · enhanced","vosk-model-en-us-0.22-lgraph.zip",130557655,"d9838b4aaa82a75c4a17f5aca300eaca129aaab2a7cbf951bafbb500eb9c4334","model-en-plus"),
        new SpeechModel("it-small","it","Italiano · lightweight","vosk-model-small-it-0.22.zip",49665141,"9ec65e75861d1c6c2e457cccd932705340dcdf233f5b239f00733b4de0bf3267","model-it"),
        new SpeechModel("es-small","es","Español · lightweight","vosk-model-small-es-0.42.zip",39817833,"09b239888f633ef2f0b4e09736e3d9936acfd810bc65d53fad45261762c6511f","model-es"),
        new SpeechModel("fr-small","fr","Français · lightweight","vosk-model-small-fr-0.22.zip",42233323,"cabf6180e177eb9b3a9a9d43a437bd5e549f3a7d09525e5d69a3fed787be12ad","model-fr"),
        new SpeechModel("de-small","de","Deutsch · lightweight","vosk-model-small-de-0.15.zip",46499967,"b7e53c90b1f0a38456f4cd62b366ecd58803cd97cd42b06438e2c131713d5e43","model-de"),
        new SpeechModel("pt-small","pt","Português · experimental","vosk-model-small-pt-0.3.zip",32453112,"6e1ce909032e1afa7a88e68a3d628ecafff302bdf195befab308826c395e93b7","model-pt"),
        new SpeechModel("whisper-base","auto","Whisper Base Q5 · faster final pass","ggml-base-q5_1.bin",59707625,"422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898","base-q5.bin",true)
    };
    public static string Storage{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StenoFox","Models");}}
    public static string Normalize(string code){string c=(code??"").ToLowerInvariant();return Array.IndexOf(Codes,c)>=0?c:"en";}
    public static string Name(string code){return Names[Array.IndexOf(Codes,Normalize(code))];}
    public static SpeechModel Live(string code,string id=""){
        code=Normalize(code);return Models.FirstOrDefault(m=>!m.Final&&m.Code==code&&m.Id==id)??Models.First(m=>!m.Final&&m.Code==code);
    }
    public static string Model(string root,string code,string id=""){var m=Live(code,id);if(id==""&&!m.Valid(m.Resolve(root,Storage))){var alt=Models.FirstOrDefault(x=>!x.Final&&x.Code==m.Code&&x.Valid(x.Resolve(root,Storage)));if(alt!=null)m=alt;}return m.Resolve(root,Storage);}
    public static bool Installed(string root,string code,string id=""){var m=Live(code,id);return m.Valid(m.Resolve(root,Storage));}
    public static string Refinement(string root,string id){
        if(id=="whisper-base"){var m=Models.First(x=>x.Id==id);return m.Resolve(root,Storage);}
        return Path.Combine(root,"small-q5.bin");
    }
    public static string Commands(string code){
        switch(Normalize(code)){
            case "it":return "a capo / nuovo paragrafo / cancella ultima frase";
            case "es":return "nueva línea / nuevo párrafo / borra última frase";
            case "fr":return "nouvelle ligne / nouveau paragraphe / efface la dernière phrase";
            case "de":return "neue zeile / neuer absatz / letzten satz löschen";
            case "pt":return "nova linha / novo parágrafo / apaga última frase";
            default:return "new line / new paragraph / scratch that";
        }
    }
    public enum Edit { None, Line, Paragraph, Undo }
    public static Edit Command(string raw,string code){
        string s=(raw??"").Trim().ToLowerInvariant();
        if(Normalize(code)=="it"&&(s=="cancella l'ultima frase"||s=="cancella l’ultima frase"||s=="cancella l ultima frase"))return Edit.Undo;
        var commands=Commands(code).Split(new[]{" / "},StringSplitOptions.None);
        for(int i=0;i<commands.Length;i++)if(s==commands[i])return (Edit)(i+1);
        return Edit.None;
    }
    public static bool Reserved(string s){return Codes.Any(c=>Command(s,c)!=Edit.None);}
}
