using System;
using System.IO;
class EditingTest {
 static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("Editing regression "+line);}
 static void Main(){
    var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    var db=new Archive(root,b=>b,b=>b);
    try{
        var item=new Entry{Title="First",Source="Hola",English="Hello",Conversation=true};
        db.Save(item);
        var header=db.Load(true)[0];db.Open(header);
        header.Source="Adiós";header.Title="Second";db.SaveEdit(header);
        header.English="Goodbye";db.SaveEdit(header);
        var first=db.Original(header);Check(first.Id==header.Id);Check(first.Source=="Hola"&&first.Title=="First"&&first.English=="Hello");
        Check(db.Load().Count==1&&db.Load()[0].English=="Goodbye");
        db.SaveEdit(first);Check(db.Load()[0].Title=="First");
        db.Delete(first);Check(Directory.GetFiles(root).Length==0);
        Console.WriteLine("Archive compatibility, repeated saves, original retention, restore and deletion passed.");
    }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    int n;
    Check(Editing.ReplaceAll("AB ab aB","ab","$1",out n)=="$1 $1 $1"&&n==3);
    Check(Editing.ReplaceAll("abc","","x",out n)=="abc"&&n==0);
    Check(Editing.Clean(" A   B  \r\n\n \n C  ")=="A B\n\nC");
    Check(Editing.Words(" hello  \n你好  ")==2);
    Check(Editing.Export("T","abc","",false)=="T\r\n\r\nabc");
    Check(Editing.Export("T","ñ","東京",true)=="T\r\n\r\nEnglish\r\n東京\r\n\r\nOriginal\r\nñ");
    Console.WriteLine("Find/replace, spacing cleanup, counts and UTF-8 export content passed.");
 }
}
