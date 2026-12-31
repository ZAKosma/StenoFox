using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using NAudio.Wave;

partial class StenoFox {
    readonly Archive archive=new Archive(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxKey","Library"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    Entry dictation;
    void OpenDesk(bool live){
        if(dialog||session!=null)return;
        if(preferences!=null)preferences.StopTest();
        ReleaseDecoder();dialog=true;Hide();
        try{
            if(live){using(var f=new Desk(archive,opts,true))f.ShowDialog();}
            else{using(var f=new History(archive,opts.Mic,opts.DictationCode))f.ShowDialog();}
        }
        catch(Exception e){MessageBox.Show(e.Message,"StenoFox");}
        finally{personal=null;dialog=false;Place();}
    }
}

sealed class Desk:OwnedForm {
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool IsProcessorFeaturePresent(uint feature);
    readonly Color mint=Brand.Orange,panel=Brand.Surface,soft=Brand.Muted;
    readonly Archive store;
    readonly Options options;
    readonly TextBox query=new TextBox(),title=new TextBox(),source=new TextBox(),english=new TextBox();
    readonly ComboBox lang=new ComboBox();
    readonly Label state=new Label(),meta=new Label();
    readonly ListBox items=new ListBox();
    readonly Button start=new Button(),save=new Button(),remove=new Button();
    readonly CheckBox consent=new CheckBox(),record=new CheckBox();
    readonly Playback player=new Playback();
    readonly string[] codes=Options.Codes;
    List<Entry> all;
    Entry active;
    bool changing,dirty,busy;
    volatile bool ending,loadingEngine;
    readonly ComboBox mode=new ComboBox(),first=new ComboBox(),second=new ComboBox();
    readonly Label roster=new Label(),liveHeader=new Label();
    readonly int[] turns=new int[9];
    readonly string[] latest=new string[9];
    void ShowVoices(bool on){
        items.Visible=query.Visible=remove.Visible=!on;
        roster.Visible=on;
        liveHeader.Text=on?"LIVE    /    SPEAKERS":"LIBRARY    /    SEARCH";
        if(!on)return;
        Array.Clear(turns,0,turns.Length);
        roster.Text=mode.SelectedIndex==2?"Speaker tags off":"Waiting for a complete turn…";
    }
    void CountTurn(int id,string language){
        turns[id]++;latest[id]=language;
        var lines=new List<string>();
        for(int i=1;i<=9;i++){
            int n=i%9;if(turns[n]==0)continue;
            lines.Add((n==0?"Unassigned":"Speaker "+n)+"   ·   "+turns[n]+"   ·   "+latest[n]);
        }
        roster.Text="Turns and latest language\r\n\r\n"+string.Join("\r\n\r\n",lines.ToArray())+"\r\n\r\nEdit labels after stopping.";
    }
    readonly Button labels=new Button(),timeline=new Button(),vocabulary=new Button();
    readonly TurnVocabulary hints=new TurnVocabulary();
    CallClock callClock;
    Action<string> captureFault;
    System.Diagnostics.Stopwatch captureClock;
    long ElapsedSamples(){return captureClock==null?0:captureClock.ElapsedMilliseconds*16;}
    void GoToTurn(){
        if(active==null||busy)return;
        var field=english.Focused&&TurnTags.Tag.IsMatch(english.Text)?english:TurnTags.Tag.IsMatch(source.Text)?source:english;
        if(!TurnTags.Tag.IsMatch(field.Text)){state.Text="No speaker timestamps in this transcript.";return;}
        using(var f=new TurnBrowser(field.Text,player.Attached)){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            var other=field==source?english:source;
            var match=TurnIndex.Partner(field.Text,other.Text,f.Selected);
            if(match!=null){other.Select(match.Index,match.Length);other.ScrollToCaret();}
            field.Focus();field.Select(f.Selected.Index,f.Selected.Length);field.ScrollToCaret();
            if(f.Listen)player.PlayFrom(f.Selected.Seconds*32000);
        }
    }
    readonly List<IWaveIn> inputs=new List<IWaveIn>();
    void EditLabels(){
        if(active==null||busy)return;
        if(!TurnTags.Tag.IsMatch(source.Text)&&!TurnTags.Tag.IsMatch(english.Text)){state.Text="Choose a conversation with speaker tags.";return;}
        using(var f=new SpeakerLabels(source.Text,english.Text)){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            source.Text=f.Original;english.Text=f.English;state.Text="Review speaker labels, then save edits.";
        }
    }
    readonly Timer meter=new Timer{Interval=130};
    readonly ProgressBar volume=new ProgressBar();
    volatile int level;
    void Add(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void Caption(string text,int x,int y,int w){Add(new Label{Text=text,ForeColor=soft},x,y,w,25);}
    void Field(TextBox c,int x,int y,int w,int h,string name){
        c.AccessibleName=name;c.Multiline=h>35;c.MaxLength=0;c.BackColor=panel;c.ForeColor=Brand.Cream;c.BorderStyle=BorderStyle.FixedSingle;
        if(c.Multiline){c.ScrollBars=ScrollBars.Vertical;c.Font=Own(new Font("Segoe UI",12));}
        Add(c,x,y,w,h);
    }
    void Btn(Button b,string text,int x,int y,int w,Action click,bool main=false){
        b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        b.BackColor=main?mint:panel;b.ForeColor=main?BackColor:Brand.Cream;
        b.Click+=delegate{click();};Add(b,x,y,w,34);
    }
    public Desk(Archive archive,Options opts,bool live){
        Own(meter);store=archive;options=opts;all=store.Load(true);
        Text="StenoFox   /   Conversations and translation";BackColor=Brand.Plum;ForeColor=Brand.Cream;
        Font=Own(new Font("Segoe UI",10));ClientSize=new Size(960,676);AutoScroll=true;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        liveHeader.ForeColor=soft;liveHeader.Text="LIBRARY    /    SEARCH";Add(Brand.Logo(),20,8,36,36);Add(liveHeader,66,17,200,26);
        roster.BackColor=panel;roster.ForeColor=mint;roster.Padding=new Padding(12);roster.Visible=false;Add(roster,20,51,246,555);
        Field(query,20,51,246,26,"Search text, title, speaker or contact");query.MaxLength=500;
        items.BackColor=panel;items.ForeColor=Brand.Cream;items.BorderStyle=BorderStyle.None;items.IntegralHeight=false;items.ItemHeight=30;
        items.DrawMode=DrawMode.OwnerDrawFixed;items.DrawItem+=(o,e)=>{
            if(e.Index<0)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(selected?Brand.Selected:panel))e.Graphics.FillRectangle(b,e.Bounds);
            TextRenderer.DrawText(e.Graphics,items.Items[e.Index].ToString(),e.Font,e.Bounds,selected?mint:Brand.Cream,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        Add(items,20,88,246,475);
        Btn(labels,"Edit speakers",598,576,160,EditLabels);
        Btn(timeline,"Timeline",768,576,170,GoToTurn);
        Btn(vocabulary,"Vocabulary",536,225,115,()=>{using(var f=new VocabularyDialog(hints,mode.SelectedIndex==1||mode.SelectedIndex==4?2:options.SpeakerLimit))f.ShowDialog(this);});
        foreach(var c in new[]{mode,first,second}){c.DropDownStyle=ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;c.DropDownWidth=350;}
        mode.Items.AddRange(Options.Modes);
        mode.AccessibleName="Conversation mode";first.AccessibleName="Microphone or input one";second.AccessibleName="Input two";
        first.Items.Add("Windows default");
        for(int i=0;i<WaveIn.DeviceCount;i++){
            string device=(i+1)+"  "+WaveIn.GetCapabilities(i).ProductName;
            first.Items.Add(device);second.Items.Add(device);
        }
        var devices=Options.Devices();
        first.SelectedIndex=devices.IndexOf(opts.ConversationInput==""?opts.Mic:opts.ConversationInput);
        if(second.Items.Count>0)second.SelectedIndex=second.Items.Count>1&&first.SelectedIndex<=1?1:0;
        mode.SelectedIndexChanged+=delegate{
            second.Enabled=mode.SelectedIndex==1;first.Enabled=mode.SelectedIndex!=3;
            if(second.Enabled&&first.SelectedIndex==0&&first.Items.Count>1)first.SelectedIndex=1;
            vocabulary.Enabled=mode.SelectedIndex!=2;state.Text=second.Enabled?"Use separate, isolated inputs for each speaker.":mode.SelectedIndex==0?"Pause between turns. Speaker ? means uncertain.":mode.SelectedIndex==3?"Captures Windows default playback audio.":mode.SelectedIndex==4?"Speaker 1 = microphone; Speaker 2 = system audio.":"Translate without speaker tags.";
        };
        mode.SelectedIndex=opts.ConversationMode;
        if(opts.SecondInput!="")second.SelectedIndex=Math.Max(-1,devices.IndexOf(opts.SecondInput)-1);
        Add(mode,292,84,227,30);Add(first,529,84,199,30);Add(second,738,84,200,30);
        Btn(remove,"Delete selected",20,576,246,Delete);
        Caption("SPOKEN LANGUAGE",292,21,180);Caption("TRANSLATE TO",536,21,156);
        lang.DropDownStyle=ComboBoxStyle.DropDownList;lang.FlatStyle=FlatStyle.Flat;
        lang.Items.AddRange(Options.Languages);
        lang.SelectedIndex=Math.Max(0,Array.IndexOf(codes,opts.Spoken));Add(lang,292,49,223,28);
        Add(new Label{Text="English   ·   Offline",ForeColor=mint},536,52,158,27);
        Btn(start,"Start listening",728,44,210,StartOrStop,true);
        consent.Text="I have permission to save this transcript.";Add(consent,292,120,445,26);
        record.Text="Record audio";Add(record,755,120,180,26);
        record.CheckedChanged+=delegate{
            consent.Checked=false;
            consent.Text=record.Checked?"I have permission to save the transcript and audio.":"I have permission to save this transcript.";
        };
        Add(player,292,622,646,35);player.Link(english);player.Link(source);
        Add(volume,292,152,646,6);state.ForeColor=mint;Add(state,292,163,646,28);
        Field(title,292,192,404,26,"Transcript title");
        Add(meta,706,194,232,26);
        Caption("ENGLISH    /    AUTOMATIC",292,237,348);Btn(new Button(),"Copy English",786,226,152,()=>Copy(english));
        Field(english,292,267,646,110,"English translation");
        Caption("ORIGINAL TRANSCRIPT",292,399,326);Btn(new Button(),"Copy original",786,388,152,()=>Copy(source));
        Field(source,292,430,646,133,"Original transcript");
        Btn(save,"Save edits",292,576,146,()=>SaveChanges(),true);
        Btn(new Button(),"Copy both",448,576,132,()=>Copy(null));
        
        foreach(var field in new[]{source,title,english})field.TextChanged+=delegate{if(!changing&&!busy&&active!=null){dirty=true;save.Enabled=true;}};
        query.TextChanged+=delegate{Filter();};
        items.SelectedIndexChanged+=delegate{
            if(changing||busy||items.SelectedItem==null)return;
            var row=(Entry)items.SelectedItem;
            if(!LeaveEntry()){changing=true;items.SelectedItem=active;changing=false;return;}
            LoadEntry(row);
        };
        meter.Tick+=delegate{volume.Value=level;level=0;var c=callClock;if(c!=null&&!ending)try{lock(c)c.Idle(ElapsedSamples());}catch(Exception ex){if(captureFault!=null)captureFault(ex.Message);}};
        FormClosing+=(o,e)=>{
            if(busy){e.Cancel=true;End();return;}
            if(!LeaveEntry()){e.Cancel=true;return;}
            searchVersion++;meter.Stop();
        };
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Filter();LoadEntry(live||all.Count==0?null:all[0]);
        if(store.Errors>0)state.Text=store.Errors+" unreadable entries skipped.";
    }
    volatile int searchVersion;
    async void Filter(){
        int version=++searchVersion;
        string term=query.Text.Trim();
        List<Entry> rows=all;
        if(term!=""){
            await Task.Delay(250);
            if(version!=searchVersion||IsDisposed)return;
            var snapshot=all.ToArray();
            rows=await Task.Run(()=>{
                var results=new List<Entry>();
                SearchPlan plan;PersonalBook contacts=null;try{plan=new SearchPlan(term);}catch{return results;}
                try{contacts=store.Book();}catch{}
                foreach(var e in snapshot){
                    if(version!=searchVersion)break;
                    if(store.Search(e,plan,contacts))results.Add(e);
                }
                return results;
            });
            if(version!=searchVersion||IsDisposed)return;
        }
        changing=true;items.BeginUpdate();items.Items.Clear();
        foreach(var row in rows)items.Items.Add(row);
        if(active!=null&&items.Items.Contains(active))items.SelectedItem=active;
        items.EndUpdate();changing=false;
    }
    void LoadEntry(Entry row){
        if(row!=null&&row.Header){
            try{store.Open(row);}
            catch(Exception ex){state.Text="Could not read transcript: "+ex.Message;row=null;}
        }
        if(active!=null&&active!=row&&all.Contains(active))active.Unload();
        changing=true;active=row;dirty=false;player.Attach(store,busy?null:row);
        items.SelectedIndex=row==null?-1:items.Items.IndexOf(row);
        title.Text=row==null?"":row.Title;source.Text=row==null?"":row.Source;english.Text=row==null?"":row.English;
        meta.Text=row==null?"":row.Language+"   ·   "+row.When.ToLocalTime().ToString("g");
        source.ReadOnly=title.ReadOnly=row==null||busy;english.ReadOnly=source.ReadOnly||!row.Conversation;
        labels.Enabled=row!=null&&row.Conversation&&!busy;timeline.Enabled=labels.Enabled;vocabulary.Enabled=!busy&&mode.SelectedIndex!=2;remove.Enabled=row!=null&&!busy;save.Enabled=false;
        state.Text=row==null?"Pause between turns on a shared mic. Speaker ? means uncertain.":row.Conversation?"Saved conversation   ·   Edit either side below":"Saved dictation   ·   Edit the original below";
        if(player.Attached&&row.Conversation)state.Text="Double-click a timestamp to play from that turn.";
        changing=false;
    }
    bool SaveChanges(){
        if(!dirty||active==null)return true;
        active.Title=title.Text.Trim();active.Source=source.Text;active.English=english.Text;
        try{store.SaveEdit(active);dirty=save.Enabled=false;Filter();state.Text="Changes saved locally.";return true;}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save");return false;}
    }
    bool LeaveEntry(){return !dirty||SaveChanges();}
    void Copy(TextBox field){
        string text=field==null?(english.Text+"\r\n\r\n"+source.Text).Trim():field.Text;
        if(text==""){state.Text="No text to copy yet.";return;}
        try{Clipboard.SetText(text);state.Text="Copied to clipboard.";}catch{state.Text="Clipboard busy. Try again.";}
    }
    void Delete(){
        if(active==null||MessageBox.Show("Move this transcript and any attached audio to Recovery for "+store.RecoveryDays+" days?","StenoFox",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        if(!LeaveEntry())return;
        try{player.StopAudio();store.Trash(active);all.Remove(active);LoadEntry(null);Filter();}
        catch(Exception e){MessageBox.Show(e.Message);}
    }
    static void AppendLine(TextBox box,string phrase){
        if(string.IsNullOrWhiteSpace(phrase))return;
        box.AppendText((box.TextLength>0?Environment.NewLine:"")+phrase.Trim());
        box.ScrollToCaret();
    }
    AudioPipe currentPipe;
    void End(){
        if(ending)return;
        ending=true;start.Enabled=false;state.Text="Finishing queued phrases…";
        foreach(var mic in inputs)try{mic.StopRecording();}catch(Exception ex){if(currentPipe!=null)currentPipe.Complete();state.Text=ex.Message;}
    }
    async void StartOrStop(){
        if(busy){End();return;}
        if(!consent.Checked){state.Text="Confirm permission before starting.";consent.Focus();return;}
        if(!LeaveEntry())return;
        if(mode.SelectedIndex!=3&&first.SelectedIndex<0){state.Text="Choose an available input before recording.";return;}
        int choice=mode.SelectedIndex;
        int[] devices=choice==1?new[]{first.SelectedIndex-1,second.SelectedIndex}:choice==3?new[]{-2}:choice==4?new[]{first.SelectedIndex-1,-2}:new[]{first.SelectedIndex-1};
        if(choice==1&&(devices[0]<0||devices[1]<0||devices[0]==devices[1])){
            state.Text="Choose two distinct input devices by name.";return;
        }
        mode.Enabled=first.Enabled=second.Enabled=false;
        record.Enabled=false;ShowVoices(true);busy=true;ending=false;query.Enabled=items.Enabled=lang.Enabled=consent.Enabled=false;
        string code=codes[lang.SelectedIndex];
        var row=new Entry{Conversation=true,Language=code};
        var tape=record.Checked?store.Record(row,devices.Length):null;
        LoadEntry(row);state.Text="Loading the offline model…";start.Text="Stop";start.BackColor=Color.LightSalmon;
        string failure=null;
        captureFault=message=>{failure=message;End();};
        InferenceClient engine=null;VoiceMap map=null;
        var queue=currentPipe=new AudioPipe(options.QueueSeconds*1000/80*devices.Length,2560);
        try{
            if(!IsProcessorFeaturePresent(40))throw new Exception("Offline translation requires an AVX2-capable PC.");
            // Session overrides do not change saved defaults.
            string root=Application.StartupPath;
            loadingEngine=true;
            engine=await Task.Run(()=>new InferenceClient(root,LanguageSupport.Refinement(root,options.ConversationModel),options.Threads,false,options.Backend,()=>loadingEngine&&ending));
            loadingEngine=false;
            if(engine.Fallback!="")state.Text=engine.Fallback;
            if(!ending&&(choice==0||choice==3))try{map=await Task.Run(()=>new VoiceMap(root,options.SpeakerLimit,options.MatchStyle));}
            catch(Exception){state.Text="Voice model unavailable; using unassigned speaker tags."; }
            if(!ending){
                int remaining=devices.Length;
                for(int i=0;i<devices.Length;i++){
                    int track=i;
                    bool loop=devices[i]==-2;
                    IWaveIn mic=loop?(IWaveIn)new WasapiLoopbackCapture():new WaveInEvent{DeviceNumber=devices[i],WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=80,NumberOfBuffers=5};
                    inputs.Add(mic);
                    Action<byte[],int> push=(b,n)=>{
                        if(currentPipe!=queue)return;
                        int peak=0;for(int j=0;j+1<n;j+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(b,j)));
                        level=Math.Max(level,Math.Min(100,(int)Math.Sqrt(peak)));
                        if(!queue.Write(b,n,track)&&System.Threading.Interlocked.CompareExchange(ref failure,"Transcription fell behind. Recording stopped.",null)==null)
                            BeginInvoke((Action)delegate{if(currentPipe==queue)End();});
                    };
                    if(loop){
                        var format=mic.WaveFormat;
                        bool ieee=format.Encoding==WaveFormatEncoding.IeeeFloat;
                        if(format.Encoding==WaveFormatEncoding.Extensible){
                            var ext=(WaveFormatExtensible)format;
                            ieee=ext.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71");
                            if(!ieee&&ext.SubFormat!=new Guid("00000001-0000-0010-8000-00aa00389b71"))throw new NotSupportedException("Unsupported output audio format.");
                        }else if(!ieee&&format.Encoding!=WaveFormatEncoding.Pcm)throw new NotSupportedException("Unsupported output audio format.");
                        var converter=new CallResampler(format.SampleRate,format.Channels,format.BitsPerSample,ieee);
                        var clock=callClock=new CallClock(push);
                        mic.DataAvailable+=(o,e)=>{
                            try{lock(clock){clock.Before(ElapsedSamples(),(long)e.BytesRecorded/format.BlockAlign*16000/format.SampleRate);converter.Push(e.Buffer,e.BytesRecorded,clock.Data);}}
                            catch(Exception ex){if(System.Threading.Interlocked.CompareExchange(ref failure,ex.Message,null)==null)BeginInvoke((Action)delegate{if(currentPipe==queue)End();});}
                        };
                    }else mic.DataAvailable+=(o,e)=>push(e.Buffer,e.BytesRecorded);
                    mic.RecordingStopped+=(o,e)=>{
                        if(queue!=currentPipe)return;
                        if(e.Exception!=null)failure=e.Exception.Message;
                        if(loop&&callClock!=null)try{lock(callClock){callClock.Gap(ElapsedSamples());callClock.Flush();}}catch(Exception ex){failure=ex.Message;}
                        if(System.Threading.Interlocked.Decrement(ref remaining)==0)queue.Complete();
                        if(!ending){if(failure==null)failure="An input stopped unexpectedly.";BeginInvoke((Action)delegate{if(currentPipe==queue)End();});}
                    };
                }
                captureClock=System.Diagnostics.Stopwatch.StartNew();
                foreach(var input in inputs)input.StartRecording();
                meter.Start();if(tape!=null){record.Text="● REC audio";record.ForeColor=Color.LightSalmon;}state.Text=choice==4?"Listening · microphone + Windows playback":choice==3?"Listening · Windows playback":choice==1?"Listening on two inputs · Speaker 1 and Speaker 2":"Listening · Pause briefly between turns.";
                await Task.Run(()=>{
                    var chunks=new Phrases[devices.Length];
                    var languages=new HashSet<string>();
                    var detectors=new NeuralSpeech[devices.Length];
                    try{
                    for(int i=0;i<devices.Length;i++){
                        int track=i;
                        var part=chunks[i]=new Phrases(options.TurnLength,options.TurnPause,options.Gate,options.MinimumVoice);
                        part.Neural=detectors[i]=new NeuralSpeech(root,options.NeuralVad,options.Gate);
                        if(part.Neural.Requested&&!part.Neural.Active)Invoke((Action)(()=>state.Text="Silero unavailable · using RMS detection"));
                        part.Emit=(audio,count)=>{
                            int who=track+1;
                            if(choice==0||choice==3){
                                who=0;
                                if(map!=null)try{who=map.Identify(audio,count);}catch{map.Dispose();map=null;}
                            }
                            string prompt=choice==2?"":hints.Get(who);
                            string original=engine.Run(audio,code,false,count,prompt);
                            string from=ConversationDecode.Language(code,engine.Language);
                            if(original=="")return;
                            float score=engine.Confidence;
                            string label=choice==4?(track==0?"Microphone":"System audio"):"";
                            string tag=choice==2?"":TurnTags.Prefix(part.StartSample,who,from,label);
                            languages.Add(from);
                            // Recover original text before translating; keep both sides aligned even on failure.
                            Invoke((Action)delegate{
                                if(choice!=2)CountTurn(who,from);
                                row.Language=(languages.Count>1?"Mixed":from)+" → en";
                                if(row.Title=="")row.Title=original.Substring(0,Math.Min(36,original.Length));
                                row.Append(tag+original,false);AppendLine(source,tag+original);
                                meta.Text=row.Language;title.Text=row.Title;
                                state.Text=ending?"Finishing…":"Transcribing   ·   "+from+(options.ConfidenceHints&&ConfidenceScore.Low(score,options.ConfidenceFloor)?"   ·   Check last phrase":"")+((choice==0||choice==3)&&who==0?"   ·   Speaker unassigned":"");
                            });
                            store.Checkpoint(row,"Interrupted");
                            Exception translateError;
                            string translated=ConversationDecode.English(original,from,language=>engine.Run(audio,language,true,count),out translateError);
                            Invoke((Action)delegate{row.Append(tag+translated,true);AppendLine(english,tag+translated);});
                            store.Save(row);
                            if(translateError==null)store.ClearPoint(row.Id,"Interrupted");
                            if(translateError!=null)throw translateError;
                        };
                    }
                    queue.DrainTracks((track,data)=>{if(tape!=null)tape.Add(track,data);chunks[track].Add(data);});
                    foreach(var chunk in chunks)chunk.Flush();
                    }finally{foreach(var detector in detectors)if(detector!=null)detector.Dispose();}
                });
            }
        }catch(OperationCanceledException){if(!ending)failure="Inference cancelled.";}
        catch(Exception e){failure=e.Message;}
        finally{
            loadingEngine=false;
            currentPipe=null;callClock=null;captureClock=null;captureFault=null;queue.Dispose();
            foreach(var input in inputs)try{input.Dispose();}catch(Exception ex){failure=ex.Message;}
            inputs.Clear();if(map!=null)map.Dispose();
            mode.Enabled=true;first.Enabled=choice!=3;second.Enabled=choice==1;
            if(engine!=null)engine.Dispose();
            meter.Stop();volume.Value=0;consent.Checked=false;
            ShowVoices(false);busy=false;start.Text="Start listening";start.BackColor=mint;
            query.Enabled=items.Enabled=lang.Enabled=consent.Enabled=start.Enabled=true;
            record.Checked=false;record.Enabled=true;record.Text="Record audio";record.ForeColor=ForeColor;
            if(row.Title==""&&tape!=null&&tape.Received)row.Title="Conversation recording";
            if(row.Title!=""){
                bool saved=false;
                try{store.Save(row);saved=true;if(failure==null)store.ClearPoint(row.Id,"Interrupted");}catch(Exception ex){failure="Save failed. Copy the text. "+ex.Message;}
                if(tape!=null){
                    tape.Finish(saved);
                    if(tape.Error!=null||!saved)failure=(failure??"")+" Audio was not saved. "+tape.Error;
                }
                all.Insert(0,row);query.Clear();Filter();LoadEntry(row);
                if(!saved)dirty=save.Enabled=true;
            }else{LoadEntry(null);state.Text="No speech captured.";}
            if(failure!=null){state.Text="Stopped. Review any partial results.";MessageBox.Show(failure,"StenoFox translation");}
        }
    }
}
