using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;

sealed class Translator:IDisposable {
    // x64 whisper.cpp full_params, pinned Whisper.net.runtime 1.8.1.
    // Preserve all other fields from the library's default initializer.
    [StructLayout(LayoutKind.Explicit,Size=264)]
    struct Parameters {
        [FieldOffset(4)] public int threads;
        [FieldOffset(20)] public byte translate;
        [FieldOffset(21)] public byte noContext;
        [FieldOffset(72)] public IntPtr initialPrompt;
        [FieldOffset(22)] public byte noTimes;
        [FieldOffset(25)] public byte progress;
        [FieldOffset(27)] public byte printTimes;
        [FieldOffset(56)] public int audioCtx;
        [FieldOffset(96)] public IntPtr language;
        [FieldOffset(120)] public float increment;
        [FieldOffset(136)] public int best;
        [FieldOffset(140)] public int beam;
    }
    const string W="whisper";
    [DllImport(W)] static extern IntPtr whisper_init_from_file(byte[] file);
    [DllImport(W)] static extern void whisper_free(IntPtr ctx);
    [DllImport(W)] static extern Parameters whisper_full_default_params(int strategy);
    [DllImport(W)] static extern int whisper_full(IntPtr ctx,Parameters p,float[] pcm,int count);
    [DllImport(W)] static extern int whisper_full_n_segments(IntPtr ctx);
    [DllImport(W)] static extern IntPtr whisper_full_get_segment_text(IntPtr ctx,int index);
    [DllImport(W)] static extern int whisper_full_n_tokens(IntPtr ctx,int segment);
    [DllImport(W)] static extern int whisper_full_get_token_id(IntPtr ctx,int segment,int token);
    [DllImport(W)] static extern float whisper_full_get_token_p(IntPtr ctx,int segment,int token);
    [DllImport(W)] static extern int whisper_token_eot(IntPtr ctx);
    [DllImport(W)] static extern IntPtr whisper_lang_str(int lang);
    [DllImport(W)] static extern int whisper_full_lang_id(IntPtr ctx);
    IntPtr ctx;
    readonly int workers;
    public float Confidence{get;private set;}
    public Translator(string path,int threads=0){
        workers=threads;
        ctx=whisper_init_from_file(Encoding.UTF8.GetBytes(path+"\0"));
        if(ctx==IntPtr.Zero)throw new Exception("Cannot open the selected Whisper model. Install it or select Small in Settings.");
    }
    public string Language {get{return Marshal.PtrToStringAnsi(whisper_lang_str(whisper_full_lang_id(ctx)));}}
    public string Run(float[] pcm,string source,bool english,int samples=-1,string prompt=""){
        if(samples<0)samples=pcm.Length;
        if(samples==0||samples>pcm.Length)throw new ArgumentOutOfRangeException("samples");
        if(ctx==IntPtr.Zero)throw new ObjectDisposedException("Translator");
        var p=whisper_full_default_params(0);
        p.threads=Math.Max(1,Math.Min(workers==0?Math.Max(1,Math.Min(4,Environment.ProcessorCount/2)):workers,Math.Max(1,Environment.ProcessorCount-1)));
        p.audioCtx=Math.Min(1500,Math.Max(256,samples/320+100));
        p.language=Marshal.StringToHGlobalAnsi(source);
        Confidence=-1;
        byte[] hint=Encoding.UTF8.GetBytes((prompt??"")+"\0");
        IntPtr hintPtr=IntPtr.Zero;
        p.translate=(byte)(english?1:0);p.progress=p.printTimes=0;p.noTimes=1;p.beam=3;p.best=1;p.increment=0;
        try{
            if(hint.Length>1&&hint.Length<=241){hintPtr=Marshal.AllocHGlobal(hint.Length);Marshal.Copy(hint,0,hintPtr,hint.Length);p.initialPrompt=hintPtr;p.noContext=1;}
            if(whisper_full(ctx,p,pcm,samples)!=0)throw new Exception("Whisper could not decode the audio.");
            var s=new StringBuilder();
            for(int i=0;i<whisper_full_n_segments(ctx);i++){
                var ptr=whisper_full_get_segment_text(ctx,i);int n=0;
                while(Marshal.ReadByte(ptr,n)!=0)n++;
                var buf=new byte[n];Marshal.Copy(ptr,buf,0,n);
                s.Append(Encoding.UTF8.GetString(buf));
            }
            try{
                int eot=whisper_token_eot(ctx);var scores=new List<float>();
                for(int i=0;i<whisper_full_n_segments(ctx);i++)
                    for(int j=0;j<whisper_full_n_tokens(ctx,i);j++)
                        if(whisper_full_get_token_id(ctx,i,j)<eot)scores.Add(whisper_full_get_token_p(ctx,i,j));
                Confidence=ConfidenceScore.Mean(scores);
            }catch(EntryPointNotFoundException){}
            return s.ToString().Trim();
        }finally{if(hintPtr!=IntPtr.Zero)Marshal.FreeHGlobal(hintPtr);Marshal.FreeHGlobal(p.language);}
    }
    public void Dispose(){if(ctx!=IntPtr.Zero)whisper_free(ctx);ctx=IntPtr.Zero;}
}

sealed class Phrases {
    // One reusable buffer. Emit must consume it synchronously.
    readonly float[] current;
    readonly double threshold;
    readonly int minimum;
    public Phrases(int seconds=7,int pause=500,int gate=1,int voiceMs=250){
        current=new float[seconds*16000];PauseSamples=pause*16;
        minimum=voiceMs*16;
        threshold=new[]{.000015,.000046,.00012,.00032}[gate];
    }
    public NeuralSpeech Neural;
    int used,quiet,spoken;
    long clock;
    public long StartSample{get;private set;}
    public int PauseSamples=8000;
    public Action<float[],int> Emit;
    public void Add(byte[] b){
        int offset=0;
        while(offset+1<b.Length){
            int count=Math.Min((b.Length-offset)/2,current.Length-used);
            bool? voice=Neural==null?null:Neural.Observe(b,offset,count*2);
            double energy=0;
            for(int i=0;i<count;i++,offset+=2){
                float x=BitConverter.ToInt16(b,offset)/32768f;
                current[used++]=x;energy+=x*x;
            }
            if(voice??(energy>count*threshold)){if(spoken==0)StartSample=clock;spoken+=count;quiet=0;}
            else quiet=Math.Min(quiet+count,32000);
            if(spoken==0&&used>4800){
                Array.Copy(current,used-4800,current,0,4800);used=4800;
            }
            clock+=count;
            if(used==current.Length||quiet>=PauseSamples&&spoken>0)Flush();
        }
    }
    public void Flush(){
        if(spoken>=minimum){
            if(used<17600)Array.Clear(current,used,17600-used);
            Emit(current,Math.Max(used,17600));
        }
        quiet=spoken=used=0;
    }
}
