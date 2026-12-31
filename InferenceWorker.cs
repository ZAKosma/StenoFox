using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// Standalone x64 worker; never writes audio or transcript to a file or stdout.
static class InferenceWorker {
    [DllImport("ggml-cuda-whisper",CallingConvention=CallingConvention.Cdecl)]
    static extern int ggml_backend_cuda_get_device_count();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void Log(int level,IntPtr text,IntPtr user);
    [DllImport("whisper",CallingConvention=CallingConvention.Cdecl)]
    static extern void whisper_log_set(Log callback,IntPtr user);
    static string selected="";
    static readonly Log logger=(level,text,user)=>{
        try{
            string s=Marshal.PtrToStringAnsi(text)??"";
            // Pinned whisper.cpp emits "whisper_backend_init_gpu: using CUDA0 backend".
            int start=s.IndexOf("using CUDA",StringComparison.Ordinal);
            if(start>=0){int end=s.IndexOf(" backend",start,StringComparison.Ordinal);if(end>start)selected=s.Substring(start+6,end-start-6);}
        }catch{}
    };
    static int Main(string[] args){
        if(args.Length!=4)return 2;
        int parentId;if(!int.TryParse(args[2],out parentId))return 2;
        var watch=new Thread(()=>{
            try{using(var p=Process.GetProcessById(parentId))p.WaitForExit();}
            catch{}
            Environment.Exit(3);
        }){IsBackground=true};watch.Start();
        try{
            using(var readPipe=new AnonymousPipeClientStream(PipeDirection.In,args[0]))
            using(var writePipe=new AnonymousPipeClientStream(PipeDirection.Out,args[1])){
                using(var input=new BinaryReader(readPipe))
                using(var output=new BinaryWriter(writePipe)){
                    Translator whisper=null;Parakeet bird=null;
                    try{
                        if(input.ReadInt32()!=0x53465817)return 2;
                        string path=input.ReadString();int threads=input.ReadInt32();bool parakeet=input.ReadBoolean();
                        bool cuda=args[3]=="cuda";
                        string backend=parakeet?"Parakeet CPU":"Whisper CPU";
                        if(cuda){
                            if(parakeet||ggml_backend_cuda_get_device_count()<1)throw new IOException("No CUDA device detected.");
                            whisper_log_set(logger,IntPtr.Zero);
                        }
                        if(parakeet)bird=new Parakeet(path,threads);
                        else whisper=new Translator(path,threads);
                        if(cuda){
                            if(string.IsNullOrEmpty(selected))throw new IOException("CUDA backend not selected by Whisper.");
                            backend=selected;
                        }
                        output.Write((byte)1);output.Write(backend);output.Flush();
                        while(input.ReadByte()==1){
                            string language=input.ReadString();bool translate=input.ReadBoolean();int count=input.ReadInt32();string prompt=input.ReadString();
                            if(System.Text.Encoding.UTF8.GetByteCount(prompt)>240)throw new IOException("Context hint too large.");
                            if(count<1||count>480000)throw new IOException("Invalid sample count.");
                            byte[] bytes=input.ReadBytes(count*4);if(bytes.Length!=count*4)throw new EndOfStreamException();
                            float[] samples=new float[count];Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);Array.Clear(bytes,0,bytes.Length);
                            try{
                                if(parakeet&&translate)throw new IOException("Parakeet cannot translate.");
                                string text=parakeet?bird.Run(samples,count):whisper.Run(samples,language,translate,count,prompt);
                                output.Write((byte)1);output.Write(parakeet?language:whisper.Language??"auto");output.Write(text??"");output.Write(parakeet?-1f:whisper.Confidence);output.Flush();
                            }finally{Array.Clear(samples,0,samples.Length);}
                        }
                    }catch(EndOfStreamException){}
                    catch(Exception ex){try{output.Write((byte)0);output.Write(ex.Message);output.Flush();}catch{}return 1;}
                    finally{if(whisper!=null)whisper.Dispose();if(bird!=null)bird.Dispose();}
                }
            }
            return 0;
        }catch{return 1;}
    }
}
