using System;using System.IO;using System.Diagnostics;
class NeuralTest {
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);Console.WriteLine("PASS "+why);}
 static void Main(string[] a){
  var raw=File.ReadAllBytes(a[1]);var silence=new byte[1280];
  using(var n=new NeuralSpeech(a[0],true,1)){
   Check(n.Active,"native Silero loaded");
   bool quiet=true;for(int i=0;i<25;i++)quiet&=n.Observe(silence,0,silence.Length)==false;Check(quiet,"25 silent frames");
   int voiced=0;var sw=Stopwatch.StartNew();
   for(int p=0;p<raw.Length;p+=1280)if(n.Observe(raw,p,Math.Min(1280,raw.Length-p))==true)voiced++;
   Check(voiced>10,"speech detected "+voiced+" frames in "+sw.ElapsedMilliseconds+"ms");
   for(int i=0;i<30;i++)n.Observe(silence,0,silence.Length);
   Check(n.Observe(silence,0,silence.Length)==false,"returns to silence");
  }
  using(var n=new NeuralSpeech("missing",true,1))Check(n.Observe(silence,0,silence.Length)==null,"missing model fallback");
  using(var n=new NeuralSpeech(a[0],false,1))Check(n.Observe(silence,0,silence.Length)==null,"disabled fallback");
  var gate=new SpeechGate();gate.Observe(3000,40,260,true,false);Check(gate.QuietMs==40,"neural quiet overrides noise");gate.Observe(50,40,260,true,true);Check(gate.QuietMs==0,"neural voice overrides quiet energy");
  for(int j=0;j<20;j++){using(var n=new NeuralSpeech(a[0],true,1)){n.Observe(raw,0,1280);}}
  Console.WriteLine("PASS 20 load/release cycles");
  if(a.Length>2){
   var sw=Stopwatch.StartNew();using(var p=new Parakeet(a[2],2)){
    Console.WriteLine("Parakeet loaded in "+sw.ElapsedMilliseconds+" ms");
    for(int j=1;j<a.Length;j++){if(j==2)continue;
     var b=File.ReadAllBytes(a[j]);var samples=new float[b.Length/2];for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(b,i*2)/32768f;
     sw.Restart();string result=p.Run(samples,samples.Length);Check(result.Length>0,"Parakeet "+Path.GetFileName(a[j])+": "+result+" ("+sw.ElapsedMilliseconds+" ms)");
    }
   }
  }
 }
}
