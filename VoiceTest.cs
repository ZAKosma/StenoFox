using System;
using System.IO;
class VoiceTest {
    static void Main(){
        int checkedSamples=0;var p=new VoiceSamples();var term=new Term{Text="Kosma Co"};p.Terms.Add(term);
        using(var d=new Decoder("model")){
            d.Level=n=>{};
            for(int i=0;i<11;i++){
                var bytes=File.ReadAllBytes("/tmp/sample"+i+".raw");
                var win=new VoiceWindow();
                d.Output=(s,f)=>{
                    if(!f)return;

                    var shape=Take.Extract(bytes,0,bytes.Length/2);
                    Console.Write(i+" "+s);
                    if(i<3)term.Takes.Add(new Take{Shape=shape,Heard=s});
                    else{
                        var result=win.Finish(p,s)??s;
                        if(result!=(i==3?"Kosma Co":s))throw new Exception("unexpected match");checkedSamples++;
                        Console.Write(" -> "+result+" d="+term.Score(shape).ToString("F3")+" cutoff="+term.Limit.ToString("F3"));
                    }
                    Console.WriteLine();
                };
                d.Begin();
                for(int j=0;j<bytes.Length;j+=1280){
                    var a=new byte[Math.Min(1280,bytes.Length-j)];Buffer.BlockCopy(bytes,j,a,0,a.Length);
                    win.Feed(a);d.Feed(a);
                }
                d.End(false);
                if(i==2)p=VoiceSamples.Decode(p.Encode());
            }
        }
        if(checkedSamples!=8||Take.Extract(new byte[64000],0,32000)!=null)throw new Exception();
        p.Enabled=false;if(p.Match("the company",term.Takes[0].Shape)!=null)throw new Exception();
        using(var pass=new Dictation(true,false)){
            pass.Feed(new byte[32000]);pass.Commit("Kosma Co",true);
            string warning;
            if(pass.Render(new Vocabulary(""),"missing",()=>false,(x,y)=>{},out warning)!="Kosma Co"||warning!="")throw new Exception();
        }
        Console.WriteLine("Reload, disabled profile, silence rejection and Whisper bypass passed.");
    }
}
