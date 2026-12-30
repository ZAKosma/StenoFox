using System;
using System.IO;
class TurnPipelineTest {
    static void Main(){
        using(var map=new VoiceMap(".")){
            var p=new Phrases{PauseSamples=8000};
            int n=0;int[] expected={1,2,1,2,1};
            p.Emit=(pcm,count)=>{
                var who=map.Identify(pcm,count);
                if(n>=expected.Length||who!=expected[n])throw new Exception("unexpected voice on turn "+(n+1));
                Console.WriteLine("Turn "+(++n)+" speaker "+who+" starts at "+p.StartSample/16000.0+"s");
            };
            for(int i=0;i<5;i++){
                var b=File.ReadAllBytes("/tmp/t"+i+".raw");
                for(int j=0;j<b.Length;j+=2560){
                    var data=new byte[2560];
                    Buffer.BlockCopy(b,j,data,0,Math.Min(data.Length,b.Length-j));
                    p.Add(data);
                }
                for(int k=0;k<10;k++)p.Add(new byte[2560]);
            }
            p.Flush();if(n!=5)throw new Exception("phrase count");
        }
    }
}
