using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Collections.Generic;

sealed class Vocabulary {
    readonly Dictionary<string,string> words=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly Regex pattern;
    public Vocabulary(string rules) {
        var keys=new List<string>();
        foreach(string raw in rules.Split('\n')) {
            if(raw.Trim()=="")continue;
            string[] pair=raw.Split(new[]{'='},2);
            if(pair.Length!=2 || pair[0].Trim()=="" || pair[1].Trim()=="")
                throw new ArgumentException("Use one spoken phrase = replacement per line.");
            string key=pair[0].Trim();
            if(!words.ContainsKey(key))keys.Add(key);
            words[key]=pair[1].Trim();
        }
        if(keys.Count==0)return;
        keys.Sort((a,b)=>b.Length.CompareTo(a.Length));
        pattern=new Regex(@"(?<!\w)(?:"+string.Join("|",keys.ConvertAll(Regex.Escape))+@")(?!\w)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public IEnumerable<string> Terms{get{return words.Values;}}
    public string Apply(string text){return pattern==null?text:pattern.Replace(text,m=>words[m.Value]);}
}

sealed class Decoder:IDisposable {
    const string Lib="libvosk";
    [DllImport(Lib)] static extern IntPtr vosk_model_new(byte[] path);
    [DllImport(Lib)] static extern void vosk_set_log_level(int level);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_new(IntPtr model,float rate);
    [DllImport(Lib)] static extern int vosk_recognizer_accept_waveform(IntPtr r,byte[] data,int size);
    [DllImport(Lib)] static extern void vosk_recognizer_set_words(IntPtr r,int enabled);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_partial_result(IntPtr r);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_result(IntPtr r);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_final_result(IntPtr r);
    [DllImport(Lib)] static extern void vosk_recognizer_free(IntPtr r);
    [DllImport(Lib)] static extern void vosk_model_free(IntPtr m);
    [DataContract] class Word { [DataMember] public float? conf; }
    [DataContract] class Result {
        [DataMember] public Word[] result {get;set;}
        [DataMember] public string partial {get;set;}
        [DataMember] public string text {get;set;}
    }
    readonly DataContractJsonSerializer json=new DataContractJsonSerializer(typeof(Result));
    IntPtr r,model;
    string last="";
    readonly SpeechGate gate=new SpeechGate();
    public bool Adaptive=false,ReportConfidence=false;
    public float LastConfidence{get;private set;}
    public NeuralSpeech Neural;
    public int Pause=800,SpeechFloor=260;
    public Action<string,bool> Output;
    public Action<int> Level;
    public Decoder(string path) {
        vosk_set_log_level(-1);
        model=vosk_model_new(System.Text.Encoding.UTF8.GetBytes(path+"\0"));
        if(model==IntPtr.Zero)throw new Exception("Cannot load speech model. Extract the entire ZIP to a local folder.");
    }
    public void Begin(){
        if(model==IntPtr.Zero)throw new ObjectDisposedException("Decoder");
        if(r!=IntPtr.Zero)throw new InvalidOperationException("Session already active.");
        r=vosk_recognizer_new(model,16000);
        if(r==IntPtr.Zero)throw new Exception("Cannot start Vosk.");
        if(ReportConfidence)vosk_recognizer_set_words(r,1);
        LastConfidence=-1;last="";gate.Reset();
    }
    string Parse(IntPtr ptr,bool final=false) {
        int len=0;
        while(Marshal.ReadByte(ptr,len)!=0)len++;
        byte[] b=new byte[len];Marshal.Copy(ptr,b,0,len);
        using(var ms=new MemoryStream(b)){
            var v=(Result)json.ReadObject(ms);
            if(final)LastConfidence=v.result==null?-1:ConfidenceScore.Mean(System.Linq.Enumerable.Select(v.result,w=>w.conf??-1f));
            return (v.text??v.partial??"").Trim();
        }
    }
    void Commit(IntPtr ptr){
        string text=Parse(ptr,true);
        if(text!="")Output(text,true);
        last="";gate.Boundary();
    }
    public void Feed(byte[] pcm){
        if(r==IntPtr.Zero)throw new InvalidOperationException("No active session.");
        double sum=0;
        for(int i=0;i<pcm.Length;i+=2){double v=BitConverter.ToInt16(pcm,i);sum+=v*v;}
        int rms=(int)Math.Sqrt(sum/Math.Max(1,pcm.Length/2));
        if(Level!=null)Level(Math.Min(100,(int)(Math.Sqrt(rms)*1.6)));
        bool? voice=Neural==null?null:Neural.Observe(pcm,0,pcm.Length);
        gate.Observe(rms,pcm.Length/32,SpeechFloor,Adaptive,voice);
        int state=vosk_recognizer_accept_waveform(r,pcm,pcm.Length);
        if(state<0)throw new Exception("Audio recognition failed.");
        if(state==1){Commit(vosk_recognizer_result(r));return;}
        string text=Parse(vosk_recognizer_partial_result(r));
        if(text!=last){last=text;Output(text,false);}
        if(last!="" && gate.QuietMs>=Pause)Commit(vosk_recognizer_final_result(r));
    }
    public void End(bool discard) {
        if(r==IntPtr.Zero)return;
        try{if(!discard)Commit(vosk_recognizer_final_result(r));}
        finally{vosk_recognizer_free(r);r=IntPtr.Zero;last="";}
    }
    public void Dispose(){End(true);if(model!=IntPtr.Zero)vosk_model_free(model);model=IntPtr.Zero;}
}
