using System;
class Tests {
 static void Check(bool ok) { if(!ok) throw new Exception("Failed"); }
 static void Main() {
   Check(Interaction.Code("F8")==119 && Interaction.Mods("F8")==0);
   Check(Interaction.Code("F10")==121 && Interaction.Code("Ctrl + Space")==32);
   Check(Interaction.Mods("Alt + Q")==1 && Interaction.Mods("Ctrl + Space")==2);
   Check(Interaction.Mods("Ctrl + Alt + H")==3 && Interaction.Code("Ctrl + Alt + H")==72);
   foreach(string key in Interaction.Keys)Check(Interaction.Code(key)>0);
   Check(Interaction.ReleaseStops(true,false));
   Check(!Interaction.ReleaseStops(true,true) && !Interaction.ReleaseStops(false,false));
   Check(Interaction.Clamp(1500,0,1600,426)==1174);
   Check(Interaction.Clamp(-2000,-1920,0,426)==-1920);
   Check(Interaction.Clamp(400,0,1600,426)==400);
   Console.WriteLine("Shortcut, hold/click and monitor boundary checks passed");
   var s = new Session();
   s.Add("hello"); s.Flush(false,t=>t.Length);
   s.Add("world"); Check(s.Pending==" world");
   s.Flush(false,t=>0); Check(s.Held);
   s.Add("again"); s.Flush(true,t=>{throw new Exception();});
   Check(s.Pending==" world again");
   s = new Session{ Buffered=true };
   s.Add("first"); s.Add(", second");
   s.Flush(false,t=>t.Length); Check(s.Pending=="first, second");
   s.Flush(true,t=>7); Check(s.Held && s.Pending=="second");
   Console.WriteLine("Session checks passed");
 }
}
