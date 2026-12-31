using System;
using System.IO;
using System.Collections.Generic;
class CallNativeTest {
    static void Main(string[] args){
        // Simulated 48 kHz float stereo Windows endpoint with real synthetic speech fixture.
        byte[] pcm=File.ReadAllBytes(args[2]);var converted=new List<byte>();
        var resampler=new CallResampler(48000,2,32,true);var frame=new byte[24];
        Action<byte[],int> collect=(b,n)=>{for(int i=0;i<n;i++)converted.Add(b[i]);};
        for(int i=0;i<pcm.Length;i+=2){
            float x=BitConverter.ToInt16(pcm,i)/32768f;
            byte[] sample=BitConverter.GetBytes(x);
            for(int j=0;j<6;j++)Buffer.BlockCopy(sample,0,frame,j*4,4);
            resampler.Push(frame,24,collect);
        }
        if(converted.Count!=pcm.Length)throw new Exception("Conversion changed duration.");
        var bytes=converted.ToArray();var speech=new float[bytes.Length/2];
        for(int i=0;i<speech.Length;i++)speech[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
        using(var engine=new InferenceClient(args[0],args[1],2,false,0,()=>false)){
            string original=engine.Run(speech,"auto",false,speech.Length);
            string language=ConversationDecode.Language("auto",engine.Language);
            Exception error;
            string english=ConversationDecode.English(original,language,_=>{throw new Exception("English should skip translation");},out error);
            if(language!="en"||!original.ToLowerInvariant().Contains("meeting")||english!=original||error!=null)throw new Exception("Unexpected "+language+": "+original);
            Console.WriteLine("PASS simulated system audio → native Whisper auto language → English single pass: "+original);
        }
    }
}
