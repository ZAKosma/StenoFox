using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;

// A session owns one child and two private anonymous inherited pipes.
// Audio and text never touch temporary files. All waits have deadlines.
sealed class InferenceClient : IDisposable {
    public const string Exe="StenoFox.Inference.exe";
    public const int MaxSamples=30*16000;
    readonly string root,model;
    readonly int threads,backend;
    readonly bool parakeet;
    readonly Func<bool> cancelled;
    Process child;
    AnonymousPipeServerStream inbound,outbound;
    BinaryReader reader;
    BinaryWriter writer;
    public string Backend{get;private set;}
    public string Language{get;private set;}
    public float Confidence{get;private set;}
    public string Fallback{get;private set;}
    public long LoadMs{get;private set;}
    public long WorkingMiB{get;private set;}
    public long LastDecodeMs{get;private set;}
    internal int WorkerPid{get{return child==null?-1:child.Id;}}
    public InferenceClient(string folder,string path,int workers,bool bird,int preference,Func<bool> stop){
        root=folder;model=path;threads=workers;parakeet=bird;backend=preference;cancelled=stop??(()=>false);
        Fallback="";Language="auto";
        try{
            if(!parakeet&&backend!=0){
                if(CudaPackPresent(root)){
                    try{Start(true);return;}
                    catch(OperationCanceledException){throw;}
                    catch(Exception){CloseChild();Fallback="CUDA unavailable; using CPU.";}
                }else if(backend==2)Fallback="CUDA runtime not installed; using CPU.";
            }
            Start(false);
        }catch{CloseChild();throw;}
    }
    public static bool CudaPackPresent(string root){
        string folder=Path.Combine(root,"cuda");
        return File.Exists(Path.Combine(folder,Exe))&&File.Exists(Path.Combine(folder,"ggml-cuda-whisper.dll"));
    }
    T Await<T>(Task<T> task,int seconds){
        var watch=Stopwatch.StartNew();
        try{
            while(!task.IsCompleted){
                if(cancelled())throw new OperationCanceledException();
                if(watch.Elapsed.TotalSeconds>=seconds)throw new TimeoutException("Inference worker timed out.");
                if(child!=null&&child.HasExited)throw new IOException("Inference worker exited.");
                Thread.Sleep(25);
            }
            return task.GetAwaiter().GetResult();
        }catch{
            // Dispose the stream and child at the caller, observe any late task fault.
            task.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            throw;
        }
    }
    void Start(bool cuda){
        if(cancelled())throw new OperationCanceledException();
        string folder=cuda?Path.Combine(root,"cuda"):root;
        string exe=Path.Combine(folder,Exe);
        if(!File.Exists(exe))throw new FileNotFoundException("Inference worker missing.",exe);
        outbound=new AnonymousPipeServerStream(PipeDirection.Out,HandleInheritability.Inheritable);
        inbound=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
        int parentId;using(var parent=Process.GetCurrentProcess())parentId=parent.Id;
        string args=outbound.GetClientHandleAsString()+" "+inbound.GetClientHandleAsString()+" "+parentId+" "+(cuda?"cuda":"cpu");
        var info=new ProcessStartInfo(exe,args){
            WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
        };
        child=Process.Start(info);
        if(child==null)throw new IOException("Cannot start inference worker.");
        // Prewarm must not compete aggressively with foreground live recognition.
        try{child.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
        outbound.DisposeLocalCopyOfClientHandle();inbound.DisposeLocalCopyOfClientHandle();
        reader=new BinaryReader(inbound);writer=new BinaryWriter(outbound);
        var wr=writer;var rd=reader;
        var watch=Stopwatch.StartNew();
        string actual=Await(Task.Run(()=>{
            wr.Write(0x53465817);wr.Write(model);wr.Write(threads);wr.Write(parakeet);wr.Flush();
            if(rd.ReadByte()!=1)throw new IOException(rd.ReadString());
            return rd.ReadString();
        }),90);
        if(cuda&&!actual.StartsWith("CUDA",StringComparison.Ordinal))throw new IOException("Whisper did not select CUDA.");
        Backend=actual;LoadMs=watch.ElapsedMilliseconds;Measure();
    }
    public string Run(float[] samples,string source,bool english,int count,string prompt=""){
        if(count<1||count>MaxSamples||count>samples.Length)throw new ArgumentOutOfRangeException("count");
        if(cancelled()){CloseChild();throw new OperationCanceledException();}
        try{return Exchange(samples,source,english,count,prompt);}
        catch(OperationCanceledException){CloseChild();throw;}
        catch{
            bool retry=Backend!=null&&Backend.StartsWith("CUDA",StringComparison.Ordinal);
            CloseChild();
            if(!retry)throw;
            Fallback="CUDA failed during decoding; retried on CPU.";
            try{Start(false);return Exchange(samples,source,english,count,prompt);}
            catch{CloseChild();throw;}
        }
    }
    string Exchange(float[] samples,string source,bool english,int count,string prompt=""){
        var wr=writer;var rd=reader;
        if(wr==null||rd==null)throw new ObjectDisposedException("InferenceClient");
        var watch=Stopwatch.StartNew();
        var result=Await(Task.Run(()=>{
            wr.Write((byte)1);wr.Write(source??"auto");wr.Write(english);wr.Write(count);wr.Write(prompt??"");
            // Bounded transfer (under 2 MiB); no per-sample syscall.
            var bytes=new byte[count*4];Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);
            try{wr.Write(bytes);wr.Flush();}finally{Array.Clear(bytes,0,bytes.Length);}
            if(rd.ReadByte()!=1)throw new IOException(rd.ReadString());
            var lang=rd.ReadString();var text=rd.ReadString();var score=rd.ReadSingle();
            return Tuple.Create(lang,text,score);
        }),120);
        LastDecodeMs=watch.ElapsedMilliseconds;Language=result.Item1;Confidence=result.Item3;Measure();return result.Item2;
    }
    void Measure(){try{child.Refresh();WorkingMiB=child.PeakWorkingSet64/(1024*1024);}catch{}}
    void CloseChild(){
        // Kill only this owned child. This also releases native memory even if a
        // backend is hung in unmanaged code. Shutdown is bounded.
        var p=child;child=null;
        if(p!=null){try{if(!p.HasExited){p.Kill();p.WaitForExit(2000);}}catch{}finally{p.Dispose();}}
        if(inbound!=null){try{inbound.Dispose();}catch{}inbound=null;}
        if(outbound!=null){try{outbound.Dispose();}catch{}outbound=null;}
        if(reader!=null){try{reader.Dispose();}catch{}reader=null;}
        if(writer!=null){try{writer.Dispose();}catch{}writer=null;}
    }
    public void Dispose(){
        // Graceful stop when idle; on cancellation/fault CloseChild terminates
        // the owned process instead of waiting on a native decoder.
        if(child!=null&&writer!=null&&!cancelled()){
            try{
                var wr=writer;var p=child;
                var stop=Task.Run(()=>{wr.Write((byte)0);wr.Flush();return true;});
                if(stop.Wait(250)){if(!p.HasExited)p.WaitForExit(750);}
                else stop.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            }catch{}
        }
        CloseChild();
    }
}
