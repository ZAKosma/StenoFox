using System;
using System.Collections.Generic;

partial class Options {
    public string DictationCode="en",DictationModel="",FinalModel="whisper-small";
    public int InsertMethod;
    public bool AdaptiveSpeech=true,NeuralVad=false,WarmFinal=false;
    public int Backend=0,TextFormat=0,ConfidenceFloor=65;
    public bool ContextBias=false,SpokenPunctuation=false,ConfidenceHints=true;
    public string ContextTerms="";
    public string ConversationModel="whisper-small";
    public string Spoken="auto",Key="F8",Mic="",Rules="",ConversationInput="",SecondInput="";
    public bool WhisperFinal,Commands,HistoryNotice,Hold,Buffer,Compact,HideIdle,Ready;
    public bool KeepDictation=true,ReviewFirst;
    public int PreviewLines=8,TextSize=16,Alpha=88,X=int.MinValue,Y=int.MinValue;
    public int Pause=600,Profile;
    public int Code {get{return Interaction.Code(Key);}}
    public int Frame {get{return Profile==1?40:Profile==2?80:Environment.ProcessorCount>=6?40:80;}}
    public int ConversationMode,TurnPause=500,TurnLength=7,SpeakerLimit=8,MatchStyle=1,Gate=1;
    public int EditCopies=5,RecoveryDays=30,CheckpointMs=1000,SaveMs=950,Threads,CacheSeconds=60,QueueSeconds=30,RefineSeconds=120;
    public int ScrollLines=3,Accent,SpeechFloor=260,DictationQueue=8,MinimumVoice=250;
    public bool RecordDictation=false;
    public bool Expanded=false,UseBook=true,UseRules=true,RecoveryReminder=true,AlwaysOnTop=true,ClickBuffer=false;
    public static readonly string[] Codes="auto es fr de it pt zh ja ko ar hi ru uk vi tl pl tr nl sv fa he id th el ro cs bn ta ur en".Split(' ');
    public static readonly string[] Languages="Auto · each turn|Spanish|French|German|Italian|Portuguese|Chinese|Japanese|Korean|Arabic|Hindi|Russian|Ukrainian|Vietnamese|Tagalog|Polish|Turkish|Dutch|Swedish|Persian|Hebrew|Indonesian|Thai|Greek|Romanian|Czech|Bengali|Tamil|Urdu|English".Split('|');
    public static readonly string[] Modes={"Shared mic · auto voices","Two inputs · simultaneous","Translation only","System audio · auto voices","Mic + system audio"};
    public Options Copy(){return (Options)MemberwiseClone();}
    public void ReadValue(string name,object stored){
        var field=typeof(Options).GetField(name);
        if(field==null||field.IsStatic||stored==null)return;
        string s=stored.ToString();int n;bool b;
        if(field.FieldType==typeof(int)&&int.TryParse(s,out n))field.SetValue(this,n);
        if(field.FieldType==typeof(bool)&&bool.TryParse(s,out b))field.SetValue(this,b);
        if(field.FieldType==typeof(string))field.SetValue(this,s);
    }
    static int Pick(int x, int fallback,params int[] valid){return Array.IndexOf(valid,x)<0?fallback:x;}
    public void Normalize(){
        DictationCode=LanguageSupport.Normalize(DictationCode);
        DictationModel=LanguageSupport.Live(DictationCode,DictationModel).Id;
        FinalModel=FinalModel=="whisper-base"||FinalModel==Parakeet.Id?FinalModel:"whisper-small";
        ConversationModel=ConversationModel=="whisper-base"?"whisper-base":"whisper-small";
        InsertMethod=Pick(InsertMethod,0,0,1,2);
        Backend=Pick(Backend,0,0,1,2);
        TextFormat=Pick(TextFormat,0,0,1,2);
        ConfidenceFloor=Pick(ConfidenceFloor,65,50,65,80,90);
        ContextTerms=ContextTerms??"";if(ContextTerms.Length>2000)ContextTerms=ContextTerms.Substring(0,2000);
        if(!KeepDictation)RecordDictation=false;
        if(Array.IndexOf(Interaction.Keys,Key)<0)Key="F8";
        if(Array.IndexOf(Codes,Spoken)<0)Spoken="auto";
        Alpha=Math.Max(55,Math.Min(100,Alpha));
        PreviewLines=Pick(PreviewLines,8,3,5,8,12,16,24);
        TextSize=Pick(TextSize,16,14,16,19,22);
        Pause=Pick(Pause,600,300,450,600,750,900,1050,1200,1350,1500);
        Profile=Pick(Profile,0,0,1,2);
        ConversationMode=Pick(ConversationMode,0,0,1,2,3,4);
        TurnPause=Pick(TurnPause,500,320,500,720,960,1280);
        TurnLength=Pick(TurnLength,7,4,7,10,15);
        SpeakerLimit=Pick(SpeakerLimit,8,2,3,4,5,6,7,8);
        MatchStyle=Pick(MatchStyle,1,0,1,2);
        Gate=Pick(Gate,1,0,1,2,3);
        RecoveryDays=Pick(RecoveryDays,30,7,14,30,60,90,180);
        EditCopies=Pick(EditCopies,5,3,5,10,20);
        CheckpointMs=Pick(CheckpointMs,1000,500,1000,2000,5000);
        SaveMs=Pick(SaveMs,950,500,950,2000,5000);
        Threads=Pick(Threads,0,0,1,2,3,4,6,8);
        CacheSeconds=Pick(CacheSeconds,60,0,15,60,180,600);
        QueueSeconds=Pick(QueueSeconds,30,10,20,30,60,120);
        RefineSeconds=Pick(RefineSeconds,120,30,60,120,300);
        ScrollLines=Pick(ScrollLines,3,1,3,5,10);
        Accent=Pick(Accent,0,0,1,2,3,4);
        SpeechFloor=Pick(SpeechFloor,260,100,180,260,420,650);
        DictationQueue=Pick(DictationQueue,8,4,8,15,30);
        MinimumVoice=Pick(MinimumVoice,250,160,250,400,640);
    }
}
