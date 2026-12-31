using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

// Each turn gets a fresh recognizer. Only normalized vectors live across turns.
sealed class VoiceMap:IDisposable {
    const string Lib="libvosk";
    [DllImport(Lib)] static extern void vosk_set_log_level(int level);
    [DllImport(Lib)] static extern IntPtr vosk_model_new(byte[] path);
    [DllImport(Lib)] static extern IntPtr vosk_spk_model_new(byte[] path);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_new_spk(IntPtr model,float rate,IntPtr speaker);
    [DllImport(Lib)] static extern int vosk_recognizer_accept_waveform(IntPtr r,byte[] data,int size);
    [DllImport(Lib)] static extern IntPtr vosk_recognizer_final_result(IntPtr r);
    [DllImport(Lib)] static extern void vosk_recognizer_free(IntPtr r);
    [DllImport(Lib)] static extern void vosk_model_free(IntPtr m);
    [DllImport(Lib)] static extern void vosk_spk_model_free(IntPtr m);
    [DataContract] sealed class Vector {
        [DataMember] public float[] spk {get;set;}
        [DataMember] public int spk_frames {get;set;}
    }
    readonly DataContractJsonSerializer json=new DataContractJsonSerializer(typeof(Vector));
    readonly byte[] bytes=new byte[15*32000];
    IntPtr model,speaker;
    public readonly Clusters Voices=new Clusters();
    public VoiceMap(string folder,int limit=8,int style=1){
        Voices.Limit=limit;Voices.Style=style;
        vosk_set_log_level(-1);
        try{
            model=vosk_model_new(Encoding.UTF8.GetBytes(Path.Combine(folder,"model")+"\0"));
            if(model!=IntPtr.Zero)speaker=vosk_spk_model_new(Encoding.UTF8.GetBytes(Path.Combine(folder,"vosk-model-spk-0.4")+"\0"));
            if(speaker==IntPtr.Zero)throw new Exception("Missing voice model. Extract the full update or choose Translation only.");
        }catch{Dispose();throw;}
    }
    public int Identify(float[] pcm,int count){
        if(pcm==null||count<1||count>pcm.Length||count>bytes.Length/2)throw new ArgumentOutOfRangeException("count");
        var r=vosk_recognizer_new_spk(model,16000,speaker);
        if(r==IntPtr.Zero)throw new Exception("Could not initialize voice tracking.");
        try{
            for(int i=0;i<count;i++){short v=(short)Math.Max(-32768,Math.Min(32767,float.IsNaN(pcm[i])?0:pcm[i]*32768));bytes[2*i]=(byte)v;bytes[2*i+1]=(byte)(v>>8);}
            if(vosk_recognizer_accept_waveform(r,bytes,count*2)<0)return 0;
            var ptr=vosk_recognizer_final_result(r);
            if(ptr==IntPtr.Zero)return 0;
            int size=0;while(Marshal.ReadByte(ptr,size)!=0)size++;
            var data=new byte[size];Marshal.Copy(ptr,data,0,size);
            using(var s=new MemoryStream(data)){
                var v=(Vector)json.ReadObject(s);
                return Voices.Assign(v.spk,v.spk_frames);
            }
        }finally{vosk_recognizer_free(r);Array.Clear(bytes,0,count*2);}
    }
    public void Dispose(){
        if(speaker!=IntPtr.Zero)vosk_spk_model_free(speaker);
        if(model!=IntPtr.Zero)vosk_model_free(model);
        speaker=model=IntPtr.Zero;Voices.Clear();
    }
}

sealed class Clusters {
    readonly List<float[]> centers=new List<float[]>();
    public double LastSimilarity;
    public int Limit=8,Style=1;
    public void Clear(){foreach(var x in centers)Array.Clear(x,0,x.Length);centers.Clear();}
    static double Dot(float[] a,float[] b){double d=0;for(int i=0;i<a.Length;i++)d+=a[i]*b[i];return d;}
    static bool Normalize(float[] v){
        double norm=Math.Sqrt(Dot(v,v));if(!(norm>0)||double.IsInfinity(norm))return false;
        for(int i=0;i<v.Length;i++)v[i]=(float)(v[i]/norm);
        return true;
    }
    public int Assign(float[] v,int frames){
        LastSimilarity=-2;
        if(v==null||v.Length==0||frames<65||v.Length>4096)return 0;
        v=(float[])v.Clone();
        if(!Normalize(v))return 0;
        double best=-2,next=-2;int match=-1;
        for(int i=0;i<centers.Count;i++){
            if(v.Length!=centers[i].Length)return 0;
            double score=Dot(v,centers[i]);
            if(score>best){next=best;best=score;match=i;}else next=Math.Max(next,score);
        }
        LastSimilarity=best;
        double bias=(Style-1)*.08;
        if(best<.60+bias){
            if(frames<100||centers.Count>=Limit)return 0;
            centers.Add(v);return centers.Count;
        }
        if(best<.66+bias||best-next<.07)return 0;
        if(best>.72&&best-next>=.12&&frames>=130){
            var c=centers[match];
            float mix=best>.85?.2f:.08f;
            for(int i=0;i<v.Length;i++)c[i]=(1-mix)*c[i]+mix*v[i];
            Normalize(c);
        }
        return match+1;
    }
}

static class TurnTags {
    // Only edit generated prefixes at line starts. Never search spoken text.
    public static readonly Regex Tag=new Regex(@"(?m)^\[(\d+:\d\d:\d\d) \| Speaker (\d+|\?)(?: · ([^\]\r\n|]*))? \| ([a-z-]+)\] ");
    public static string Prefix(long samples,int id,string language,string label=""){
        long sec=samples/16000;
        return "["+string.Format("{0:00}:{1:00}:{2:00}",sec/3600,sec/60%60,sec%60)+" | Speaker "+(id==0?"?":id.ToString())+(label==""?"":" · "+label)+" | "+language+"] ";
    }
    public static string Edit(string body,string old,string number,string label,int index){
        int i=-1;
        return Tag.Replace(body,m=>{
            i++;
            if((index>=0&&i!=index)||m.Groups[2].Value!=old)return m.Value;
            return "["+m.Groups[1].Value+" | Speaker "+number+(label==""?"":" · "+label)+" | "+m.Groups[4].Value+"] ";
        });
    }
}
