using System;using System.IO;using System.Linq;using System.Threading;
class ParakeetStoreTest {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);}
 static void Main(string[] args){
  string source=args[0],storage=args[1];
  Directory.CreateDirectory(storage);
  var m=Parakeet.Catalog;
  using(var c=new CancellationTokenSource()){
   c.Cancel();try{ModelStore.Install(m,storage,source,c.Token,(p,s)=>{});throw new Exception("cancel accepted");}catch(OperationCanceledException){}
  }
  Check(!Directory.GetDirectories(storage,".install-*").Any(),"cancelled stage removed");
  ModelStore.Install(m,storage,source,CancellationToken.None,(p,s)=>{});
  Check(m.Valid(m.Managed(storage)),"four pinned model files installed");
  Check(!Directory.GetDirectories(storage,".install-*").Any(),"successful stage removed");
  var o=new Options{FinalModel=Parakeet.Id,ConversationModel="whisper-base",NeuralVad=true};o.Normalize();
  Check(o.FinalModel==Parakeet.Id&&o.ConversationModel=="whisper-base"&&o.NeuralVad,"settings preserved");
  o.ConversationModel=Parakeet.Id;o.Normalize();Check(o.ConversationModel=="whisper-small","translation never uses Parakeet");
  ModelStore.Remove(m,storage);Check(!Directory.Exists(m.Managed(storage)),"remove model directory");
  string corrupt=Path.Combine(storage,"bad");Directory.CreateDirectory(corrupt);
  using(var f=File.Create(Path.Combine(corrupt,Parakeet.Files[0])))f.SetLength(Parakeet.Sizes[0]);
  try{ModelStore.Install(m,storage,corrupt,CancellationToken.None,(p,s)=>{});throw new Exception("corrupt model accepted");}catch(IOException e){Check(e.Message.Contains("Checksum"),"exact-length corrupted model rejected");}
  Check(!Directory.Exists(m.Managed(storage))&&!Directory.GetDirectories(storage,".install-*").Any(),"bad model never activated");
  Directory.Delete(corrupt,true);
 }
}
