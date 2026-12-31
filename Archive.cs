using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;

class Entry {
    public string Id=Guid.NewGuid().ToString("N"),Title="",Language="";
    string source="",english="";
    StringBuilder left,right;
    public bool Header;
    public string Source {get{return left==null?source:left.ToString();}set{left=null;source=value;}}
    public string English {get{return right==null?english:right.ToString();}set{right=null;english=value;}}
    public void Unload(){Source=English="";Header=true;}
    public bool HasText{get{return (left==null?source.Length:left.Length)>0;}}
    public DateTime When=DateTime.UtcNow;
    public bool Conversation;
    public override string ToString(){return When.ToLocalTime().ToString("MMM d  HH:mm")+"   "+Title;}
    public bool Match(string term){return term==""||Title.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0
        ||Language.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||Source.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0
        ||English.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;}
    public void Append(string text,bool translated){
        if(string.IsNullOrWhiteSpace(text))return;
        var buffer=translated?(right??(right=new StringBuilder(english))):(left??(left=new StringBuilder(source)));
        if(buffer.Length!=0){if(Conversation)buffer.Append(Environment.NewLine);else if(TextPolish.Space(buffer[buffer.Length-1],text.Trim()[0]))buffer.Append(" ");}
        buffer.Append(text.Trim());
        if(Title=="")Title=text.Substring(0,Math.Min(36,text.Length));
    }
}

partial class Archive {
    readonly string folder;
    readonly Func<byte[],byte[]> protect,unprotect;
    public int Errors;
    public int EditCopies=5,RecoveryDays=30,SaveMs=950;
    public Archive(string path,Func<byte[],byte[]> seal,Func<byte[],byte[]> open){
        folder=path;protect=seal;unprotect=open;
    }
    string PathFor(Entry e){return Path.Combine(folder,e.Id+".vkt");}
    string AudioPath(Entry e){return PathFor(e)+".vka";}
    public bool HasAudio(Entry e){return e!=null&&File.Exists(AudioPath(e));}
    public void RemoveAudio(Entry e){File.Delete(AudioPath(e));}
    string Snapshot(Entry e){return PathFor(e)+".original";}
    public bool HasOriginal(Entry e){return File.Exists(Snapshot(e));}
    public Entry Original(Entry e){var original=Read(Snapshot(e),false);original.Id=e.Id;return original;}
    public void SaveEdit(Entry e){
        if(e.Header)throw new InvalidOperationException("Open the transcript first.");
        // Preserve the original encrypted bytes without changing the vkt format.
        if(!HasOriginal(e)&&File.Exists(PathFor(e)))Atomic(Snapshot(e),File.ReadAllBytes(PathFor(e)));
        var older=BackupPath(e.Id,"Edit");
        Write(e,PathFor(e),older);
        TrimEdits(e.Id);
    }
    public void Delete(Entry e){
        RemoveAudio(e);File.Delete(Snapshot(e));File.Delete(PathFor(e));
        File.Delete(PathFor(e)+".new");
    }
    public void Save(Entry e){
        if(e.Header)throw new InvalidOperationException("Open this transcript before saving.");
        Write(e,PathFor(e),null);
    }
    void Write(Entry e,string path,string backup){
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms,Encoding.UTF8)){
            w.Write(e.When.ToBinary());w.Write(e.Conversation);w.Write(e.Language);
            w.Write(e.Title);w.Write(e.Source);w.Write(e.English);w.Flush();
            Atomic(path,protect(ms.ToArray()),backup);
        }

    }
    Entry Read(string path,bool header){
        using(var r=new BinaryReader(new MemoryStream(unprotect(File.ReadAllBytes(path))),Encoding.UTF8)){
            var e=new Entry{Id=Path.GetFileNameWithoutExtension(path),When=DateTime.FromBinary(r.ReadInt64()),Conversation=r.ReadBoolean(),Language=r.ReadString(),Title=r.ReadString(),Header=header};
            if(!header){e.Source=r.ReadString();e.English=r.ReadString();}
            return e;
        }
    }
    public void Open(Entry e){
        if(!e.Header)return;
        var full=Read(PathFor(e),false);
        e.Source=full.Source;e.English=full.English;e.Header=false;
    }
    public bool Search(Entry e,string text){
        try{return Read(PathFor(e),false).Match(text);}catch{return false;}
    }
    public List<Entry> Load(bool headers=false){
        var list=new List<Entry>();Errors=0;
        if(Directory.Exists(folder))foreach(var path in Directory.GetFiles(folder,"*.vkt")){
            try{list.Add(Read(path,headers));
            }catch{Errors++;}
        }
        return list.OrderByDescending(e=>e.When).ToList();
    }
}

sealed class RecoveryFile {
    public string Path,Kind,Title;
    public DateTime Time;
    public override string ToString(){return Time.ToLocalTime().ToString("MMM d  HH:mm")+"   "+Kind+"   ·   "+Title;}
}

