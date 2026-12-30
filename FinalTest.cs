using System;
using System.IO;
class FinalTest {
    static void Main(string[] args){
        var words=new Vocabulary("cos ma = Kosma");
        string warning;
        using(var d=new Dictation(false,true)){
            foreach(string s in new[]{"cos ma","new line","second","scratch that","third","new paragraph","fourth"})d.Commit(s);
            if(d.Render(words,"",()=>false,(a,b)=>{},out warning)!="Kosma\r\nthird\r\n\r\nfourth")throw new Exception();
            Console.WriteLine("Command sequence and vocabulary passed");
        }
        using(var d=new Dictation(true,false)){
            d.Feed(new byte[32000]);d.Commit("scratch that");
            if(d.Render(words,"missing.bin",()=>false,(a,b)=>{},out warning)!="scratch that"||warning=="")throw new Exception();
            if(d.Render(words,"",()=>true,(a,b)=>{},out warning)!="")throw new Exception();
            Console.WriteLine("Fallback, literal mode and cancellation passed");
        }
        using(var d=new Dictation(true,true))
        using(var decoder=new Decoder("model")){
            var bytes=File.ReadAllBytes(args[0]);
            int pos=System.Text.Encoding.ASCII.GetString(bytes).IndexOf("data")+8;
            decoder.Output=(text,final)=>{if(final)Console.WriteLine("Live: "+d.Commit(text));};
            decoder.Level=n=>{};
            decoder.Begin();
            for(;pos<bytes.Length;pos+=1280){
                byte[] pcm=new byte[Math.Min(1280,bytes.Length-pos)];Buffer.BlockCopy(bytes,pos,pcm,0,pcm.Length);
                d.Feed(pcm);decoder.Feed(pcm);
            }
            decoder.End(false);
            string result=d.Render(words,"small-q5.bin",()=>false,(a,b)=>{},out warning);
            Console.WriteLine("Final: "+result);
            if(result==""||warning!="")throw new Exception(warning);
        }
    }
}
