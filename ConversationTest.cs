using System;
using System.IO;
class ConversationTest {
 static void Main(){
    using(var map=new VoiceMap("."))
    using(var tr=new Translator("small-q5.bin")){
        for(int i=0;i<5;i++){
            var b=File.ReadAllBytes("/tmp/t"+i+".raw");
            var audio=new float[b.Length/2];
            for(int j=0;j<audio.Length;j++)audio[j]=BitConverter.ToInt16(b,2*j)/32768f;
            int id=map.Identify(audio,audio.Length);
            Console.WriteLine("clip "+i+" / "+id+" / "+map.Voices.LastSimilarity);
            if(id!=new[]{1,2,1,2,1}[i])throw new Exception("unexpected id");
            var en=tr.Run(audio,"auto",true);var from=tr.Language;
            if(from!=new[]{"en","es","en","es","fr"}[i])throw new Exception("language");
            Console.WriteLine(from+" / "+en+" / "+(from=="en"?en:tr.Run(audio,from,false)));
        }
    }
 }
}
