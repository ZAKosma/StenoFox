using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

static class IntelligenceTest {
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static void Main(string[] args){
        var words=new Vocabulary("cos ma=Kosma\nstheno fox=StenoFox");
        string prompt=ContextHint.Build("StenoFox; Kosma; stenofox\nItaliano",words.Terms);
        Check(prompt=="StenoFox, Kosma, Italiano","deduplicated context terms");
        string longHint=ContextHint.Build(string.Join(";",Enumerable.Range(0,100).Select(i=>new string('é',32)+i)),null);
        Check(Encoding.UTF8.GetByteCount(longHint)<=240,"UTF-8 prompt byte cap");
        Check(ContextHint.Build("abc\tdef;"+new string('x',65),null)=="","invalid/oversized terms filtered");
        Check(ConfidenceScore.Mean(new[]{-1f,float.NaN,0.4f,0.8f,2f})>0.59f&&ConfidenceScore.Mean(new float[0])==-1,"confidence mean excludes invalid values");
        Check(ConfidenceScore.Low(0.64f,65)&&!ConfidenceScore.Low(-1,65)&&!ConfidenceScore.Low(0.9f,65),"confidence threshold and unavailable");
        var literal=new TextPolish("en",0,false);
        Check(literal.Phrase("insert comma",words,true)=="insert comma","literal mode preserves command");
        var punct=new TextPolish("en",0,true);
        Check(punct.Phrase("hello insert comma world insert question mark",words,true)=="hello, world?","English explicit punctuation");
        Check(punct.Phrase("the comma is a symbol",words,true)=="the comma is a symbol","bare punctuation word preserved");
        Check(punct.Phrase("x . y",words,true)=="x . y","unrelated spaces preserved");
        Check(new TextPolish("it",0,true).Phrase("ciao inserisci punto interrogativo",words,true)=="ciao?","Italian punctuation longest match");
        Check(new TextPolish("es",0,true).Phrase("hola insertar punto y coma",words,true)=="hola;","Spanish punctuation command");
        var final=new TextPolish("en",1,true);
        Check(final.Finish("hello. world\r\nnext")=="Hello. World\r\nNext.","buffered sentence polish");
        Check(new TextPolish("en",2,false).Phrase("hello",words,true)=="Hello.","pause sentence mode");
        Check(!TextPolish.Space('a',',')&&TextPolish.Space('a','b'),"punctuation adjacency");
        using(var pass=new Dictation(false,true,30,1,"en",final)){
            pass.Commit("hello");pass.Commit("insert comma");pass.Commit("cos ma");pass.Commit("new paragraph");pass.Commit("good morning");
            string warning;
            string result=pass.Render(words,"",()=>false,(a,b)=>{},out warning);
            Check(result=="Hello, Kosma\r\n\r\nGood morning.","buffered punctuation + dictionary + paragraph");
        }
        var o=new Options{TextFormat=999,ConfidenceFloor=999,ContextTerms=new string('a',2500)};o.Normalize();
        Check(o.TextFormat==0&&o.ConfidenceFloor==65&&o.ContextTerms.Length==2000,"settings clamp and migration");
        if(args.Length>0){
            byte[] pcm=File.ReadAllBytes(args[1]);var samples=new float[pcm.Length/2];
            for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(pcm,i*2)/32768f;
            using(var decoder=new Decoder(args[0])){
                float score=-1;string text="";
                decoder.ReportConfidence=true;
                decoder.Output=(s,f)=>{if(f){text+=" "+s;score=decoder.LastConfidence;}};
                decoder.Begin();
                for(int i=0;i<pcm.Length;i+=1280){var b=new byte[Math.Min(1280,pcm.Length-i)];Buffer.BlockCopy(pcm,i,b,0,b.Length);decoder.Feed(b);}
                decoder.End(false);
                Check(text.Trim().Length>0&&score>=0&&score<=1,"real Vosk confidence "+score.ToString("F3")+" text:"+text);
                decoder.ReportConfidence=false;decoder.Begin();decoder.Feed(pcm);decoder.End(false);
                Check(decoder.LastConfidence==-1,"confidence disabled for subsequent session");
            }
            using(var worker=new InferenceClient(args[2],args[3],2,false,0,()=>false)){
                string unprompted=worker.Run(samples,"en",false,samples.Length);
                float plainScore=worker.Confidence;
                string biased=worker.Run(samples,"en",false,samples.Length,prompt);
                Check(unprompted.Length>0&&biased.Length>0&&worker.Confidence>=0&&worker.Confidence<=1,"real Whisper worker prompt + confidence");
                Console.WriteLine("UNPROMPTED "+plainScore.ToString("F3")+": "+unprompted);
                Console.WriteLine("PROMPTED "+worker.Confidence.ToString("F3")+": "+biased);
            }
        }
        Console.WriteLine(checks+" checks passed.");
    }
}
