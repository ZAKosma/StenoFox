using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;

static class ModelStore {
    public static string Destination(SpeechModel model,string storage){return model.Managed(storage);}
    public static void Install(SpeechModel model,string storage,string source,CancellationToken cancel,Action<int,string> progress){
        if(model==Parakeet.Catalog){InstallParakeet(storage,source,cancel,progress);return;}
        if(!LanguageSupport.Models.ContainsModel(model))throw new ArgumentException("Unknown model.");
        Directory.CreateDirectory(storage);
        string work=Path.Combine(storage,".install-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try{
            string archive=Path.Combine(work,model.FileName);
            progress(0,source==null?"Downloading model…":"Reading local model…");
            if(source==null){
                var request=(HttpWebRequest)WebRequest.Create(model.Url);
                request.Timeout=30000;request.ReadWriteTimeout=30000;
                using(cancel.Register(()=>request.Abort()))
                using(var response=request.GetResponse()){
                    if(response.ResponseUri.Scheme!="https")throw new IOException("Insecure download redirect.");
                    using(var input=response.GetResponseStream())Copy(input,archive,model.Bytes,cancel,progress);
                }
            }else using(var input=File.OpenRead(source))Copy(input,archive,model.Bytes,cancel,progress);
            cancel.ThrowIfCancellationRequested();progress(100,"Verifying SHA-256…");
            using(var stream=File.OpenRead(archive))using(var sha=SHA256.Create()){
                string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                if(hash!=model.Hash)throw new IOException("Model checksum mismatch. No changes made.");
            }
            cancel.ThrowIfCancellationRequested();
            string output=Path.Combine(work,"verified");
            if(model.Final)File.Move(archive,output);
            else{
                Directory.CreateDirectory(output);progress(100,"Extracting model…");
                using(var file=File.OpenRead(archive))using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                    long total=0;string prefix=Path.GetFileNameWithoutExtension(model.FileName)+"/";
                    string root=Path.GetFullPath(output)+Path.DirectorySeparatorChar;
                    foreach(var entry in zip.Entries){
                        cancel.ThrowIfCancellationRequested();
                        string name=entry.FullName.Replace('\\','/');
                        if(!name.StartsWith(prefix,StringComparison.Ordinal))throw new IOException("Unexpected archive layout.");
                        string relative=name.Substring(prefix.Length);
                        if(relative=="")continue;
                        string path=Path.GetFullPath(Path.Combine(output,relative));
                        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe archive path.");
                        if(name.EndsWith("/")){Directory.CreateDirectory(path);continue;}
                        total=checked(total+entry.Length);if(total>1000000000L)throw new IOException("Model extraction size limit exceeded.");
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using(var input=entry.Open())using(var dest=new FileStream(path,FileMode.CreateNew)){byte[] chunk=new byte[65536];int count;while((count=input.Read(chunk,0,chunk.Length))>0){cancel.ThrowIfCancellationRequested();dest.Write(chunk,0,count);}}
                    }
                }
            }
            if(!model.Valid(output))throw new IOException("Model is incomplete.");
            cancel.ThrowIfCancellationRequested();
            string final=Destination(model,storage);
            if(File.Exists(final)||Directory.Exists(final))throw new IOException("A managed copy already exists. Remove it first.");
            if(model.Final)File.Move(output,final);else Directory.Move(output,final);
        }finally{try{Directory.Delete(work,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    static void InstallParakeet(string storage,string source,CancellationToken cancel,Action<int,string> progress){
        Directory.CreateDirectory(storage);
        string work=Path.Combine(storage,".install-"+Guid.NewGuid().ToString("N"));
        string final=Path.Combine(storage,Parakeet.Id);
        Directory.CreateDirectory(work);
        try{
            for(int i=0;i<Parakeet.Files.Length;i++){
                cancel.ThrowIfCancellationRequested();
                string name=Parakeet.Files[i],path=Path.Combine(work,name);
                long size=Parakeet.Sizes[i];
                long before=0;for(int j=0;j<i;j++)before+=Parakeet.Sizes[j];
                Action<int,string> report=(n,s)=>progress((int)((before+size*n/100)*100/Parakeet.Catalog.Bytes),name+" · "+s);
                if(source!=null){using(var input=File.OpenRead(Path.Combine(source,name)))Copy(input,path,size,cancel,report);}
                else{
                    var request=(HttpWebRequest)WebRequest.Create(Parakeet.Url+name+"?download=true");
                    request.Timeout=30000;request.ReadWriteTimeout=30000;
                    using(cancel.Register(()=>request.Abort()))
                    using(var response=request.GetResponse()){
                        if(response.ResponseUri.Scheme!="https")throw new IOException("Insecure download redirect.");
                        using(var input=response.GetResponseStream())Copy(input,path,size,cancel,report);
                    }
                }
                using(var f=File.OpenRead(path))using(var h=SHA256.Create()){
                    if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=Parakeet.Hashes[i])
                        throw new IOException("Checksum mismatch: "+name);
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(Directory.Exists(final)||File.Exists(final))throw new IOException("Remove the existing model first.");
            Directory.Move(work,final);
        }finally{try{if(Directory.Exists(work))Directory.Delete(work,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    static bool ContainsModel(this SpeechModel[] models,SpeechModel model){return Array.IndexOf(models,model)>=0;}
    static void Copy(Stream source,string path,long size,CancellationToken cancel,Action<int,string> progress){
        using(var output=new FileStream(path,FileMode.CreateNew)){
            var buffer=new byte[65536];long received=0;int count,last=-1;
            while((count=source.Read(buffer,0,buffer.Length))>0){
                cancel.ThrowIfCancellationRequested();received+=count;if(received>size)throw new IOException("Model size does not match the catalog.");
                output.Write(buffer,0,count);
                int p=(int)(received*100/size);
                if(p!=last){last=p;progress(p,(received/1000000)+" / "+(size/1000000)+" MB");}
            }
            if(received!=size)throw new IOException("Incomplete model download.");
        }
    }
    public static void Remove(SpeechModel model,string storage){
        string path=Destination(model,storage);
        if(model.Final&&model.Id!=Parakeet.Id)File.Delete(path);else if(Directory.Exists(path))Directory.Delete(path,true);
    }
}
