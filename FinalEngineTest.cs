using System;using System.IO;
class FinalEngineTest {
 static void Main(string[] a){
  string warning;
  using(var d=new Dictation(true,true,30,2,"it")){
   d.Feed(File.ReadAllBytes(a[0]));d.Commit("buongiorno vorrei un caffè per favore");
   d.Commit("a capo");d.Commit("custom name",true);
   string text=d.Render(new Vocabulary("custom name = StenoFox"),a[1],()=>false,(i,n)=>{},out warning,true);
   Console.WriteLine(text);if(warning!=""||!text.Contains("caff")||!text.EndsWith("\r\nStenoFox"))throw new Exception("final integration "+warning);
  }
  using(var d=new Dictation(true,false)){
   d.Feed(new byte[32000]);d.Commit("keep this text");
   string text=d.Render(new Vocabulary(""),"missing",()=>false,(i,n)=>{},out warning,true);
   if(text!="keep this text"||warning=="")throw new Exception("fallback");Console.WriteLine("PASS missing engine preserves live text");
  }
 }
}
