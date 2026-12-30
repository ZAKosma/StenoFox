using System;
using System.IO;
using System.Linq;
class TrackTest {
    static void Check(bool x){if(!x)throw new Exception("Track test failed");}
    static void Main(){
        var a=new Phrases();var b=new Phrases();int n=0;
        a.Emit=(audio,len)=>{Check(audio[0]==.25f&&a.StartSample==0);n++;};
        b.Emit=(audio,len)=>{Check(audio[0]==-.25f&&b.StartSample==0);n++;};
        using(var q=new AudioPipe(128,2560)){
            var data=new byte[2560];
            for(int j=0;j<25;j++)for(int i=0;i<2;i++){
                for(int k=1;k<2560;k+=2)data[k]=(byte)(j>=16?0:i==0?32:224);
                Check(q.Write(data,data.Length,i));
            }
            q.Complete();q.DrainTracks((i,bytes)=>(i==0?a:b).Add(bytes));a.Flush();b.Flush();
        }
        Check(n==2);
        var voices=new Clusters();
        Check(voices.Assign(null,100)==0&&voices.Assign(new[]{1f,0},45)==0);
        Check(voices.Assign(new[]{1f,0},150)==1&&voices.Assign(new[]{0f,1},120)==2);
        Check(voices.Assign(new[]{1f,1},120)==0&&voices.Assign(new[]{2f,0},130)==1);
        voices.Clear();Check(voices.Assign(new[]{0f,1},150)==1);
        var first=TurnTags.Prefix(16000,1,"es")+"Hola Speaker 1";
        var other=TurnTags.Prefix(64000,2,"en")+"Hello";
        var last=TurnTags.Prefix(80000,1,"fr")+"Bonjour";
        var text=first+"\r\n"+other+"\r\n"+last;
        var next=TurnTags.Edit(text,"1","3","Ann · Woman",-1);
        Check(next.Contains("Speaker 3 · Ann · Woman | es")&&next.Contains("Speaker 3 · Ann · Woman | fr")&&next.Contains(other)&&next.Contains("Hola Speaker 1"));
        Check(TurnTags.Edit(next,"3","1","",-1)==text);
        Check(TurnTags.Edit(text,"1","2","",2).StartsWith(first)&&TurnTags.Edit(text,"1","2","",2).Contains("Speaker 2 | fr"));
        Check(TurnTags.Tag.IsMatch(TurnTags.Prefix(0,0,"es")+"Sí"));
        Console.WriteLine("Simultaneous channel isolation, phrase timestamps, uncertain speaker, session reset, label correction and whole-speaker rename passed.");
    }
}
