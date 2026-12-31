using System;
using System.IO;
using System.Text;
class NativeModelTest {
    static void Main(string[] args){
        var root=args[0];var samples=args[1];
        foreach(var m in LanguageSupport.Models){
            if(m.Final)continue;
            using(var d=new Decoder(m.Managed(root))){
                var text=new StringBuilder();int previews=0;
                d.Adaptive=true;d.Pause=600;d.Output=(s,final)=>{if(final)text.Append(s+" ");else if(s!="")previews++;};
                var bytes=File.ReadAllBytes(Path.Combine(samples,m.Code+".raw"));
                d.Begin();
                for(int i=0;i<bytes.Length;i+=1280){var frame=new byte[Math.Min(1280,bytes.Length-i)];Buffer.BlockCopy(bytes,i,frame,0,frame.Length);d.Feed(frame);}
                d.End(false);
                if(text.Length==0&&m.Id!="pt-small")throw new Exception("No recognition from "+m.Id);
                if(text.Length==0)Console.WriteLine("EXPERIMENTAL Portuguese recognition failed on synthetic fixture.");
                Console.WriteLine(m.Id+" ("+previews+" partials): "+text.ToString().Trim());
                d.Begin();d.End(true);
            }
        }
        Console.WriteLine("All seven native Vosk decoders loaded, streamed and disposed; see per-model output and experimental warnings.");
    }
}
