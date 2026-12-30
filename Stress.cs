using System;
using System.IO;
using System.Diagnostics;
class Stress {
#if LINUX_PROBE
 [System.Runtime.InteropServices.DllImport("libc")] static extern int malloc_trim(UIntPtr pad);
#endif
 static void Measure(string step){
   GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
   using(var p=Process.GetCurrentProcess()){
     Console.WriteLine("{0}: managed={1} KiB, RSS={2} KiB, handles={3}",step,GC.GetTotalMemory(false)/1024,p.WorkingSet64/1024,p.HandleCount);
   }
 }
 static void Main(string[] args){
    var wav=File.ReadAllBytes(args[0]);
    int start=System.Text.Encoding.ASCII.GetString(wav).IndexOf("data")+8;
    byte[] block=new byte[1280];float[] audio=new float[32000];
    for(int i=0;i<audio.Length;i++)audio[i]=BitConverter.ToInt16(wav,start+2*i)/32768f;
    if(args.Length>1){
        for(int n=1;n<=20;n++){
            using(var t=new Translator("small-q5.bin")){
                if(t.Run(audio,"en",true)=="")throw new Exception("Missing output");
                if(n==1)Measure("Whisper loaded");
            }
            Measure("Whisper released "+n);
#if LINUX_PROBE
            malloc_trim(UIntPtr.Zero);Measure("After Linux allocator trim "+n);
#endif
        }
        return;
    }
    using(var d=new Decoder("model")){
        int finals=0;
        d.Level=n=>{};d.Output=(s,f)=>{if(f)finals++;};
        for(int n=1;n<=100;n++){
            d.Begin();bool cancel=n%2==0;
            for(int i=0;i<(cancel?3:50);i++){
                Buffer.BlockCopy(wav,start+i*block.Length,block,0,block.Length);d.Feed(block);
            }
            d.End(cancel);
            if(n%10==0)Measure("Vosk "+n);
        }
        Console.WriteLine("Final phrases "+finals);if(finals<50)throw new Exception();
    }
    Measure("Vosk released");
 }
}
