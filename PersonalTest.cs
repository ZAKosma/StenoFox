using System;
using System.IO;
using System.Linq;
class PersonalTest {
    static void Check(bool ok){if(!ok)throw new Exception("Personal test failed");}
    static void Main(){
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try{
            var db=new Archive(dir,b=>b.Reverse().ToArray(),b=>b.Reverse().ToArray());
            var e=new Entry{Title="Ann",Source="Ann met Anna. ANN P. saw anne.",English="Ann's phone",Conversation=true};
            db.Save(e);
            var b1=db.Book();
            var c=new Card{Person=true,Name="Eve $1",Aliases="Ann; Ann P.; Anne",Email="example",Notes="text"};
            c.Links.Add(e.Id);b1.Cards.Add(c);
            b1.Cards.Add(new Card{Name="VoxKey",Aliases="vox key",Auto=true});
            db.WriteBook(b1);db.WriteBook(b1);
            var book=db.Book();c=book.Cards[0];
            Check(c.Links.Single()==e.Id&&c.Email=="example");
            var v=new Vocabulary(book.Rules());
            Check(v.Apply("Ann says vox key and voxkey.")=="Ann says VoxKey and VoxKey.");
            int n;
            var edit=c.Rewrite(db.ReadCopy(e.Id),out n);
            Check(n==5&&edit.Source=="Eve $1 met Anna. Eve $1 saw Eve $1."&&edit.English=="Eve $1's phone");
            db.SaveEdit(edit);Check(db.Original(edit).Source==e.Source&&db.ReadCopy(e.Id).Title==c.Name);
            c.Rewrite(edit,out n);Check(n==0);
            book.Cards.Add(new Card{Name="Conflict",Aliases="vox key",Auto=true});
            try{db.WriteBook(book);throw new Exception("Expected conflict");}catch(ArgumentException){}
            Check(db.Book().Cards.Count==2);
            int errors=0;File.WriteAllText(Path.Combine(dir,"broken.vkt"),"bad");
            Check(db.ScanSaved(()=>false,()=>errors++).Count()==1&&errors==1);
            Check(!db.ScanSaved(()=>true,()=>errors++).Any());
            var u=new Usage();u.Add("It’s fine it's fine");u.Add("IT'S fine");u.Add("");
            Check(u.Median()==3&&u.Total==6&&u.Pairs["it's fine"]==3&&u.Documents["it's fine"]==2&&u.Counts.Count==2);
            u.Add(string.Join(" ",Enumerable.Repeat("word",100)));Check(u.Long==1&&u.Median()==4);
            Console.WriteLine("Directory persistence, links, aliases, boundaries, rename, original, conflicts, cancellation and usage passed.");
        }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
