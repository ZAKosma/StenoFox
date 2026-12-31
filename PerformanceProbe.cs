using System;
using System.IO;
using System.Diagnostics;
using System.Text;

static class PerformanceProbe {
    // Fixed synthetic prompt, never microphone input or saved transcripts.
    public static string Run(string root,Options options,Func<bool> cancelled){
        string file=Path.Combine(root,"benchmark-16k.pcm.b64");
        var info=new FileInfo(file);
        if(!info.Exists||info.Length<1000||info.Length>InferenceClient.MaxSamples*3)
            throw new IOException("Benchmark fixture missing or invalid. Reinstall the update.");
        byte[] pcm=Convert.FromBase64String(File.ReadAllText(file));
        if(pcm.Length<32000||pcm.Length>InferenceClient.MaxSamples*2||pcm.Length%2!=0)throw new IOException("Invalid benchmark PCM.");
        float[] samples=new float[pcm.Length/2];
        for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(pcm,2*i)/32768f;
        bool bird=options.FinalModel==Parakeet.Id;
        string model=bird?Parakeet.Folder:LanguageSupport.Refinement(root,options.FinalModel);
        var watch=Stopwatch.StartNew();
        using(var client=new InferenceClient(root,model,options.Threads,bird,options.Backend,cancelled)){
            long totalLoad=watch.ElapsedMilliseconds;
            string result=client.Run(samples,"en",false,samples.Length);
            long first=client.LastDecodeMs;
            client.Run(samples,"en",false,samples.Length);
            long second=client.LastDecodeMs;
            double seconds=samples.Length/16000.0;
            return "Requested engine: "+options.FinalModel+"\r\nActual backend: "+client.Backend+"\r\n"+
                (client.Fallback==""?"":client.Fallback+"\r\n")+
                "Logical CPU cores: "+Environment.ProcessorCount+"\r\n"+
                "Sample length: "+seconds.ToString("F2")+" s\r\n"+
                "Worker startup: "+totalLoad+" ms\r\nFirst decode: "+first+" ms\r\nWarm decode: "+second+" ms\r\n"+
                "Warm real-time factor: "+(second/1000.0/seconds).ToString("F2")+"x (lower is faster)\r\n"+
                "Peak worker resident memory: "+client.WorkingMiB+" MiB (not GPU VRAM)\r\n\r\n"+
                "Synthetic sample result:\r\n"+result;
        }
    }
}
