using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
static class WorkerMock {
    static void Main(string[] args){
        string mode=Environment.GetEnvironmentVariable("STENOFOX_MOCK");
        if(mode=="crash-load")Environment.Exit(7);
        if(mode=="stall"){Thread.Sleep(60000);return;}
        using(var rp=new AnonymousPipeClientStream(PipeDirection.In,args[0]))
        using(var wp=new AnonymousPipeClientStream(PipeDirection.Out,args[1])){
            using(var r=new BinaryReader(rp))using(var w=new BinaryWriter(wp)){
                r.ReadInt32();r.ReadString();r.ReadInt32();r.ReadBoolean();
                w.Write((byte)1);w.Write("CUDA0");w.Flush();
                r.ReadByte();Environment.Exit(9);
            }
        }
    }
}
