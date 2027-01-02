using System;
using System.IO;
using System.Text;
static class ReleaseTest {
    static int count;
    static void Check(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
    static void Fail(Action f,string name){try{f();}catch(IOException){Check(true,name);return;}throw new Exception("Expected failure: "+name);}
    static void Put(string root,string rel,string text){string p=Path.Combine(root,rel);Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,text);}
    static string Get(string root,string rel){return File.ReadAllText(Path.Combine(root,rel));}
    static void Manifest(string source){var b=new StringBuilder();foreach(string rel in ReleaseFiles.Managed)b.Append(ReleaseFiles.Hash(Path.Combine(source,rel))).Append("  ").Append(rel).Append('\n');File.WriteAllText(Path.Combine(source,"Release.sha256"),b.ToString());}
    static void Main(){
        string root=Path.Combine(Path.GetTempPath(),"steno-release-test-"+Guid.NewGuid().ToString("N")),source=Path.Combine(root,"source"),dest=Path.Combine(root,"install");
        try{
            foreach(string rel in ReleaseFiles.Managed){Put(source,rel,"new "+rel);if(!rel.StartsWith("cuda/"))Put(dest,rel,"old "+rel);}
            Put(dest,"model/data","untouched");Put(dest,"history.vkt","private");Manifest(source);
            string backup=ReleaseFiles.Apply(source,dest);
            Check(Get(dest,"StenoFox.exe")=="new StenoFox.exe"&&Get(dest,"cuda/StenoFox.Inference.exe").StartsWith("new"),"verified update");
            Check(Get(dest,"model/data")=="untouched"&&Get(dest,"history.vkt")=="private","private files preserved");
            ReleaseFiles.Rollback(dest,backup);
            Check(Get(dest,"StenoFox.exe")=="old StenoFox.exe"&&!File.Exists(Path.Combine(dest,"cuda/StenoFox.Inference.exe")),"rollback restores originals and removes introduced file");
            ReleaseFiles.Rollback(dest,backup);Check(true,"rollback idempotent");
            Put(source,"StenoFox.exe","corrupt");Fail(()=>ReleaseFiles.Apply(source,dest),"bad hash rejected");Check(Get(dest,"StenoFox.exe")=="old StenoFox.exe","rejection leaves installation untouched");
            Put(source,"StenoFox.exe","new StenoFox.exe");Manifest(source);
            File.AppendAllText(Path.Combine(source,"Release.sha256"),new string('0',64)+"  ../escape\n");Fail(()=>ReleaseFiles.Apply(source,dest),"path traversal rejected");Manifest(source);
            File.AppendAllText(Path.Combine(source,"Release.sha256"),ReleaseFiles.Hash(Path.Combine(source,"StenoFox.exe"))+"  StenoFox.exe\n");Fail(()=>ReleaseFiles.Apply(source,dest),"duplicate rejected");Manifest(source);
            Fail(()=>ReleaseFiles.Apply(source,dest,n=>{if(n==2)throw new IOException("injected");}),"injected replacement failure");
            Check(Get(dest,"StenoFox.exe")=="old StenoFox.exe"&&Get(dest,"WindowsCheck.exe")=="old WindowsCheck.exe","automatic rollback restores files");
            string interrupted=ReleaseFiles.Apply(source,dest);
            File.Delete(Path.Combine(interrupted,"complete"));
            Fail(()=>ReleaseFiles.Apply(source,dest),"interrupted update blocks another update");
            ReleaseFiles.Rollback(dest,ReleaseFiles.Latest(dest));
            Check(Get(dest,"StenoFox.exe")=="old StenoFox.exe","interrupted transaction recoverable");
            string first=ReleaseFiles.Apply(source,dest),second=ReleaseFiles.Apply(source,dest);
            Fail(()=>ReleaseFiles.Rollback(dest,first),"older backup cannot override newer");
            Check(ReleaseFiles.Latest(dest)==second,"newest rollback selected");
            ReleaseFiles.Rollback(dest,second);ReleaseFiles.Rollback(dest,first);
            for(int i=0;i<30;i++){string b=ReleaseFiles.Apply(source,dest);ReleaseFiles.Rollback(dest,b);}
            Check(Get(dest,"StenoFox.exe")=="old StenoFox.exe","30 update/rollback cycles");
            ReleaseFiles.Uninstall(dest);Check(!File.Exists(Path.Combine(dest,"StenoFox.exe"))&&File.Exists(Path.Combine(dest,"sherpa-onnx.dll"))&&Get(dest,"history.vkt")=="private","uninstall preserves data and shared files");
            Console.WriteLine(count+" release checks passed.");
        }finally{Directory.Delete(root,true);}
    }
}
