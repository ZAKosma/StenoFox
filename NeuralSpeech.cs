using System;
using System.IO;
using SherpaOnnx;

// One native detector per input, owned by the recognition worker. Never filters
// the raw recording or Vosk input. Drain completed segments without copying.
sealed class NeuralSpeech : IDisposable {
    VoiceActivityDetector detector;
    readonly float[] frame=new float[512];
    int used;
    bool speech;
    public readonly bool Requested;
    public bool Active {get{return detector!=null;}}
    public NeuralSpeech(string root,bool enabled,int sensitivity){
        Requested=enabled;
        if(!enabled)return;
        string path=Path.Combine(root,"silero_vad.onnx");
        if(!File.Exists(path))return;
        try{
        // Validate the exact bundled model before entering native code.
        using(var f=File.OpenRead(path))using(var h=System.Security.Cryptography.SHA256.Create()){
            if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()!="9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6")return;
        }
            var config=new VadModelConfig();
            config.SampleRate=16000;config.NumThreads=1;config.Provider="cpu";
            config.SileroVad.Model=path;
            config.SileroVad.WindowSize=512;
            config.SileroVad.Threshold=new[]{0.35f,0.50f,0.65f,0.80f}[Math.Max(0,Math.Min(3,sensitivity))];
            config.SileroVad.MinSpeechDuration=0.10f;
            config.SileroVad.MinSilenceDuration=0.10f;
            config.SileroVad.MaxSpeechDuration=15;
            detector=new VoiceActivityDetector(config,20);
        }catch(Exception){Dispose();}
    }
    // null means use the original energy heuristic. A partial 32ms frame
    // retains the most recent classification; up to 31ms of latency.
    public bool? Observe(byte[] pcm,int offset,int count){
        if(detector==null)return null;
        try{
            bool detected=false;
            for(int i=offset;i+1<offset+count;i+=2){
                frame[used++]=BitConverter.ToInt16(pcm,i)/32768f;
                if(used==frame.Length){
                    used=0;detector.AcceptWaveform(frame);
                    speech=detector.IsSpeechDetected();
                    detected|=speech;
                    while(!detector.IsEmpty())detector.Pop();
                }
            }
            return detected||speech;
        }catch(Exception){Dispose();return null;}
    }
    public void Dispose(){if(detector!=null){detector.Dispose();detector=null;}used=0;speech=false;}
}
