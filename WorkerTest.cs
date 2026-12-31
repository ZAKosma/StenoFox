using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Threading.Tasks;

static class WorkerTest {
    static void Check(bool condition,string what){if(!condition)throw new Exception(what);Console.WriteLine("PASS "+what);}
    public static void Main(string[] args){
        string root=args[0],model=args[1],fixture=args[2];
        byte[] pcm=File.ReadAllBytes(fixture);
        float[] audio=new float[pcm.Length/2];
        for(int i=0;i<audio.Length;i++)audio[i]=BitConverter.ToInt16(pcm,i*2)/32768f;
        int pid;
        using(var worker=new InferenceClient(root,model,2,false,0,()=>false)){
            pid=worker.WorkerPid;
            Check(worker.Backend=="Whisper CPU","CPU worker initialized");
            string first=worker.Run(audio,"en",false,audio.Length);
            Check(first.Length>0,"native recognition: "+first);
            Console.WriteLine("load="+worker.LoadMs+" ms; decode="+worker.LastDecodeMs+" ms; peak="+worker.WorkingMiB+" MiB");
            string second=worker.Run(audio,"en",true,audio.Length);
            Check(second.Length>0&&worker.Language=="en","second decode and translation on same child");
            Console.WriteLine("warm decode="+worker.LastDecodeMs+" ms");
            try{worker.Run(audio,"en",false,audio.Length+1);throw new Exception("invalid length accepted");}catch(ArgumentOutOfRangeException){Console.WriteLine("PASS bounded sample count");}
        }
        bool exited=false;try{using(var proc=Process.GetProcessById(pid))exited=proc.HasExited;}catch(ArgumentException){exited=true;}
        Check(exited,"normal disposal releases child process");
        using(var worker=new InferenceClient(root,model,2,false,2,()=>false)){
            Check(worker.Backend=="Whisper CPU"&&worker.Fallback.Contains("not installed"),"missing CUDA runtime fallback");
        }
        string cuda=Path.Combine(root,"cuda");Directory.CreateDirectory(cuda);
        File.Copy(args[3],Path.Combine(cuda,InferenceClient.Exe),true);
        File.WriteAllText(Path.Combine(cuda,"ggml-cuda-whisper.dll"),"TEST PLACEHOLDER ONLY");
        Environment.SetEnvironmentVariable("STENOFOX_MOCK","crash-load");
        using(var worker=new InferenceClient(root,model,2,false,2,()=>false)){
            Check(worker.Backend=="Whisper CPU"&&worker.Fallback.Contains("unavailable"),"CUDA startup crash fallback");
        }
        Environment.SetEnvironmentVariable("STENOFOX_MOCK","crash-decode");
        using(var worker=new InferenceClient(root,model,2,false,2,()=>false)){
            Check(worker.Backend=="CUDA0","mock CUDA negotiated");
            string result=worker.Run(audio,"en",false,audio.Length);
            Check(result.Length>0&&worker.Backend=="Whisper CPU"&&worker.Fallback.Contains("retried"),"CUDA decode crash retried using real CPU worker");
        }
        Environment.SetEnvironmentVariable("STENOFOX_MOCK","stall");
        using(var c=new CancellationTokenSource()){
            c.CancelAfter(500);
            var watch=Stopwatch.StartNew();
            try{using(var worker=new InferenceClient(root,model,2,false,2,()=>c.IsCancellationRequested)){}throw new Exception("cancel accepted");}
            catch(OperationCanceledException){Check(watch.ElapsedMilliseconds<5000,"cancel stalled startup promptly");}
        }
        Directory.Delete(cuda,true);
        using(var pass=new Dictation(true,false,30,2,"en")){
            pass.StartWarm(root,model,false,0,()=>false);
            pass.Feed(pcm);pass.Commit("live preview");
            string warning;
            string result=pass.Render(new Vocabulary(""),model,()=>false,(i,n)=>{},out warning,false,root,0);
            Check(result.Length>0&&result!="live preview"&&warning=="","prewarmed final worker replaces live text");
        }
        using(var pass=new Dictation(true,false,30,2,"en")){
            pass.Feed(pcm);pass.Commit("keep this text");
            string warning;var result=pass.Render(new Vocabulary(""),model,()=>false,(i,n)=>{},out warning,false,root+"-missing",0);
            Check(result=="keep this text"&&warning!="","failed worker preserves live transcription");
        }
        Console.WriteLine("All worker tests passed.");
    }
}
