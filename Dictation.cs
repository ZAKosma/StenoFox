using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

// Owned by the decoder worker. Only buffered sessions use this path.
sealed class Dictation : IDisposable {
    class Part {public string Text;public int Start,Length;public bool Learned,Literal;}
    readonly List<Part> parts=new List<Part>();
    readonly bool commands;
    readonly string language;
    readonly TextPolish polish;
    readonly string hint;
    readonly int confidenceThreshold;
    readonly MemoryStream audio;
    int start;
    bool overflow;
    readonly int limit,workers;
    Task<InferenceClient> warm;
    volatile bool disposed;
    public void StartWarm(string root,string model,bool parakeet,int backend,Func<bool> cancelled){
        if(audio==null||warm!=null||disposed)return;
        warm=Task.Run(()=>new InferenceClient(root,model,workers,parakeet,backend,()=>disposed||cancelled()));
    }
    InferenceClient Acquire(string root,string model,bool parakeet,int backend,Func<bool> cancelled){
        if(warm==null)return new InferenceClient(root,model,workers,parakeet,backend,()=>disposed||cancelled());
        var task=warm;warm=null;return task.GetAwaiter().GetResult();
    }
    public Dictation(bool refine,bool voice,int seconds=120,int threads=0,string code="en",TextPolish policy=null,string prompt="",int confidence=0){
        language=LanguageSupport.Normalize(code);
        polish=policy??new TextPolish(language,0,false);hint=prompt??"";confidenceThreshold=confidence;
        limit=seconds*32000;workers=threads;
        commands=voice;
        if(refine)audio=new MemoryStream();
    }
    public void Feed(byte[] bytes){
        if(audio==null||overflow)return;
        if(audio.Length+bytes.Length>limit){overflow=true;return;}
        audio.Write(bytes,0,bytes.Length);
    }
    public string Commit(string raw,bool learned=false,bool literal=false){
        int end=audio==null?0:(int)audio.Length;
        var p=new Part{Literal=literal,Learned=literal||learned||polish.HasSpoken(raw),Text=raw.Trim(),Start=start,Length=end-start};start=end;
        if(p.Text=="")return "";
        if(commands&&!literal){
            switch(LanguageSupport.Command(p.Text,language)){
                case LanguageSupport.Edit.Line:p.Text="\r\n";break;
                case LanguageSupport.Edit.Paragraph:p.Text="\r\n\r\n";break;
                case LanguageSupport.Edit.Undo:
                    if(parts.Count==0)return "Nothing to undo";
                    parts.RemoveAt(parts.Count-1);return "Last phrase removed";
            }
        }
        parts.Add(p);
        return p.Text.StartsWith("\r")?"Added "+raw:p.Text;
    }
    public string Render(Vocabulary words,string model,Func<bool> cancelled,Action<int,int> progress,out string warning,bool parakeet=false,string root=null,int backend=0){
        warning="";
        var result=new StringBuilder();
        Translator engine=null;Parakeet bird=null;InferenceClient client=null;
        bool refine=audio!=null&&!overflow;int unsure=0;
        if(overflow)warning="Final pass limit reached. Used the live transcript.";
        try{
            float[] samples=null;
            for(int i=0;i<parts.Count&&!cancelled();i++){
                Part part=parts[i];string text=part.Text;
                if(text.StartsWith("\r")){result.Append(text);continue;}
                // Combine adjacent phrases for context. Never bridge discarded audio.
                int length=part.Length;
                if(refine&&!part.Learned&&length>0&&!polish.SeparatePhrases){
                    while(i+1<parts.Count){
                        Part next=parts[i+1];
                        if(next.Learned||next.Start!=part.Start+length||next.Text.StartsWith("\r")||next.Length+length>25*32000)break;
                        length+=next.Length;text+=" "+next.Text;i++;
                    }
                }
                if(refine&&!part.Learned&&part.Length>0&&part.Length<=25*32000){
                    try{
                        progress(i+1,parts.Count);
                        if(root!=null){if(client==null)client=Acquire(root,model,parakeet,backend,cancelled);}
                        else if(parakeet){if(bird==null)bird=new Parakeet(model,workers);}else if(engine==null)engine=new Translator(model,workers);
                        int count=length/2,size=Math.Max(17600,count);
                        if(samples==null||samples.Length<size)samples=new float[size];
                        byte[] pcm=audio.GetBuffer();
                        for(int n=0;n<count;n++)samples[n]=BitConverter.ToInt16(pcm,part.Start+n*2)/32768f;
                        if(size>count)Array.Clear(samples,count,size-count);
                        string revised=client!=null?client.Run(samples,language,false,parakeet?count:size,parakeet?"":hint):parakeet?bird.Run(samples,count):engine.Run(samples,language,false,size,hint);
                        float score=client!=null?client.Confidence:engine!=null?engine.Confidence:-1;
                        if(ConfidenceScore.Low(score,confidenceThreshold))unsure++;
                        if(client!=null&&client.Fallback!="")warning=client.Fallback;
                        if(!string.IsNullOrWhiteSpace(revised))text=revised;
                        else warning="Used live text for an empty final result.";
                    }catch(Exception){refine=false;warning="Final engine unavailable. Kept the live text for remaining phrases.";}
                }else if(refine&&!part.Learned)warning="Kept live text for an unusually long phrase.";
                if(!part.Literal)text=polish.Phrase(text,words,true);
                if(text.Length==0)continue;
                if(result.Length>0&&result[result.Length-1]!='\n'&&".,;:!?".IndexOf(text[0])<0)result.Append(' ');
                result.Append(text);
            }
            if(unsure>0)warning=(warning==""?"":warning+" ")+unsure+" final phrase(s) had low model confidence. Review text.";
            return parts.Exists(p=>p.Literal)?result.ToString():polish.Finish(result.ToString());
        }finally{if(engine!=null)engine.Dispose();if(bird!=null)bird.Dispose();if(client!=null)client.Dispose();}
    }
    public void Dispose(){
        disposed=true;
        if(warm!=null){
            // The constructor observes disposed while waiting. If it already
            // succeeded, the continuation releases the unused model process.
            var pending=warm;warm=null;
            bool finished=false;
            try{finished=pending.Wait(3000);if(finished&&pending.Status==TaskStatus.RanToCompletion)pending.Result.Dispose();}catch{finished=true;}
            if(!finished)pending.ContinueWith(t=>{if(t.Status==TaskStatus.RanToCompletion)t.Result.Dispose();else if(t.IsFaulted){var ignored=t.Exception;}},TaskScheduler.Default);
        }
        if(audio!=null){
            Array.Clear(audio.GetBuffer(),0,(int)audio.Length);audio.Dispose();
        }
        parts.Clear();
    }
}
