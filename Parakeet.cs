using System;
using System.IO;
using System.Security.Cryptography;
using SherpaOnnx;

// Optional multilingual TDT final recognition. Not streaming and not translation.
sealed class Parakeet : IDisposable {
    public const string Id="parakeet-v3";
    public const string Url="https://huggingface.co/csukuangfj/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8/resolve/ed5d745623472f97cfc2e6c2916ee248798fc5a8/";
    public static readonly SpeechModel Catalog=new SpeechModel(Id,"auto","Parakeet V3 INT8 · final pass","",670576784,"",Id,true);
    public static readonly string[] Files={"encoder.int8.onnx","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"};
    public static readonly long[] Sizes={652282294,11845274,6355277,93939};
    public static readonly string[] Hashes={
        "1afbe69c1ffdabee94755f42e4daf1d93549131a3da11356bda84fcef0f2c479",
        "0222a86147299d4dee90edf95b6d13827edb42ad8b7c9cf0b2582f030937c0b5",
        "cbd02f3696e9944970111fb439d9c3fd365a80374565f13f2b9c7007d253fc98",
        "d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d"};
    public static string Folder {get{return Path.Combine(LanguageSupport.Storage,Id);}}
    public static bool Installed(string folder){
        for(int i=0;i<Files.Length;i++){
            var f=new FileInfo(Path.Combine(folder,Files[i]));
            if(!f.Exists||f.Length!=Sizes[i])return false;
        }
        return true;
    }
    OfflineRecognizer recognizer;
    public Parakeet(string folder,int threads){
        if(!Installed(folder))throw new IOException("Parakeet model missing. Install it from Speech models first.");
        for(int i=0;i<Files.Length;i++){
            using(var f=File.OpenRead(Path.Combine(folder,Files[i])))
            using(var h=SHA256.Create()){
                if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=Hashes[i])
                    throw new IOException("Parakeet checksum mismatch. Reinstall the model.");
            }
        }
        var c=new OfflineRecognizerConfig();
        c.FeatConfig.SampleRate=16000;c.FeatConfig.FeatureDim=80;
        c.ModelConfig.Transducer.Encoder=Path.Combine(folder,Files[0]);
        c.ModelConfig.Transducer.Decoder=Path.Combine(folder,Files[1]);
        c.ModelConfig.Transducer.Joiner=Path.Combine(folder,Files[2]);
        c.ModelConfig.Tokens=Path.Combine(folder,Files[3]);
        c.ModelConfig.NumThreads=Math.Max(1,Math.Min(threads==0?Math.Min(4,Environment.ProcessorCount/2):threads,Math.Max(1,Environment.ProcessorCount-1)));
        c.ModelConfig.Provider="cpu";c.ModelConfig.ModelType="nemo_transducer";
        c.DecodingMethod="greedy_search";
        recognizer=new OfflineRecognizer(c);
    }
    public string Run(float[] pcm,int count){
        if(recognizer==null)throw new ObjectDisposedException("Parakeet");
        if(count<=0||count>pcm.Length)throw new ArgumentOutOfRangeException("count");
        if(count!=pcm.Length){var copy=new float[count];Array.Copy(pcm,copy,count);pcm=copy;}
        using(var s=recognizer.CreateStream()){
            s.AcceptWaveform(16000,pcm);recognizer.Decode(s);return (s.Result.Text??"").Trim();
        }
    }
    public void Dispose(){if(recognizer!=null){recognizer.Dispose();recognizer=null;}}
}
