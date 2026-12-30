using System;
class TranscriptTest {
    static void Check(bool ok){if(!ok)throw new Exception("Preview regression");}
    static void Main(){
        var t=new Transcript();
        Func<string,bool> fit=s=>s.Length<=12;
        t.Update("I said",true,false,fit);
        t.Update("some",false,false,fit);
        t.Update("something",false,false,fit);
        t.Update("hello",true,false,fit);
        Check(t.Lines.Count==1&&t.Lines[0]=="I said hello"&&t.Words==3);
        t.Update("\r\n\r\n",true,false,fit);
        t.Update("next",true,false,fit);
        Check(t.Lines.Count==3&&t.Lines[2]=="next");
        t.Update("",true,true,fit);t.Update("",true,true,fit);
        Check(t.Lines.Count==1&&t.Words==3);
        for(int i=0;i<10000;i++)t.Update("phrase "+i,true,false,fit);
        t.Position(8);Check(t.First==t.Lines.Count-8&&t.Lines[0]=="I said hello");
        t.Scroll(-100,8);int at=t.First;
        t.Update("another very long phrase",true,false,fit);t.Position(8);
        Check(t.First==at&&!t.Follow);
        t.Follow=true;t.Position(8);Check(t.First==t.Lines.Count-8);
        t.Update("abcdefghijklmnopqrs",true,false,fit);
        foreach(string line in t.Lines)Check(line.Length<=12);
        Console.WriteLine("10000 phrases, partial corrections, line wrapping, breaks, scratch, scroll lock and live follow passed.");
    }
}
