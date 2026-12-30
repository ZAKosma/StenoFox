using System;
using System.IO;
using System.Threading.Tasks;
class PipelineTest {
    static void Require(bool value){if(!value)throw new Exception("Check failed");}
    static void Main(){
        var data=new byte[2560];
        int frames=0;
        for(int i=0;i<1000;i++){
            var pipe=new AudioPipe(4,data.Length);
            for(int j=0;j<4;j++)Require(pipe.Write(data,data.Length));
            Require(!pipe.Write(data,data.Length));
            pipe.Complete();pipe.Drain(b=>frames++);
            pipe.Dispose();pipe.Complete();pipe.Dispose();Require(pipe.Write(data,data.Length));
        }
        Require(frames==4000);
        using(var q=new AudioPipe(12,2560)){
            int received=0;
            var worker=Task.Run(()=>q.Drain(b=>{Require(b[0]==(byte)received);received++;}));
            for(int i=0;i<45000;i++){
                data[0]=(byte)i;
                while(!q.Write(data,data.Length))System.Threading.Thread.Yield();
            }
            q.Complete();worker.Wait();Require(received==45000);
        }
        Console.WriteLine("1000 overflow/dispose cycles and 45000 ordered audio frames passed.");
        var folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        try{
            var db=new Archive(folder,x=>x,x=>x);
            string body=new string('z',32768);
            for(int i=0;i<1000;i++)db.Save(new Entry{Title="Transcript "+i,Source=body+i,English="translated"});
            long before=GC.GetTotalMemory(true);
            var headers=db.Load(true);
            Require(headers.Count==1000);
            Console.WriteLine("1000 headers, approx retained managed delta: "+(GC.GetTotalMemory(true)-before)/1024+" KiB.");
            int count=0;
            foreach(var e in headers){
                Require(e.Header&&!e.HasText);
                if(db.Search(e,"z971"))count++;
            }
            Require(count==1);
            var row=headers[0];db.Open(row);Require(row.HasText);row.Source="Edited";db.Save(row);row.Unload();
            db.Open(row);Require(row.Source=="Edited");
            var longEntry=new Entry();
            for(int i=0;i<50000;i++)longEntry.Append("word",false);
            Require(longEntry.Source.Length==249999);
            Console.WriteLine("Archive search, reopen and 50000 phrase appends passed.");
        }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
}
