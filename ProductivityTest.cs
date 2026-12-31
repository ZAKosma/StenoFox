using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Net;
using System.Threading.Tasks;
using System.Text;

class ProductivityTest {
    static int passed;
    static void Check(bool x,string name){if(!x)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
    static void Main(){
        var root=Path.Combine(Path.GetTempPath(),"steno-productivity-"+Guid.NewGuid().ToString("N"));
        try{
            var db=new Archive(root,b=>b.Reverse().ToArray(),b=>b.Reverse().ToArray());
            var p=new ProductivityBook();
            p.Profiles.Add(new AppProfile{App="notepad.exe",Output=1,Format=2,Refine=1,Rules="vox key=StenoFox"});
            p.Shortcuts.Add(new VoiceShortcut{Spoken="insert my name",Text="Zachary Kosma"});
            db.SaveProductivity(p);
            p=db.Productivity();var profile=p.Profile("NOTEPAD.EXE");var defaults=new Options{Buffer=false,TextFormat=0,WhisperFinal=false};
            var local=profile.Apply(defaults);
            Check(profile!=null&&local.Buffer&&local.WhisperFinal&&local.TextFormat==2&&!defaults.Buffer&&!defaults.WhisperFinal,"case-insensitive application profile and isolated settings");
            Check(p.Profile("other.exe")==null&&p.ExpansionMap()["INSERT MY NAME"]=="Zachary Kosma","exact app and shortcut lookup");
            Check(new Vocabulary("vox key=VoxKey\n"+profile.Replacements()).Apply("vox key")=="StenoFox","app replacement takes precedence");
            Check(File.Exists(Path.Combine(root,"Personal","productivity.vkp"))&&!File.ReadAllText(Path.Combine(root,"Personal","productivity.vkp")).Contains("Zachary Kosma"),"productivity persistence uses archive protection callback");
            p.Shortcuts.Add(new VoiceShortcut{Spoken="INSERT MY NAME",Text="x"});
            try{p.Validate();throw new Exception("duplicate accepted");}catch(ArgumentException){Check(true,"duplicate shortcut rejected");}
            p.Shortcuts.RemoveAt(1);p.Shortcuts.Add(new VoiceShortcut{Spoken="scratch that",Text="x"});
            try{p.Validate();throw new Exception("reserved accepted");}catch(ArgumentException){Check(true,"reserved editing command rejected");}
            using(var pass=new Dictation(false,true,120,0,"en",new TextPolish("en",0,false))){
                pass.Commit("scratch that",true,true);
                string warning;
                Check(pass.Render(new Vocabulary("scratch that=wrong"),"",()=>false,(a,b)=>{},out warning)=="scratch that","literal shortcut survives built-in command and vocabulary");
            }
            using(var pass=new Dictation(false,false,120,0,"en",new TextPolish("en",1,false))){
                pass.Commit("my exact code",true,true);
                string warning;Check(pass.Render(new Vocabulary(""),"",()=>false,(a,b)=>{},out warning)=="my exact code","literal shortcut prevents final punctuation mutation");
            }
            var e=new Entry{Conversation=true,Title="Client call",Language="it → en",Source=TurnTags.Prefix(0,2,"it","Maria")+"Ciao",English=TurnTags.Prefix(0,2,"it","Maria")+"We will send the invoice tomorrow. Can you approve it?"};
            db.Save(e);
            var book=new PersonalBook();book.Cards.Add(new Card{Name="Maria Rossi",Aliases="Maria",Person=true});book.Cards.Add(new Card{Name="Other Contact",Person=true,Links=new List<string>{e.Id}});
            db.WriteBook(book);
            Check(new SearchPlan("title:\"client call\" lang:it \"send the invoice\" speaker:2 type:conversation").Match(e,false,book),"quoted AND field query");
            Check(!new SearchPlan("speaker:3").Match(e,false,book)&&!new SearchPlan("has:audio").Match(e,false,book)&&new SearchPlan("has:audio").Match(e,true,book),"speaker and audio filters");
            Check(new SearchPlan("contact:\"Maria Rossi\"").Match(e,false,book)&&new SearchPlan("contact:\"Other Contact\"").Match(e,false,book),"contact mention and explicit link");
            Check(db.Search(e,new SearchPlan("invoice"),book),"encrypted archive search");
            var notes=MeetingNotes.Extract(e,1);
            Check(notes.Contains("CLIENT DISCUSSION")&&notes.Contains("We will send the invoice tomorrow.")&&notes.Contains("Can you approve it?"),"extractive client notes and action candidates");
            Check(MeetingNotes.Extract(new Entry(),0).Contains("None detected"),"empty transcript does not invent notes");
            Check(!LocalNotes.ValidModel("example:cloud")&&!LocalNotes.ValidModel("http://remote")&&LocalNotes.ValidModel("qwen2.5:3b"),"local-only model name validation");
            try{LocalNotes.Generate("qwen2.5:3b",new string('a',16001),0,CancellationToken.None);throw new Exception("oversize accepted");}catch(ArgumentException){Check(true,"AI input cap enforced");}
            using(var c=new CancellationTokenSource()){c.Cancel();try{LocalNotes.Generate("qwen2.5:3b","test",0,c.Token);throw new Exception("cancel ignored");}catch(OperationCanceledException){Check(true,"pre-cancelled AI request performs no I/O");}}
            // Loopback mock verifies request shape and response handling without contacting any model.
            using(var listener=new HttpListener()){
                listener.Prefixes.Add("http://127.0.0.1:11434/");listener.Start();
                string request="";
                var job=Task.Run(()=>{var ctx=listener.GetContext();using(var reader=new StreamReader(ctx.Request.InputStream))request=reader.ReadToEnd();var bytes=Encoding.UTF8.GetBytes("{\"response\":\"Review invoice\",\"done\":true,\"done_reason\":\"stop\"}");ctx.Response.ContentLength64=bytes.Length;ctx.Response.OutputStream.Write(bytes,0,bytes.Length);ctx.Response.Close();});
                string result=LocalNotes.Generate("qwen2.5:3b","We will send the invoice",0,CancellationToken.None);job.Wait();
                Check(result.Contains("AI draft")&&result.Contains("Review invoice")&&request.Contains("\"stream\":false")&&request.Contains("\"keep_alive\":0")&&request.Contains("We will send the invoice"),"loopback AI request and bounded response");
            }
            using(var listener=new HttpListener()){
                listener.Prefixes.Add("http://127.0.0.1:11434/");listener.Start();
                var job=Task.Run(()=>{var ctx=listener.GetContext();ctx.Response.StatusCode=302;ctx.Response.RedirectLocation="http://127.0.0.1:11434/redirect";ctx.Response.Close();});
                try{LocalNotes.Generate("qwen2.5:3b","test",0,CancellationToken.None);throw new Exception("redirect accepted");}catch(IOException){Check(true,"HTTP redirects rejected");}job.Wait();
            }
            Console.WriteLine(passed+" checks passed.");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
