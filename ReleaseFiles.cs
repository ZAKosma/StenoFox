using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

static class ReleaseFiles {
    public static readonly string[] Managed={"StenoFox.exe","WindowsCheck.exe","StenoFox.Inference.exe","sherpa-onnx.dll","cuda/StenoFox.Inference.exe"};
    const string Prefix=".stenofox-backup-";
    public static string Hash(string path){using(var s=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
    static string Root(string p){return Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);}
    static void NoLink(string p){
        for(string cur=p;!String.IsNullOrEmpty(cur);cur=Path.GetDirectoryName(cur)){
            if((File.Exists(cur)||Directory.Exists(cur))&&(File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked paths are not supported.");
            if(Path.GetDirectoryName(cur)==cur)break;
        }
    }
    static string PathFor(string root,string rel){
        if(Array.IndexOf(Managed,rel)<0)throw new IOException("Unexpected managed file: "+rel);
        string p=Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar));NoLink(p);return p;
    }
    static void Write(string path,string content){
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            byte[] b=Encoding.UTF8.GetBytes(content);f.Write(b,0,b.Length);f.Flush(true);
        }
    }
    static void Copy(string src,string dst){
        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        using(var a=File.OpenRead(src))using(var b=new FileStream(dst,FileMode.CreateNew,FileAccess.Write,FileShare.None)){a.CopyTo(b);b.Flush(true);}
    }
    static void Replace(string src,string dest){
        string tmp=dest+".stenofox-"+Guid.NewGuid().ToString("N")+".tmp";
        try{Copy(src,tmp);if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static Dictionary<string,string> Manifest(string source){
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string line in File.ReadAllLines(Path.Combine(source,"Release.sha256"))){
            if(line.Length<67||line.Substring(64,2)!="  ")throw new IOException("Malformed manifest.");
            string rel=line.Substring(66),hash=line.Substring(0,64);
            string p=PathFor(source,rel);
            if(result.ContainsKey(rel)||!File.Exists(p)||Hash(p)!=hash)throw new IOException("Payload verification failed: "+rel);
            result.Add(rel,hash);
        }
        foreach(string rel in Managed)if(!result.ContainsKey(rel))throw new IOException("Missing payload: "+rel);
        return result;
    }
    static string CheckDest(string dest){dest=Root(dest);NoLink(dest);if(!Directory.Exists(dest)||!File.Exists(PathFor(dest,"StenoFox.exe")))throw new IOException("Select an existing StenoFox installation.");return dest;}
    static string[] Journal(string backup){
        var rows=File.ReadAllLines(Path.Combine(backup,"journal.txt"));
        var seen=new HashSet<string>();
        foreach(string row in rows){if(row.Length<3||(row[0]!='0'&&row[0]!='1')||row[1]!=' '||Array.IndexOf(Managed,row.Substring(2))<0||!seen.Add(row.Substring(2)))throw new IOException("Invalid rollback journal.");}
        if(seen.Count!=Managed.Length)throw new IOException("Incomplete rollback journal.");
        return rows;
    }
    public static string Apply(string source,string dest){return Apply(source,dest,null);}
    internal static string Apply(string source,string dest,Action<int> afterReplace){
        source=Root(source);dest=CheckDest(dest);NoLink(source);
        if(String.Equals(source,dest,StringComparison.OrdinalIgnoreCase))throw new IOException("Extract update into a separate directory.");
        foreach(string b in Directory.GetDirectories(dest,Prefix+"*"))if(File.Exists(Path.Combine(b,"journal.txt"))&&!File.Exists(Path.Combine(b,"complete"))&&!File.Exists(Path.Combine(b,"rolledback")))throw new IOException("An interrupted transaction exists. Roll it back first: "+b);
        var expected=Manifest(source);
        string backup=Path.Combine(dest,Prefix+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(backup);
        var rows=new List<string>();
        // All originals and all validated staged bytes are durable before the first replacement.
        foreach(string rel in Managed){
            string p=PathFor(dest,rel),stage=PathFor(Path.Combine(backup,"stage"),rel);
            Copy(PathFor(source,rel),stage);
            if(Hash(stage)!=expected[rel])throw new IOException("Staged payload changed.");
            bool had=File.Exists(p);
            if(had)Copy(p,PathFor(Path.Combine(backup,"original"),rel));
            rows.Add((had?"1 ":"0 ")+rel);
        }
        Write(Path.Combine(backup,"journal.pending"),String.Join("\n",rows));
        File.Move(Path.Combine(backup,"journal.pending"),Path.Combine(backup,"journal.txt"));
        try{
            int count=0;
            foreach(string rel in Managed){Replace(PathFor(Path.Combine(backup,"stage"),rel),PathFor(dest,rel));if(afterReplace!=null)afterReplace(++count);}
            Write(Path.Combine(backup,"complete"),"ok");
            return backup;
        }catch{
            try{Rollback(dest,backup);}catch(Exception ex){throw new IOException("Update interrupted; run rollback using "+backup,ex);}
            throw;
        }
    }
    public static void Rollback(string dest,string backup){
        dest=Root(dest);backup=Root(backup);NoLink(dest);NoLink(backup);
        if(!String.Equals(Path.GetDirectoryName(backup),dest,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(backup).StartsWith(Prefix,StringComparison.Ordinal))throw new IOException("Backup must be inside the selected installation.");
        // Do not roll back an older transaction across a newer applied transaction.
        foreach(string newer in Directory.GetDirectories(dest,Prefix+"*")){
            if(String.CompareOrdinal(Path.GetFileName(newer),Path.GetFileName(backup))>0&&File.Exists(Path.Combine(newer,"journal.txt"))&&!File.Exists(Path.Combine(newer,"rolledback")))throw new IOException("Roll back the newest transaction first.");
        }
        if(File.Exists(Path.Combine(backup,"rolledback")))return;
        var rows=Journal(backup);
        foreach(string row in rows)if(row[0]=='1'&&!File.Exists(PathFor(Path.Combine(backup,"original"),row.Substring(2))))throw new IOException("Original backup missing.");
        foreach(string row in rows){string rel=row.Substring(2),p=PathFor(dest,rel);if(row[0]=='1')Replace(PathFor(Path.Combine(backup,"original"),rel),p);else if(File.Exists(p))File.Delete(p);}
        Write(Path.Combine(backup,"rolledback"),"ok");
    }
    public static string Latest(string dest){
        string best=null;foreach(string b in Directory.GetDirectories(Root(dest),Prefix+"*"))if(File.Exists(Path.Combine(b,"journal.txt"))&&!File.Exists(Path.Combine(b,"rolledback"))&&(best==null||String.CompareOrdinal(b,best)>0))best=b;
        if(best==null)throw new IOException("No active rollback backup.");return best;
    }
    public static void Uninstall(string dest){
        dest=CheckDest(dest);
        if(Directory.Exists(Path.Combine(dest,"cuda")))NoLink(Path.Combine(dest,"cuda"));
        foreach(string rel in Managed)PathFor(dest,rel);
        // Remove only the managed executables. Shared DLLs, models, backups and personal data remain.
        foreach(string rel in Managed)if(rel.EndsWith(".exe",StringComparison.Ordinal)){string p=PathFor(dest,rel);if(File.Exists(p))File.Delete(p);}
    }
}
