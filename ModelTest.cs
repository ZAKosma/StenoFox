using System;
using System.IO;
using System.Linq;
using System.Threading;
class ModelTest {
    static int checks;
    static void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
    static void Main(string[] args){
        string source=args[0],storage=args[1];Directory.CreateDirectory(storage);
        foreach(var model in LanguageSupport.Models){
            string file=Path.Combine(source,model.FileName);
            if(!File.Exists(file)){Console.WriteLine("SKIP absent "+model.FileName);continue;}
            ModelStore.Install(model,storage,file,CancellationToken.None,(p,s)=>{});
            Check(model.Valid(model.Managed(storage)),model.Id+" valid");Console.WriteLine("Verified import "+model.Id);
            Check(!Directory.GetDirectories(storage,".install-*").Any(),"staging cleanup");
        }
        var spanish=LanguageSupport.Live("es");
        string corrupt=Path.Combine(source,"wrong-test.zip");
        try{
            // Test real catalog's exact length with a corrupt sparse file, not a short file.
            using(var f=File.Create(corrupt))f.SetLength(spanish.Bytes);
            ModelStore.Remove(spanish,storage);
            try{ModelStore.Install(spanish,storage,corrupt,CancellationToken.None,(p,s)=>{});throw new Exception("accepted bad hash");}
            catch(IOException e){Check(e.Message.Contains("checksum"),"hash rejection");}
            Check(!Directory.Exists(spanish.Managed(storage)),"no activation on bad hash");
            using(var c=new CancellationTokenSource()){
                c.Cancel();
                try{ModelStore.Install(spanish,storage,Path.Combine(source,spanish.FileName),c.Token,(p,s)=>{});throw new Exception("accepted cancellation");}
                catch(OperationCanceledException){}
            }
            Check(!Directory.GetDirectories(storage,".install-*").Any(),"cancelled cleanup");
            ModelStore.Install(spanish,storage,Path.Combine(source,spanish.FileName),CancellationToken.None,(p,s)=>{});
        }finally{File.Delete(corrupt);}
        var o=new Options();o.Normalize();Check(o.DictationModel=="en-small","migration");o.DictationCode="de";o.DictationModel="en-plus";o.FinalModel="invalid";o.InsertMethod=999;o.Normalize();
        Check(o.DictationModel=="de-small"&&o.FinalModel=="whisper-small"&&o.InsertMethod==0,"cross-language invalid prefs");
        foreach(var code in LanguageSupport.Codes){
            string[] commands=LanguageSupport.Commands(code).Split(new[]{" / "},StringSplitOptions.None);
            for(int i=0;i<3;i++)Check(LanguageSupport.Command(commands[i],code)==(LanguageSupport.Edit)(i+1)&&LanguageSupport.Reserved(commands[i]),code+" command");
        }
        var gate=new SpeechGate();gate.Reset();
        for(int i=0;i<30;i++)gate.Observe(250,40,260,true);
        Check(gate.Threshold>260&&gate.QuietMs==1200,"adaptive noise and quiet duration");
        gate.Observe(1200,40,260,true);Check(gate.QuietMs==0,"speech resets endpoint");
        gate.Observe(300,40,260,false);Check(gate.Threshold==260&&gate.QuietMs==0,"manual mode");
        Console.WriteLine(checks+" model, language, adaptive gate, integrity and cancellation checks passed.");
    }
}
