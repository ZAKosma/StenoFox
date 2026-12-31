using System;
using System.IO;
class WhisperModelTest {
    static void Main(string[] args){
        var bytes=File.ReadAllBytes(Path.Combine(args[1],"it.raw"));
        var pcm=new float[Math.Max(17600,bytes.Length/2)];
        for(int i=0;i<bytes.Length/2;i++)pcm[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
        using(var t=new Translator(args[0],2)){
            string text=t.Run(pcm,"it",false);
            if(text.Trim()==""||t.Language!="it")throw new Exception("Missing Italian final pass.");
            Console.WriteLine("Whisper Base Italian refinement: "+text);
        }
    }
}
