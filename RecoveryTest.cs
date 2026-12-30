using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
class RecoveryTest {
    static void Check(bool value,[System.Runtime.CompilerServices.CallerLineNumber]int n=0){if(!value)throw new Exception("Failure at line "+n);}
    static Archive Db(string dir){return new Archive(dir,x=>x,x=>x);}
    static void Main(string[] args){
        if(args.Length>0){
            var db=Db(args[0]);
            db.Checkpoint(new Entry{Id="demo",Title="partial",Source="before"},"Interrupted");
            db.Checkpoint(new Entry{Id="demo",Title="partial",Source="latest partial"},"Interrupted");
            Process.GetCurrentProcess().Kill();
            return;
        }
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        try{
            var child=Process.Start(Environment.ProcessPath,"\""+typeof(RecoveryTest).Assembly.Location+"\" \""+root+"\"");
            child.WaitForExit();Check(child.ExitCode!=0);
            var db=Db(root);
            var file=db.Recovery().Single();
            var copy=db.Recover(file);
            Check(copy.Source=="latest partial"&&copy.Id!="demo"&&db.Load().Count==1);
            db.CancelPoint("demo");Check(db.Recovery().Single().Kind=="Cancelled");
            db.Purge(db.Recovery().Single());
            Console.WriteLine("Forced process kill after two checkpoints, restart, recovery and cancellation passed.");
            db.Checkpoint(copy,"Draft");db=Db(root);Check(db.Preview(db.Recovery().Single()).Source==copy.Source);
            db.ClearPoint(copy.Id,"Draft");Check(db.Recovery().Count==0);
            for(int i=0;i<9;i++){
                copy.Source="revision "+i;db.SaveEdit(copy);
            }
            Check(db.Original(copy).Source=="latest partial");
            var list=db.Recovery();Check(list.Count==5&&db.Preview(list[0]).Source=="revision 7");
            db.Trash(copy);Check(db.Load().Count==0);
            db=Db(root);
            var restored=db.Recover(db.Recovery().Single(f=>f.Kind=="Deleted"));
            Check(restored.Source=="revision 8"&&restored.Id!=copy.Id);
            var earlier=db.Recover(db.Recovery().Single(f=>f.Kind=="Original"));
            Check(earlier.Source=="latest partial"&&db.Load().Count==2);
            Console.WriteLine("Draft reopen, last five edits, soft delete, original and latest restore as distinct copies passed.");
            string path=Path.Combine(root,restored.Id+".vkt");
            File.Copy(path,path+".new");File.WriteAllBytes(path,new byte[]{1,2});
            db=Db(root);var staged=db.Recovery().Single(f=>f.Kind=="Interrupted save");
            Check(db.Recover(staged).Source=="revision 8");db.Purge(staged);
            File.WriteAllBytes(path+".new",new byte[]{0});
            Check(db.Recovery().Count>0&&db.Unreadable==1);
            var old=new Entry{Source="old"};db.Checkpoint(old,"Draft");
            File.SetLastWriteTimeUtc(db.Recovery().Single(f=>f.Kind=="Draft").Path,DateTime.UtcNow.AddDays(-31));
            Check(!db.Recovery().Any(f=>f.Kind=="Draft"));
            Console.WriteLine("Damaged primary, valid staged save, malformed staging isolation and expiration passed.");
            var buffer=new SafetyText();
            buffer.Update("first",true,false);buffer.Update("wor",false,false);buffer.Update("word",false,false);
            Check(buffer.Value=="first word");
            buffer.Update("word",true,false);buffer.Update("",true,true);Check(buffer.Value=="first");
            buffer.Update("\r\n",true,false);buffer.Update("two",true,false);Check(buffer.Value=="first\r\ntwo");
            Console.WriteLine("Live hypothesis revisions, scratch and paragraph checks passed.");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
