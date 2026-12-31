using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

// Standalone, opt-in test. No client data or microphone capture.
static class WindowsCheck {
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process,uint kind);
    [STAThread] static int Main(string[] args){
        int cycles=50;
        if(args.Length>0&&(!Int32.TryParse(args[0],out cycles)||cycles<1||cycles>500)){Console.Error.WriteLine("Cycle count must be 1–500.");return 2;}
        Application.EnableVisualStyles();
        string scratch=Path.Combine(Path.GetTempPath(),"StenoFox-check-"+Guid.NewGuid().ToString("N"));
        try{
            using(var edit=new TextBox{Multiline=true})
            using(var rich=new RichTextBox()){
                foreach(TextBoxBase box in new TextBoxBase[]{edit,rich}){
                    box.Text="before old after";
                    box.Select(7,3);
                    string sample="I've seen nowhere to go.\r\nCafé 你好";
                    if(Notepad.InsertAt(box.Handle,sample,()=>true)!=sample.Length||
                       box.Text.Replace("\r","")!="before "+sample.Replace("\r","")+" after")throw new Exception("Insertion test failed");
                    if(Notepad.InsertAt(box.Handle,"no",()=>false)!=0)throw new Exception("Focus test failed");
                    box.Undo();
                    if(box.Text!="before old after")throw new Exception("Undo test failed");
                }
                Console.WriteLine("Local Edit and RichEdit insertion passed.");
            }
            var db=new Archive(scratch,b=>ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser),
                                    b=>ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser));
            db.Save(new Entry{Title="Test",Source="Sample text"});
            if(db.Load()[0].Source!="Sample text")throw new Exception("Storage test failed");
            var clipEntry=db.Load()[0];
            var tape=db.Record(clipEntry,1);var sound=new byte[35000];sound[32043]=78;
            tape.Add(0,sound);tape.Finish(true);
            using(var r=db.Play(clipEntry)){
                r.Seek(32042);var buf=new byte[2];
                if(r.Read(buf,0,2)!=2||buf[1]!=78)throw new Exception("Recording DPAPI check failed");
            }
            Console.WriteLine("Recording encryption and seek passed");
            var probe=new Entry{Title="Crash check",Source="Local test"};
            db.Checkpoint(probe,"Interrupted");
            var points=db.Recovery();
            if(points.Count!=1||db.Preview(points[0]).Source!=probe.Source)throw new Exception("Recovery DPAPI test failed");
            db.Purge(points[0]);
            Console.WriteLine("Recovery storage passed");
            var book=new PersonalBook();book.Cards.Add(new Card{Name="Example",Person=true});db.WriteBook(book);
            if(db.Book().Cards[0].Name!="Example")throw new Exception("Directory storage failed");
            var opts=new Options();
            using(var proc=Process.GetCurrentProcess()){
                Console.WriteLine("cycle,handles,GDI,USER,private_KiB");
                for(int i=1;i<=cycles;i++){
                    using(var personal=new PersonalView(db,i%3)){personal.Show();Application.DoEvents();personal.Close();}
                    using(var tags=new SpeakerLabels(TurnTags.Prefix(0,1,"es")+"Hola",TurnTags.Prefix(0,1,"es")+"Hello")){tags.Show();Application.DoEvents();tags.Close();}
                    using(var productivity=new ProductivityWindow(db)){productivity.Show();Application.DoEvents();productivity.Close();}
                    using(var notes=new NotesWindow(db,clipEntry)){notes.Show();Application.DoEvents();notes.Close();}
                    using(var contacts=new ContactLinksWindow(db,clipEntry)){contacts.Show();Application.DoEvents();contacts.Close();}
                    using(var library=new History(db)){library.Show();Application.DoEvents();library.Close();}
                    using(var view=new Desk(db,opts,false)){view.Show();Application.DoEvents();view.Close();}
                    using(var full=new Settings(opts,false,x=>true)){
                        full.Show();Application.DoEvents();
                        foreach(Control item in full.Controls){
                            var tab=item as Button;
                            if(tab!=null&&tab.Left<210&&tab.Top<505)tab.PerformClick();
                        }
                        full.Recording(true);full.Recording(false);full.Close();
                    }
                    using(var settings=new Settings(opts,true,x=>true)){settings.Show();Application.DoEvents();settings.Close();}
                    Application.DoEvents();
                    if(i%5==0||i==cycles){
                        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();Application.DoEvents();
                        proc.Refresh();
                        Console.WriteLine("{0},{1},{2},{3},{4}",i,proc.HandleCount,GetGuiResources(proc.Handle,0),
                            GetGuiResources(proc.Handle,1),proc.PrivateMemorySize64/1024);
                    }
                }
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(Directory.Exists(scratch))Directory.Delete(scratch,true);}
    }
}
