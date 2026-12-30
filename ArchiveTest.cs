using System;
using System.IO;
class ArchiveTest {
 static void Main(){
    string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    var store=new Archive(path,x=>x,x=>x);
    var e=new Entry{Language="es",Conversation=true};
    e.Append("Hola",false);e.Append("Hello",true);e.Append("¡Buenos días!",false);
    store.Save(e);
    e=store.Load()[0];
    if(!e.Match("HELLO")||!e.Match("días")||!e.Conversation)throw new Exception();
    e.Title="Edited";e.Source="日本語";store.Save(e);
    var list=store.Load();
    if(list.Count!=1||list[0].Source!="日本語"||!list[0].Match("edited"))throw new Exception();
    File.WriteAllText(Path.Combine(path,"bad.vkt"),"");
    if(store.Load().Count!=1||store.Errors!=1)throw new Exception();
    store.Delete(e);if(store.Load().Count!=0)throw new Exception();
    Directory.Delete(path,true);Console.WriteLine("Archive search, Unicode, edits, bad record isolation and deletion passed (test serializer without DPAPI).");
 }
}
