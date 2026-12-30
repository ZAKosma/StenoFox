using System;
using System.IO;
class TranslationTest {
 static void Main(string[] args){
    using(var tr=new Translator(args[0])){
        var q=new Phrases();int n=0;
        q.Emit=(pcm,count)=>{
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var en=tr.Run(pcm,args[2],true,count);
            string lang=tr.Language;
            Console.WriteLine(lang+" / "+timer.ElapsedMilliseconds+" ms / "+en);
            Console.WriteLine(tr.Run(pcm,lang,false,count));
            if(en!="")n++;
        };
        q.Add(new byte[32000]);q.Flush();if(n!=0)throw new Exception();
        var b=File.ReadAllBytes(args[1]);
        for(int i=0;i+1280<=b.Length;i+=1280){
            byte[] part=new byte[1280];Buffer.BlockCopy(b,i,part,0,1280);q.Add(part);
        }
        q.Flush();if(n==0)throw new Exception();
    }
 }
}
