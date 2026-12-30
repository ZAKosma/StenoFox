using System;
using System.IO;
using System.Linq;
class PreferencesTest {
    static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("Failed line "+line);}
    static void Main(){
        var old=new Options();
        old.ReadValue("Key","Ctrl + Alt + K");old.ReadValue("KeepDictation","False");old.ReadValue("Rules","cos ma = Kosma");
        old.ReadValue("TextSize","19");old.ReadValue("Spoken","es");old.Normalize();
        var o=old.Copy();
        Check(o.Key=="Ctrl + Alt + K"&&!o.KeepDictation&&o.TextSize==19&&o.Spoken=="es"&&o.Rules==old.Rules);
        Check(o.Threads==0&&o.SpeakerLimit==8&&o.EditCopies==5&&o.RecoveryDays==30&&o.TurnPause==500&&o.TurnLength==7);
        o.ReadValue("Key","F9999999999999");o.ReadValue("TurnPause","-20");o.ReadValue("Threads","99999");o.ReadValue("Alpha","1000");o.ReadValue("RecoveryDays","0");o.ReadValue("RefineSeconds","null");
        o.Normalize();
        Check(o.Code==119&&o.TurnPause==500&&o.Threads==0&&o.Alpha==100&&o.RecoveryDays==30&&o.RefineSeconds==120);
        Check(Interaction.Mods("Ctrl + Shift + D")==6&&Interaction.Code("F24")==135);
        Check(Options.Codes.Length==Options.Languages.Length);
        o.Key="F16";o.SpeakerLimit=3;o.RefineSeconds=300;o.AlwaysOnTop=false;o.TurnLength=15;o.Threads=6;o.CacheSeconds=0;o.EditCopies=3;o.RecoveryDays=7;
        var copy=new Options();
        var fields=typeof(Options).GetFields().Where(f=>!f.IsStatic).ToList();
        foreach(var f in fields)copy.ReadValue(f.Name,f.GetValue(o).ToString());
        copy.Normalize();foreach(var f in fields)Check(object.Equals(f.GetValue(o),f.GetValue(copy)));
        Console.WriteLine(fields.Count+" preferences round-tripped. Legacy values, invalid inputs, new shortcuts and session copy passed.");
        var c=new Clusters{Limit=2};
        Check(c.Assign(new float[]{1,0,0},180)==1&&c.Assign(new float[]{0,1,0},180)==2&&c.Assign(new float[]{0,0,1},180)==0);
        c.Clear();c.Style=0;c.Assign(new float[]{1,0},180);Check(c.Assign(new float[]{.6f,.8f},180)==1);
        c.Clear();c.Style=2;c.Assign(new float[]{1,0},180);Check(c.Assign(new float[]{.6f,.8f},180)==2);
        var p=new Phrases(4,1280,0,160);int hits=0;
        p.Emit=(audio,count)=>{Check(count<=64000);hits++;};
        var frame=new byte[2560];for(int i=1;i<frame.Length;i+=2)frame[i]=1;
        p.Add(frame);p.Add(frame);
        for(int i=0;i<15;i++)p.Add(new byte[2560]);Check(hits==0);p.Add(new byte[2560]);Check(hits==1);
        for(int i=0;i<50;i++)p.Add(frame);Check(hits==2);
        var high=new Phrases(7,500,3,160);high.Emit=p.Emit;high.Add(frame);high.Add(frame);high.Flush();Check(hits==2);
        Console.WriteLine("Voice limits, grouping, separation, sensitivity, short replies, extended pause and maximum turn length passed.");
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try{
            var db=new Archive(dir,x=>x,x=>x){EditCopies=3,RecoveryDays=7};
            var e=new Entry{Source="original"};db.Save(e);
            for(int i=0;i<6;i++){e.Source="edit "+i;db.SaveEdit(e);}
            Check(db.Recovery().Count==3);db.Checkpoint(e,"Draft");
            File.SetLastWriteTimeUtc(db.Recovery().Single(x=>x.Kind=="Draft").Path,DateTime.UtcNow.AddDays(-8));
            Check(db.Recovery().Count==3&&db.Original(e).Source=="original"&&db.Load().Single().Source=="edit 5");
            Console.WriteLine("Custom backup count and expiry passed. Library entry and original preserved.");
        }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
