using System;
using System.IO;
class Smoke {
 static void Main(string[] args) {
    var v=new Vocabulary("one = 1\none two = 12\ncos ma = Kosma");
    if(v.Apply("ONE two one someone cos ma")!="12 1 someone Kosma")throw new Exception();
    var wav=File.ReadAllBytes(args[1]);int i=System.Text.Encoding.ASCII.GetString(wav).IndexOf("data")+8;
    using(var d=new Decoder(args[0])){
      foreach(int frame in new[]{40,80}){
        int partials=0;string full="";
        d.Output=(s,final)=>{if(final)full+=" "+s;else if(s!="")partials++;};
        int peak=0;d.Level=n=>peak=Math.Max(peak,n);d.Pause=450;d.Begin();
        for(int p=i;p<wav.Length;p+=frame*32){
          byte[] chunk=new byte[Math.Min(frame*32,wav.Length-p)];
          Array.Copy(wav,p,chunk,0,chunk.Length);d.Feed(chunk);
        }
        d.End(false);
        Console.WriteLine(frame+"ms, "+partials+" previews:"+full);
        if(peak==0 || partials==0 || !full.Contains("one zero zero zero one") || !full.Contains("zero one eight"))throw new Exception();
        d.Begin(); d.Output=(s,final)=>{if(final)throw new Exception("Cancelled output");};
        d.Feed(new byte[frame*32]);d.End(true);
      }
    }
 }
}
