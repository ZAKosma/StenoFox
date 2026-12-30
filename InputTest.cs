using System;
class InputTest{
 static void Check(bool ok){if(!ok)throw new Exception();}
 static void Main(){
    Check(EditorPolicy.IsNotepad("Notepad")&&!EditorPolicy.IsNotepad("Notepad++"));
    Check(EditorPolicy.Supported("RichEditD2DPT")&&EditorPolicy.Supported("Edit")&&!EditorPolicy.Supported("Button"));
    string phrase="what the hell's going on";
    Check(EditorPolicy.Accepted(phrase,4,4+phrase.Length,4+phrase.Length)==phrase.Length);
    Check(EditorPolicy.Accepted(phrase,4,4,4)==0&&EditorPolicy.Accepted(phrase,4,5,5)==0);
    Check(EditorPolicy.Accepted("é\r\n你",20,23,23)==4);
    Console.WriteLine("Notepad routing, caret checks and multiline accounting passed");
    Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(Input))==40);
    var k=new Keystrokes("a\r\n\r\nb");
    Check(k.Count==8&&k.Events[2].key==13&&k.Events[3].flags==2&&k.Events[4].key==13);
    Check(k.Accepted(0)==0&&k.Accepted(4)==3&&k.Accepted(6)==5&&k.Accepted(8)==6);
    var s=new Session{Buffered=true};
    s.SetFinal("a\r\n\r\nb");
    s.Flush(false,t=>{throw new Exception();});
    s.Flush(true,t=>k.Accepted(4));Check(s.Held&&s.Pending=="\r\nb");
    var unicode=new Keystrokes("é你");Check(unicode.Events[2].scan=='你'&&unicode.Accepted(4)==2);
    Console.WriteLine("x64 INPUT layout, Enter pairs, CRLF offsets, held suffix and Unicode passed");
 }
}
