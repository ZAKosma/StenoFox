using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

sealed partial class Settings {
    System.Threading.CancellationTokenSource benchmarkJob;
    void CancelBenchmark(){if(benchmarkJob!=null)benchmarkJob.Cancel();}
    readonly Label sectionNote=new Label(),results=new Label();
    CheckBox clickBuffer;
    readonly Button reset=new Button();
    readonly TextBox search=new TextBox();
    readonly string[] help={
        "Use the saved shortcut here to dictate a draft. Ctrl+S saves changes.",
        "Audio stays on this PC. For just one recording, use the tray menu.",
        "Preview changes take effect on your next dictation.",
        "Reset keeps your replacement list, history choice and Windows startup setting.",
        "Defaults apply to new conversations. You can override them before recording.",
        "Shared microphone only. Separate inputs always have fixed speaker numbers.",
        "Recovery limits affect backup copies. Your saved library entries stay in place.",
        "Higher limits can use more memory. Lower thread counts leave CPU time for other apps.",
        "Reset this section to restore the recommended thresholds and buffers.",
        "Context hints affect Whisper refinement only. Confidence is a model score, not a guarantee of correctness."
    };
    readonly Dictionary<int,List<Action>> defaults=new Dictionary<int,List<Action>>();
    readonly List<Action<Options>> writers=new List<Action<Options>>();
    void Default(int section,Action clear){
        if(!defaults.ContainsKey(section))defaults.Add(section,new List<Action>());
        defaults[section].Add(clear);
    }
    ComboBox Pick<T>(int n,int y,string title,string field,T[] values,params string[] captions){
        var f=typeof(Options).GetField(field);
        var c=Choice(n,title,y,Array.IndexOf(values,(T)f.GetValue(value)),captions.Length==0?values.Select(x=>x.ToString()).ToArray():captions);
        c.DropDownWidth=360;
        writers.Add(o=>f.SetValue(o,values[c.SelectedIndex]));
        Default(n,()=>c.SelectedIndex=Array.IndexOf(values,(T)f.GetValue(new Options())));
        return c;
    }
    CheckBox Flag(int n,int y,string title,string field){
        var f=typeof(Options).GetField(field);
        var c=new CheckBox{Text=title,Checked=(bool)f.GetValue(value)};
        Add(pages[n],c,0,y,480,31);
        writers.Add(o=>f.SetValue(o,c.Checked));
        Default(n,()=>c.Checked=(bool)f.GetValue(new Options()));
        return c;
    }
    void BuildExtra(){
        search.AccessibleName="Search settings";search.BackColor=surface;search.ForeColor=Brand.Cream;search.BorderStyle=BorderStyle.FixedSingle;
        Add(this,search,18,55,190,30);
        Add(this,new Label{Text="Ctrl+F",ForeColor=muted},150,22,62,25);
        results.ForeColor=muted;Add(this,results,19,511,189,47);
        sectionNote.ForeColor=muted;Add(this,sectionNote,236,448,480,57);
        Style(reset,"Reset section",false);Add(this,reset,236,511,156,40);
        clickBuffer=Flag(0,320,"Always buffer when I click the floating bar","ClickBuffer");
        clickBuffer.CheckedChanged+=delegate{Hint();};Hint();
        Pick(2,284,"Bar accent","Accent",new[]{0,1,2,3,4},"Fox orange","Sky blue","Lavender","Gold","Mint");
        Flag(2,323,"Start with the preview fully expanded","Expanded");
        Flag(3,288,"Use phrase replacements above","UseRules");
        Flag(3,321,"Apply automatic spellings from my dictionary and contacts","UseBook");
        Default(0,()=>{key.SelectedIndex=mode.SelectedIndex=output.SelectedIndex=dictationLanguage.SelectedIndex=0;refine.Checked=commands.Checked=false;RefreshLiveModel("");});
        var record=Flag(1,292,"Save audio with every dictation in my library","RecordDictation");
        record.Enabled=history.Checked;
        history.CheckedChanged+=delegate{record.Enabled=history.Checked;if(!history.Checked)record.Checked=false;};
        Add(pages[1],new Label{Text="Requires history in General. Includes pauses and spoken edits.",ForeColor=muted},0,326,480,32);
        Default(1,()=>{mic.SelectedIndex=profile.SelectedIndex=0;pause.SelectedIndex=2;});
        Default(2,()=>{view.SelectedIndex=idle.SelectedIndex=0;alpha.Value=88;lines.SelectedIndex=2;size.SelectedIndex=1;});
        Default(3,()=>reviewFirst.Checked=false);
        var conv=Pick(4,0,"Mode","ConversationMode",new[]{0,1,2,3,4},Options.Modes);
        Pick(4,45,"Language","Spoken",Options.Codes,Options.Languages);
        var inputs=Options.Devices();
        foreach(string id in new[]{value.ConversationInput,value.SecondInput})if(!inputs.Contains(id))inputs.Add(id);
        var labels=inputs.ToArray();labels[0]="Use dictation microphone";
        Pick(4,90,"First input","ConversationInput",inputs.ToArray(),labels);
        labels[0]="Choose before recording";
        var second=Pick(4,135,"Second input","SecondInput",inputs.ToArray(),labels);
        second.Enabled=conv.SelectedIndex==1;
        conv.SelectedIndexChanged+=delegate{second.Enabled=conv.SelectedIndex==1;};
        Pick(4,180,"Turn pause","TurnPause",new[]{320,500,720,960,1280},"320 ms","500 ms · standard","720 ms","960 ms","1.28 seconds");
        Pick(4,225,"Max turn","TurnLength",new[]{4,7,10,15},"4 seconds","7 seconds · standard","10 seconds","15 seconds");
        LabelAt(pages[4],"Auto checks language each turn. System audio uses the Windows default playback device; mic + system keeps sources separate.",278);
        Pick(5,0,"Voice limit","SpeakerLimit",new[]{2,3,4,5,6,7,8});
        Pick(5,48,"Matching","MatchStyle",new[]{0,1,2},"Group similar voices","Balanced","Separate similar voices");
        LabelAt(pages[5],"If one speaker gets several numbers, try grouping. If two people share a number, try separating.",98);
        LabelAt(pages[5],"A limit caps new numbers. Uncertain turns can still show Speaker ?. You can correct tags after stopping.",158);
        LabelAt(pages[5],"Voice profiles last for one conversation. Saved tags remain in your transcript.",219);
        Pick(6,0,"Keep backups","RecoveryDays",new[]{7,14,30,60,90,180},"7 days","14 days","30 days","60 days","90 days","180 days");
        Pick(6,47,"Previous edits","EditCopies",new[]{3,5,10,20});
        Pick(6,94,"Checkpoint","CheckpointMs",new[]{500,1000,2000,5000},"Every 0.5 seconds","Every second","Every 2 seconds","Every 5 seconds");
        Pick(6,141,"Editor autosave","SaveMs",new[]{500,950,2000,5000},"0.5 seconds","0.95 seconds","2 seconds","5 seconds");
        Flag(6,191,"Remind me about interrupted drafts at startup","RecoveryReminder");
        LabelAt(pages[6],"Shorter retention can permanently remove older copies on the next recovery scan or edit.",240);
        LabelAt(pages[6],"Set dictation history under General. Conversations still require permission before recording.",298);
        Pick(7,0,"Inference threads","Threads",new[]{0,1,2,3,4,6,8},"Automatic · up to 4","1","2","3","4","6","8");
        Pick(7,36,"Live model cache","CacheSeconds",new[]{0,15,60,180,600},"Release after dictation","15 seconds","1 minute","3 minutes","10 minutes");
        Pick(7,72,"Final pass limit","RefineSeconds",new[]{30,60,120,300},"30 seconds","1 minute","2 minutes","5 minutes");
        Pick(7,108,"Dictation queue","DictationQueue",new[]{4,8,15,30},"4 seconds","8 seconds","15 seconds","30 seconds");
        Pick(7,144,"Talk queue","QueueSeconds",new[]{10,20,30,60,120},"10 seconds","20 seconds","30 seconds","60 seconds","120 seconds");
        Pick(7,180,"Final engine","FinalModel",new[]{"whisper-small","whisper-base",Parakeet.Id},"Whisper Small Q5","Whisper Base Q5","Parakeet V3 INT8 · optional");
        Pick(7,216,"Conversation model","ConversationModel",new[]{"whisper-small","whisper-base"},"Whisper Small Q5","Whisper Base Q5");
        Pick(7,252,"Whisper backend","Backend",new[]{0,1,2},"CPU only (default)","Automatic · CUDA if available","Prefer NVIDIA CUDA · CPU fallback");
        Flag(7,288,"Prewarm final model while dictating","WarmFinal");
        var benchmark=new Button();Style(benchmark,"Test performance…",false);Add(pages[7],benchmark,0,325,208,31);
        var cudaStatus=new Label{Text=InferenceClient.CudaPackPresent(Application.StartupPath)?"CUDA pack installed · test to verify":"CUDA pack not installed",ForeColor=muted};
        Add(pages[7],cudaStatus,218,328,262,30);
        benchmark.Click+=async delegate{
            if(benchmarkJob!=null){benchmarkJob.Cancel();return;}
            StopTest();var snapshot=value.Copy();foreach(var write in writers)write(snapshot);snapshot.Normalize();
            var job=benchmarkJob=new System.Threading.CancellationTokenSource();
            benchmark.Text="Cancel benchmark";sectionNote.Text="Running fixed speech sample. No microphone or history access.";
            try{
                string report=await System.Threading.Tasks.Task.Run(()=>PerformanceProbe.Run(Application.StartupPath,snapshot,()=>job.IsCancellationRequested));
                if(!IsDisposed&&!job.IsCancellationRequested)MessageBox.Show(this,report,"StenoFox performance",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }catch(OperationCanceledException){}
            catch(Exception ex){if(!IsDisposed&&!job.IsCancellationRequested)MessageBox.Show(this,ex.Message,"Benchmark unavailable");}
            finally{benchmarkJob=null;job.Dispose();if(!IsDisposed){benchmark.Text="Test performance…";sectionNote.Text=help[page];}}
        };
        Pick(8,0,"Dictation silence","SpeechFloor",new[]{100,180,260,420,650},"100 · quiet room","180","260 · standard","420","650 · noisy room");
        Pick(8,47,"Talk sensitivity","Gate",new[]{0,1,2,3},"High · soft voices","Standard","Lower · background noise","Lowest · noisy room");
        Pick(8,94,"Min. speech","MinimumVoice",new[]{160,250,400,640},"160 ms · brief replies","250 ms · standard","400 ms","640 ms · filter short sounds");
        Pick(8,141,"Scroll step","ScrollLines",new[]{1,3,5,10},"1 line","3 lines","5 lines","10 lines");
        Flag(8,192,"Keep the floating bar above other windows","AlwaysOnTop");
        Flag(8,226,"Adapt RMS speech threshold to background noise","AdaptiveSpeech");
        insertMethod=Pick(8,266,"Text injection","InsertMethod",new[]{0,1,2},"Automatic (Notepad + Unicode)","Unicode typing only","Clipboard & review (no typing)");
        insertMethod.SelectedIndexChanged+=delegate{Hint();};Hint();
        Flag(8,310,"Use Silero neural speech detection (optional)","NeuralVad");
        Pick(9,0,"Text formatting","TextFormat",new[]{0,1,2},"Verbatim (default)","Polish buffered text on stop","Sentence per voice pause");
        Flag(9,40,"Recognize explicit spoken punctuation commands","SpokenPunctuation");
        LabelAt(pages[9],"English: insert comma / insert period / insert question mark. Other live languages use localized phrases.",72);
        Flag(9,112,"Bias Whisper final pass toward my vocabulary","ContextBias");
        Add(pages[9],new Label{Text="Additional names and terms · comma, semicolon or line separated",ForeColor=muted},0,148,480,25);
        var context=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=2000,Text=value.ContextTerms,BackColor=surface,ForeColor=Brand.Cream,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Context vocabulary terms"};
        Add(pages[9],context,0,175,480,70);writers.Add(o=>o.ContextTerms=context.Text);Default(9,()=>context.Text="");
        Flag(9,251,"Show low confidence phrase hints","ConfidenceHints");
        Pick(9,286,"Flag below","ConfidenceFloor",new[]{50,65,80,90},"50% · fewer hints","65% · standard","80% · more hints","90% · strict");
        LabelAt(pages[9],"Context is bounded and local. No transcript history is scanned.",322);
        reset.Click+=delegate{StopTest();foreach(var action in defaults[page])action();sectionNote.Text="Section reset. Save to apply or cancel to keep your previous settings.";};
        search.TextChanged+=delegate{FindSettings();};
        FindSettings();
    }
    void FindSettings(){
        string q=search.Text.Trim();int count=0,first=-1;
        for(int i=0;i<10;i++){
            string[] terms={"hotkey shortcut voice commands activation insertion","mic latency noise","font theme colour color transparency waveform","privacy replacements login dictionary","language translate simultaneous microphone device","diarization speaker identification","delete expiry retention version backup","memory cpu speed latency processor whisper GPU CUDA prewarm benchmark","noise threshold scroll topmost","context vocabulary prompt punctuation capitalization confidence intelligent formatting"};
            var text=terms[i]+" "+names[i]+" "+heads[i]+" "+help[i]+" "+string.Join(" ",pages[i].Controls.Cast<Control>().Where(c=>!(c is TextBox)).Select(c=>c.AccessibleName+" "+c.Text));
            bool match=q.Split(' ').All(part=>text.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0);
            tabs[i].Visible=match;
            if(match){if(first<0)first=i;count++;}
        }
        results.Text=q==""?value.Key+"   ·   Draft here":count==0?"No matching sections":count+" matching sections";
        if(q!=""&&first>=0)Go(first);
        if(first<0)sectionNote.Text="Try a shorter search or press Esc to show all sections.";
        if(q=="")sectionNote.Text=help[page];
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(!wizard){
            if(k==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
            if(k==(Keys.Control|Keys.S)){if(next.Enabled)Save();return true;}
            if(k==Keys.Escape&&search.Focused&&search.Text!=""){search.Clear();return true;}
        }
        return base.ProcessCmdKey(ref m,k);
    }
    bool SaveExtra(Options o){
        foreach(var write in writers)write(o);
        if(o.ConversationMode==1&&o.SecondInput!=""&&o.SecondInput==(o.ConversationInput==""?o.Mic:o.ConversationInput)){
            search.Clear();Go(4);MessageBox.Show("Choose different inputs for simultaneous speakers.");return false;
        }
        if((o.RecoveryDays<value.RecoveryDays||o.EditCopies<value.EditCopies)&&
            MessageBox.Show("Shortening recovery limits may permanently remove older backup copies on the next scan or edit. Save these limits?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
            search.Clear();Go(6);return false;
        }
        return true;
    }
}
