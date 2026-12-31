using System;
using System.IO;
using System.Linq;
class RecordingTest {
 static void Check(bool x,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!x)throw new Exception("Failure at "+line);}
 static void Main(){
    string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    try{
        var db=new Archive(root,raw=>raw.Reverse().ToArray(),raw=>raw.Reverse().ToArray());
        Check(Replay.Timestamp("One\r\n[00:01:12 | Speaker 2 | en] Hello",9)==72*32000);
        Check(Replay.Timestamp("[00:01:12 | Speaker 1] Hello",16)==-1);
        var e=new Entry{Title="test",Source="text"};db.Save(e);
        Check(!db.HasAudio(e));
        var data=new byte[102426];new Random(83).NextBytes(data);
        var t=db.Record(e,1);t.Add(0,data);t.Finish(false);
        Check(!db.HasAudio(e)&&Directory.GetFiles(root,"*.partial").Length==0);
        t=db.Record(e,1);
        for(int i=0;i<data.Length;i+=2560)t.Add(0,data.Skip(i).Take(2560).ToArray());
        t.Finish(true);Check(t.Error==null&&db.HasAudio(e));
        using(var replay=db.Play(e)){
            var dst=new byte[data.Length];int cursor=0,n;
            while((n=replay.Read(dst,cursor,Math.Min(1934,dst.Length-cursor)))>0)cursor+=n;
            Check(dst.SequenceEqual(data)&&cursor==data.Length);
            replay.Seek(31999);Check(replay.Read(dst,0,48)==48&&dst.Take(48).SequenceEqual(data.Skip(31998).Take(48)));
            replay.Seek(long.MaxValue);Check(replay.Read(dst,0,10)==0);
        }
        Console.WriteLine("PCM replay, seek across blocks, end of stream, partial tail and cancelled recording passed.");
        e.Source="edit";db.SaveEdit(e);db.Trash(e);
        var trash=db.Recovery().Single(f=>f.Kind=="Deleted");
        Check(!db.HasAudio(e)&&File.Exists(trash.Path+".vka"));
        var copy=db.Recover(trash);db.Purge(trash);Check(!File.Exists(trash.Path+".vka")&&db.HasAudio(copy));
        db.RemoveAudio(copy);Check(!db.HasAudio(copy)&&db.Load().Single().Source=="edit");
        t=db.Record(copy,2);
        byte[] a=Enumerable.Repeat((byte)2,64000).ToArray(),b=Enumerable.Repeat((byte)4,32100).ToArray();
        t.Add(1,b);t.Add(0,a);t.Finish(true);
        using(var replay=db.Play(copy)){
            var dst=new byte[64000];Check(replay.Read(dst,0,64000)==64000);
            Check(dst.Take(32100).All(x=>x==3)&&dst.Skip(32100).All(x=>x==1));
        }
        Console.WriteLine("Edited transcript, recovered audio, permanent audio removal and unequal dual-input mix passed.");
        db.Trash(copy);db.RecoveryDays=-1;db.Recovery();Check(!Directory.GetFiles(root,"*.vka",SearchOption.AllDirectories).Any());
        var broken=new Archive(root,x=>{throw new IOException("disk unavailable");},x=>x);
        t=broken.Record(e,1);t.Add(0,data);t.Finish(true);
        Check(t.Error!=null&&!broken.HasAudio(e)&&Directory.GetFiles(root,"*.partial").Length==0);
        Console.WriteLine("Recovery expiry and cleanup after write failure passed.");
    }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