partial class Archive {
    string Vault{get{return Path.Combine(folder,"Recovery");}}
    string BackupPath(string id,string kind){
        Directory.CreateDirectory(Vault);
        return Path.Combine(Vault,id+"."+kind+"."+DateTime.UtcNow.Ticks+".save");
    }
    static void Atomic(string path,byte[] bytes,string backup=null){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+".new";
        // Do not overwrite a complete staging file left by a failed replacement.
        if(File.Exists(temp))File.Move(temp,temp+"."+Guid.NewGuid().ToString("N")+".new");
        using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            fs.Write(bytes,0,bytes.Length);fs.Flush(true);
        }
        if(File.Exists(path))File.Replace(temp,path,backup);else File.Move(temp,path);
    }
    void TrimEdits(string id){
        try{
            foreach(var old in Directory.GetFiles(Vault,id+".Edit.*.save").OrderByDescending(x=>x).Skip(EditCopies))File.Delete(old);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string CheckPath(string id,string kind){return Path.Combine(Vault,id+"."+kind+".save");}
    public void Checkpoint(Entry e,string kind){
        if(e.Header)throw new InvalidOperationException();
        Write(e,CheckPath(e.Id,kind),null);
    }
    public void ClearPoint(string id,string kind){
        if(Directory.Exists(Vault))File.Delete(CheckPath(id,kind));
    }
    public void CancelPoint(string id){
        string path=CheckPath(id,"Interrupted");
        if(File.Exists(path))File.Move(path,BackupPath(id,"Cancelled"));
    }
    public void Trash(Entry e){
        // The current encrypted record remains intact if archiving fails.
        if(HasOriginal(e))Atomic(BackupPath(e.Id,"Original"),File.ReadAllBytes(Snapshot(e)));
        string trash=BackupPath(e.Id,"Deleted");
        bool recorded=HasAudio(e);
        if(recorded)File.Move(AudioPath(e),trash+".vka");
        try{File.Move(PathFor(e),trash);}
        catch{if(recorded)File.Move(trash+".vka",AudioPath(e));throw;}
        if(HasOriginal(e))try{File.Delete(Snapshot(e));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public Entry Preview(RecoveryFile item){return Read(item.Path,false);}
    public Entry Recover(RecoveryFile item){
        var e=Preview(item);
        e.Id=Guid.NewGuid().ToString("N");e.When=DateTime.UtcNow;
        e.Title="Recovered · "+e.Title;
        Save(e);
        if(File.Exists(item.Path+".vka")){
            try{File.Copy(item.Path+".vka",AudioPath(e));}
            catch{Delete(e);throw;}
        }
        return e;
    }
    public void Purge(RecoveryFile item){File.Delete(item.Path+".vka");File.Delete(item.Path);}
    public int Unreadable;
    public List<RecoveryFile> Recovery(bool startup=false){
        Unreadable=0;
        var list=new List<RecoveryFile>();
        if(!Directory.Exists(folder))return list;
        var paths=Directory.GetFiles(folder,"*.new").AsEnumerable();
        if(Directory.Exists(Vault))paths=paths.Concat(Directory.GetFiles(Vault));
        foreach(string path in paths){
            try{
                var name=Path.GetFileName(path);string[] bits=name.Split('.');
                bool staged=name.EndsWith(".new");
                if(!staged&&(!name.EndsWith(".save")||bits.Length<3))continue;
                string kind=staged?"Interrupted save":bits[1];
                DateTime time=File.GetLastWriteTimeUtc(path);long ticks;
                if(!staged&&bits.Length==4&&long.TryParse(bits[2],out ticks))time=new DateTime(ticks,DateTimeKind.Utc);
                if(time<DateTime.UtcNow.AddDays(-RecoveryDays)){File.Delete(path+".vka");File.Delete(path);continue;}
                if(startup&&kind!="Draft"&&!kind.StartsWith("Interrupted"))continue;
                var entry=Read(path,false);
                list.Add(new RecoveryFile{Path=path,Kind=kind,Time=time,Title=entry.Title});
            }catch(Exception){Unreadable++;}
        }
        if(!startup){
            foreach(var original in Directory.GetFiles(folder,"*.vkt.original")){
                string main=original.Substring(0,original.Length-9);
                try{Read(main,false);continue;}catch{}
                try{
                    var entry=Read(original,false);
                    list.Add(new RecoveryFile{Path=original,Kind="Original",Time=File.GetLastWriteTimeUtc(original),Title=entry.Title});
                }catch{Unreadable++;}
            }
        }
        return list.OrderByDescending(x=>x.Time).ToList();
    }
}

sealed class SafetyText {
    readonly StringBuilder text=new StringBuilder();
    readonly Stack<int> marks=new Stack<int>();
    string partial="";
    public void Update(string value,bool final,bool undo){
        partial="";
        if(!final){partial=value;return;}
        if(undo){if(marks.Count>0)text.Length=marks.Pop();return;}
        if(value=="")return;
        marks.Push(text.Length);
        if(text.Length>0&&TextPolish.Space(text[text.Length-1],value[0]))text.Append(' ');
        text.Append(value);
    }
    public string Value {get{return text.ToString()+(partial==""?"":(text.Length>0&&TextPolish.Space(text[text.Length-1],partial[0])?" ":"")+partial);}}
}
