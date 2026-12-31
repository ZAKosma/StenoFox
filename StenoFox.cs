using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using NAudio.Wave;
using System.Collections.Concurrent;
using System.Threading.Tasks;

partial class StenoFox : Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static bool Down(int key){return GetAsyncKeyState(key)<0;}
    [STAThread] static void Main(){
        bool created;
        using(var mutex=new System.Threading.Mutex(true,@"Local\VoxKeyTray",out created)){
            if(!created){MessageBox.Show("Quit the running copy of StenoFox first.");return;}
            SetProcessDPIAware();Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            AppDomain.CurrentDomain.UnhandledException+=delegate(object o,UnhandledExceptionEventArgs e){Diagnostics.Write("unhandled",e.ExceptionObject as Exception);};
            Diagnostics.Write("start",null);
            try {
                using(var app=new StenoFox()){
                    app.Init();Application.Run();
                }
            }catch(Exception ex){Diagnostics.Write("fatal-ui",ex);MessageBox.Show(ex.Message,"StenoFox");}finally{Diagnostics.Write("exit",null);}
        }
    }
    readonly NotifyIcon tray=new NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)};
    readonly Timer pulse=new Timer{Interval=30};

    readonly int[] levels=new int[24];
    Decoder decoder;
    WaveInEvent mic;
    Options opts=new Options();
    Options sessionOptions;
    string sessionProfile="";
    Options ActiveOptions{get{return sessionOptions??opts;}}
    Target target;
    Session session;
    Vocabulary vocab;
    TextPolish polish;
    float lastConfidence=-1;
    bool stopping, dialog, bound;
    volatile bool cancel;
    volatile int level;
    [DllImport("kernel32.dll")] static extern bool IsProcessorFeaturePresent(uint feature);
    string draft="",progress="";
    bool retryBound,processing;
    const string RetryKey="Ctrl + Shift + F8";
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get { var cp=base.CreateParams; cp.ExStyle |= 0x08000000|0x80|0x80000; return cp; }
    }
    void Notice(string msg){tray.ShowBalloonTip(4000,"StenoFox",msg,ToolTipIcon.Info);}
    void ApplyRuntime(){
        if(!opts.KeepDictation||opts.RecordDictation)recordNext=false;
        archive.EditCopies=opts.EditCopies;archive.RecoveryDays=opts.RecoveryDays;archive.SaveMs=opts.SaveMs;
        TopMost=opts.AlwaysOnTop;
        idle.Stop();idle.Interval=Math.Max(1,opts.CacheSeconds)*1000;
        if(decoder!=null&&session==null){if(opts.CacheSeconds==0)ReleaseDecoder();else idle.Start();}
    }
    bool Bind(Options next){
        if(bound)UnregisterHotKey(Handle,1);
        if(!RegisterHotKey(Handle,1,0x4000|Interaction.Mods(next.Key),(uint)next.Code)){
            bound=RegisterHotKey(Handle,1,0x4000|Interaction.Mods(opts.Key),(uint)opts.Code);
            MessageBox.Show("This shortcut is in use. Choose another on the Dictation page.","StenoFox");
            return false;
        }
        if(opts.DictationCode!=next.DictationCode||opts.DictationModel!=next.DictationModel){ReleaseDecoder();personal=null;}
        bound=true;opts=next;opts.Sync(true);ApplyRuntime();
        tray.Text="StenoFox  ·  "+opts.Key+"  ·  "+LanguageSupport.Name(opts.DictationCode);
        return true;
    }
    Settings preferences;
    bool settingsDraft,recordNext;
    Tape tape;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    bool InPreferences(){return preferences!=null&&preferences.Handle==GetForegroundWindow();}
    void Configure(bool wizard){
        if(dialog||session!=null)return;
        if(preferences!=null){preferences.WindowState=FormWindowState.Normal;preferences.Activate();return;}
        try{
            if(wizard){
                dialog=true;Hide();
                try{using(var f=new Settings(opts,true,Bind))f.ShowDialog();}
                finally{dialog=false;Place();}
                return;
            }
            var view=new Settings(opts,false,Bind,Train);
            preferences=view;
            view.FormClosed+=delegate{preferences=null;if(session==null&&!dialog&&!released)Place();};
            view.Show();
        }catch(Exception e){preferences=null;MessageBox.Show(e.Message);}
    }
    void ChooseLanguage(string code){
        if(session!=null||dialog||draft!=""||preferences!=null)return;
        if(!LanguageSupport.Installed(Application.StartupPath,code,code==opts.DictationCode?opts.DictationModel:"")){Notice("Install the "+LanguageSupport.Name(code)+" model first.");return;}
        var next=opts.Copy();next.DictationCode=code;next.DictationModel=LanguageSupport.Live(code,code==opts.DictationCode?opts.DictationModel:"").Id;if(Bind(next))Place();
    }
    void OpenModels(){
        if(dialog||session!=null||preferences!=null||draft!="")return;
        dialog=true;Hide();ReleaseDecoder();
        try{using(var form=new ModelManager(opts,Application.StartupPath)){if(form.ShowDialog()==DialogResult.OK)Bind(form.Selection);}}catch(Exception e){Notice(e.Message);}
        finally{dialog=false;Place();}
    }
    void Init(){
        Text="StenoFox";Icon=tray.Icon;
        opts.Sync(false);
        // Carry forward explicit startup opt-in only for the legacy executable.
        try{
            using(var run=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
                string old=run==null?null:run.GetValue("VoxKey") as string;
                if(old!=null&&string.Equals(System.IO.Path.GetFileName(old.Trim('"')),"VoxKey.exe",StringComparison.OrdinalIgnoreCase)){
                    if(run.GetValue("StenoFox")==null)run.SetValue("StenoFox","\""+Application.ExecutablePath+"\"");
                    run.DeleteValue("VoxKey",false);
                }
            }
        }catch(Exception){MessageBox.Show("Check the startup option under General. The old startup entry could not be updated.","StenoFox");}
        idle.Tick+=delegate{ReleaseDecoder();};
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;ApplyRuntime();
        DoubleBuffered=true;StartPosition=FormStartPosition.Manual;
        BackColor=Brand.Plum;Opacity=.96;
        using(var g=CreateGraphics())scale=g.DpiX/96f;
        var menu=new ContextMenuStrip();
        var once=new ToolStripMenuItem("Record next dictation");
        menu.Items.Add(once);
        once.Click+=delegate{recordNext=!recordNext;Invalidate();};
        var languageMenu=new ToolStripMenuItem("Dictation language");
        foreach(string lang in LanguageSupport.Codes){string code=lang;var item=new ToolStripMenuItem(LanguageSupport.Name(code)){Tag=code};item.Click+=delegate{ChooseLanguage(code);};languageMenu.DropDownItems.Add(item);}
        menu.Items.Add(languageMenu);
        var modelMenu=menu.Items.Add("Speech models",null,delegate{OpenModels();});
        var translate=menu.Items.Add("Conversations && translation",null,delegate{OpenDesk(true);});
        var library=menu.Items.Add("Transcript library",null,delegate{OpenDesk(false);});
        menu.Items.Add(new ToolStripSeparator());
        var rescue=menu.Items.Add("Recovery",null,delegate{OpenRecovery();});
        var dictionary=menu.Items.Add("Personal dictionary",null,delegate{DirectoryView(0);});
        var contacts=menu.Items.Add("Contacts",null,delegate{DirectoryView(1);});
        var insights=menu.Items.Add("Word usage",null,delegate{DirectoryView(2);});
        var trainer=menu.Items.Add("My pronunciation",null,delegate{Train(opts.Mic,opts.DictationCode);});
        var productivityMenu=menu.Items.Add("Productivity profiles && shortcuts",null,delegate{OpenProductivity();});
        var setup=menu.Items.Add("Settings",null,delegate{Configure(false);});
        var diagnostic=menu.Items.Add("Diagnostics",null,delegate{using(var f=new DiagnosticsWindow())f.ShowDialog();});
        var guide=menu.Items.Add("Run setup again",null,delegate{Configure(true);});
        var reset=menu.Items.Add("Show and center bar",null,delegate{opts.X=opts.Y=int.MinValue;opts.HideIdle=false;opts.Sync(true);Place();});
        var review=menu.Items.Add("Review unsent text",null,delegate{Review();});
        var stop=menu.Items.Add("Stop dictation",null,delegate{Stop(false);});
        menu.Items.Add(new ToolStripSeparator());
        var quit=menu.Items.Add("Quit StenoFox",null,delegate{
            if(preferences!=null)preferences.Close();Application.ExitThread();
        });
        menu.Opening+=delegate{
            languageMenu.Enabled=session==null&&!dialog&&draft==""&&preferences==null;
            foreach(ToolStripMenuItem item in languageMenu.DropDownItems){string code=(string)item.Tag;item.Checked=opts.DictationCode==code;item.Text=LanguageSupport.Name(code)+(LanguageSupport.Installed(Application.StartupPath,code,code==opts.DictationCode?opts.DictationModel:"")?"":" · not installed");}
            modelMenu.Enabled=session==null&&!dialog&&draft==""&&preferences==null;
            once.Checked=opts.RecordDictation||recordNext;
            once.Text=!opts.KeepDictation?"Recording requires dictation history":opts.RecordDictation?"Recording all dictations · Settings > Audio":"Record next dictation";
            once.Enabled=opts.KeepDictation&&!opts.RecordDictation&&session==null&&!dialog;
            productivityMenu.Enabled=dictionary.Enabled=contacts.Enabled=insights.Enabled=trainer.Enabled=rescue.Enabled=translate.Enabled=library.Enabled=reset.Enabled=guide.Enabled=setup.Enabled=quit.Enabled=session==null&&!dialog;
            diagnostic.Enabled=session==null&&!dialog;
            stop.Enabled=session!=null&&!stopping;
            review.Enabled=draft!=""&&setup.Enabled;
        };
        tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.MouseClick+=delegate(object o,MouseEventArgs e){
            if(e.Button==MouseButtons.Left){if(session!=null)Stop(false);else Configure(false);}
        };
        pulse.Tick+=delegate{
            Point(false);
            if(Interaction.ReleaseStops(opts.Hold,clicked)&&!Down(opts.Code))Stop(false);
            Array.Copy(levels,1,levels,0,levels.Length-1);
            levels[levels.Length-1]=level;
            Invalidate();
        };
        BeginInvoke((Action)delegate{
            if(!opts.Ready)Configure(true);
            else if(!Bind(opts))Configure(false);
            else Place();
            if(!opts.HistoryNotice&&opts.KeepDictation){
                MessageBox.Show("Dictation history includes temporary recovery copies, even for cancelled text. Turn it off under General. Translation history is separate. Audio saving is optional under Audio.","StenoFox   /   Transcript library");
                opts.HistoryNotice=true;opts.Sync(true);
            }
            try{archive.ClearUnfinishedAudio();}catch(Exception e){Notice("Could not clear interrupted audio. "+e.Message);}
            CheckStartup();
        });
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
        if(m.Msg==0x312){
            if(dialog)return;
            if(m.WParam.ToInt32()==3){if(session==null&&draft!="")InsertDraft();return;}
            if(m.WParam.ToInt32()==2)Stop(true);
            else if(session!=null){if(clicked||!opts.Hold)Stop(false);}
            else if(draft!="")Review();
            else StartSession(false);
            return;
        }
        base.WndProc(ref m);
    }
    void OpenProductivity(){
        if(session!=null||dialog)return;dialog=true;Hide();
        try{using(var f=new ProductivityWindow(archive))f.ShowDialog();}
        catch(Exception e){Notice(e.Message);}finally{dialog=false;Place();}
    }
    void StartSession(bool click){
        clicked=click;message="";
        if(!LanguageSupport.Installed(Application.StartupPath,opts.DictationCode,opts.DictationModel)){Notice(LanguageSupport.Name(opts.DictationCode)+" speech model missing. Open Speech models from the tray to install it.");return;}
        try{
            settingsDraft=InPreferences();
            var run=opts.Copy();string app=settingsDraft?"":Target.CurrentApp();AppProfile profile=null;
            var shortcutMap=new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            try{var productivity=archive.Productivity();profile=productivity.Profile(app);shortcutMap=productivity.ExpansionMap();if(profile!=null)run=profile.Apply(run);}
            catch(Exception ex){Notice("Productivity preferences unavailable. "+ex.Message);}
            sessionOptions=run;sessionProfile=profile==null?"":profile.App;
            target=settingsDraft||run.InsertMethod==2?null:new Target(run.InsertMethod);
            if(profile!=null&&target!=null&&!string.Equals(target.App,app,StringComparison.OrdinalIgnoreCase)){sessionOptions=null;sessionProfile="";target=null;Notice("App focus changed. Start again.");return;}
            if(target!=null&&!target.Safe()){sessionOptions=null;sessionProfile="";target=null;message="Select a text field";Invalidate();Notice("Focus a supported text field first.");return;}
            int device=Options.Devices().IndexOf(run.Mic)-1;
            if(device< -1)throw new Exception("Selected microphone unavailable. Choose another in Settings.");
            string spellings="";
            try{if(run.UseBook)spellings=archive.Book().Rules();}catch(Exception ex){Notice("Personal spellings unavailable. "+ex.Message);}
            vocab=new Vocabulary(spellings+"\n"+(run.UseRules?run.Rules:"")+"\n"+(profile==null?"":profile.Replacements()));
            polish=new TextPolish(run.DictationCode,run.TextFormat,run.SpokenPunctuation);
            string hint=run.ContextBias?ContextHint.Build(run.ContextTerms,vocab.Terms):"";
            lastConfidence=-1;
            if(personal==null){
                try{personal=VoiceStore.Read(run.DictationCode);}
                catch(Exception ex){personal=new VoiceSamples();Notice("Pronunciation profile unavailable. "+ex.Message);}
            }
            var voice=personal.Enabled&&personal.Terms.Count>0?new VoiceWindow():null;
            dictation=new Entry{Language=run.DictationCode};pendingLanguage=dictation.Language;
            safety=run.KeepDictation?new SafetyText():null;
            pendingId=run.KeepDictation?dictation.Id:null;
            faultShown=pointDirty=false;lastPoint.Reset();
            if(preferences!=null)preferences.Recording(true);
            session=new Session{Buffered=settingsDraft||run.InsertMethod==2||(click&&run.ClickBuffer)||run.Buffer||Interaction.ReleaseStops(run.Hold,clicked)};
            cancel=stopping=processing=false;progress="";
            bool edit=session.Buffered&&(run.Commands||run.WhisperFinal||run.TextFormat!=0||run.SpokenPunctuation||shortcutMap.Count>0);
            bool parakeet=run.FinalModel==Parakeet.Id;
            bool refine=edit&&run.WhisperFinal&&(parakeet?Parakeet.Installed(Parakeet.Folder):IsProcessorFeaturePresent(40));
            string modelPath=parakeet?Parakeet.Folder:LanguageSupport.Refinement(Application.StartupPath,run.FinalModel);
            if(refine&&!parakeet&&!System.IO.File.Exists(modelPath))refine=false;
            string fallback=edit&&run.WhisperFinal&&!refine?(parakeet?"Parakeet model missing. Using live text.":"Whisper model or AVX2 unavailable. Using live text."):"";
            idle.Stop();
            var q=pipe=new AudioPipe(1000*run.DictationQueue/run.Frame,run.Frame*32);
            mic=new WaveInEvent{DeviceNumber=device,WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=run.Frame,NumberOfBuffers=4};
            Exception error=null;
            mic.DataAvailable+=(o,e)=>{

                if(!q.Write(e.Buffer,e.BytesRecorded)&&error==null){
                    error=new Exception("Recognition fell behind. Try Economy mode.");
                    BeginInvoke((Action)(()=>Stop(false)));
                }
            };
            mic.RecordingStopped+=(o,e)=>{if(e.Exception!=null)error=e.Exception;q.Complete();};
            StartPreview();
            Array.Clear(levels,0,levels.Length);level=0;
            if(run.KeepDictation&&(recordNext||run.RecordDictation))tape=archive.Record(dictation,1);
            mic.StartRecording();recordNext=false;
            escape=RegisterHotKey(Handle,2,0x4000,27);
            Place();pulse.Start();
            Task.Run(()=>{
                try{
                    if(decoder==null)decoder=new Decoder(LanguageSupport.Model(Application.StartupPath,dictation.Language,run.DictationModel));
                    decoder.Level=n=>level=n;decoder.Pause=run.Pause;decoder.SpeechFloor=run.SpeechFloor;decoder.Adaptive=run.AdaptiveSpeech;decoder.ReportConfidence=run.ConfidenceHints;
                    using(var neural=new NeuralSpeech(Application.StartupPath,run.NeuralVad,run.Gate))
                    using(var pass=edit?new Dictation(refine,run.Commands,run.RefineSeconds,run.Threads,dictation.Language,polish,hint,run.ConfidenceHints?run.ConfidenceFloor:0):null){
                        decoder.Output=(s,final)=>{
                            string learned=final&&voice!=null?voice.Finish(personal,s):null;
                            if(learned!=null)s=learned;
                            string raw=s;
                            string expansion;bool expanded=final&&shortcutMap.TryGetValue(s.Trim(),out expansion);
                            if(expanded)s=shortcutMap[s.Trim()];
                            if(pass!=null&&final)s=pass.Commit(s,learned!=null||expanded,expanded);
                            float score=final?decoder.LastConfidence:-1;
                            Invoke((Action)(()=>{if(final)lastConfidence=score;Display(s,final,pass==null,raw,expanded);}));
                        };
                        decoder.Neural=neural;
                        if(neural.Requested&&!neural.Active)Invoke((Action)(()=>Notice("Silero unavailable. Using RMS speech detection.")));
                        decoder.Begin();
                        if(pass!=null&&refine&&run.WarmFinal)pass.StartWarm(Application.StartupPath,modelPath,parakeet,run.Backend,()=>cancel);
                        q.Drain(data=>{
                            if(cancel)return;
                            if(tape!=null)tape.Add(0,data);
                            if(voice!=null)voice.Feed(data);
                            if(pass!=null)pass.Feed(data);
                            decoder.Feed(data);
                        });
                        decoder.End(cancel);
                        if(pass!=null&&!cancel){
                            Invoke((Action)delegate{processing=true;stopping=true;pulse.Stop();Invalidate();});
                            string warning;
                            string text=pass.Render(vocab,modelPath,()=>cancel,
                                (n,total)=>Invoke((Action)delegate{progress=(parakeet?"Parakeet":"Whisper")+"   "+n+" / "+total;Invalidate();}),out warning,parakeet,Application.StartupPath,run.Backend);
                            Invoke((Action)delegate{
                                if(cancel)return;
                                session.SetFinal(text);dictation.Source=text;
                                dictation.Title=text.Replace("\r"," ").Replace("\n"," ").Trim();
                                if(dictation.Title.Length>36)dictation.Title=dictation.Title.Substring(0,36);
                                if(warning!=""||fallback!="")Notice(warning!=""?warning:fallback);
                            });
                        }
                    }
                }catch(Exception ex){error=ex;if(decoder!=null)decoder.End(true);}
                if(decoder!=null)decoder.Neural=null;
                if(voice!=null)voice.Reset();
                BeginInvoke((Action)(()=>Finish(error)));
            });
        }catch(Exception e){Finish(e);}
    }
    void Display(string text,bool final,bool direct,string raw,bool expanded=false){
        if(cancel||session==null)return;
        if(!expanded)text=polish.Phrase(text,vocab,final);
        if(final&&direct){
            dictation.Append(text,false);
            session.Add(text);
            if(target!=null&&!stopping&&!Down(16)&&!Down(17)&&!Down(18))session.Flush(false,target.Type);
        }
        bool command=final&&!direct&&ActiveOptions.Commands&&!expanded;
        var spoken=LanguageSupport.Command(raw,dictation.Language);
        if(command&&spoken==LanguageSupport.Edit.Line)text="\r\n";
        if(command&&spoken==LanguageSupport.Edit.Paragraph)text="\r\n\r\n";
        if(safety!=null){
            safety.Update(text,final,command&&spoken==LanguageSupport.Edit.Undo);
            pointDirty=true;Point(final);
        }
        UpdatePreview(text,final,command&&spoken==LanguageSupport.Edit.Undo);
        Invalidate();
    }
    void Stop(bool discard){
        Point(true);
        if(stopping&&discard&&session!=null){cancel=true;progress="Cancelling…";Invalidate();return;}
        if(session==null||stopping)return;
        stopping=true;cancel=discard;pulse.Stop();Invalidate();
        try{mic.StopRecording();}catch(Exception ex){pipe.Complete();Notice(ex.Message);}
    }
    async void Finish(Exception error){
        Point(true);
        processing=false;stopping=true;pulse.Stop();UnregisterHotKey(Handle,2);
        if(pipe!=null){pipe.Dispose();pipe=null;}
        if(mic!=null){try{mic.Dispose();}catch(Exception ex){error=ex;}finally{mic=null;}}
        if(decoder!=null){decoder.Output=null;decoder.Level=null;if(opts.CacheSeconds==0){decoder.Dispose();decoder=null;}else idle.Start();}
        Hide();
        if(session!=null&&!cancel){
            for(int i=0;i<50&&(Down(16)||Down(17)||Down(18)||Down(opts.Code));i++)await Task.Delay(20);
            if(target!=null&&!(ActiveOptions.ReviewFirst&&session.Buffered)&&error==null)session.Flush(true,target.Type);
            if(ActiveOptions.InsertMethod==2&&!settingsDraft&&session.Pending!=""){try{Clipboard.SetText(session.Pending);Notice("Copied. Draft retained for review.");}catch(Exception ex){Notice("Clipboard busy. Draft retained. "+ex.Message);}}
            SetDraft(error!=null&&session.Buffered&&session.Pending==""&&safety!=null?safety.Value:session.Pending);
        }
        bool saved=false;
        if(safety!=null&&dictation!=null){
            try{
                if(cancel){
                    archive.CancelPoint(dictation.Id);
                    if(safety.Value!="")Notice("Cancelled. Recognized text is available in Recovery.");
                }else if(dictation.HasText||(tape!=null&&tape.Received)){
                    if(dictation.Title=="")dictation.Title="Audio recording";
                    archive.Save(dictation);saved=true;
                    if(error==null)archive.ClearPoint(dictation.Id,"Interrupted");
                }else if(safety.Value!="")Notice("Partial text saved in Recovery.");
            }catch(Exception ex){
                if(!cancel&&draft==""&&dictation.HasText)SetDraft(dictation.Source);
                MessageBox.Show(ex.Message,"Check Recovery before closing");
            }
        }
        if(tape!=null){
            tape.Finish(saved&&!cancel);
            if(tape.Error!=null)Notice("Audio could not be saved. "+tape.Error);
            else if(!saved&&!cancel&&tape.Received)Notice("Recording discarded because the library entry could not be saved.");
            tape=null;
        }
        safety=null;pointDirty=false;
        target=null;vocab=null;EndPreview();dictation=null;session=null;sessionOptions=null;sessionProfile="";
        if(preferences!=null)preferences.Recording(false);
        Place();
        if(error!=null){Diagnostics.Write("dictation-error",error);MessageBox.Show(error.Message,"StenoFox");}
        if(draft!="")Review();
    }
    void SetDraft(string text){
        draft=text;DraftPoint(text);
        if(draft!=""&&!retryBound)retryBound=RegisterHotKey(Handle,3,0x4006,119);
        if(draft==""&&retryBound){UnregisterHotKey(Handle,3);retryBound=false;}
        message="";Invalidate();
    }
    async void InsertDraft(){
        if(dialog||draft==""||session!=null)return;
        dialog=true;
        try{
            if(InPreferences()){Notice("Select a destination outside Settings.");return;}
            var dest=new Target(opts.InsertMethod==1?1:0);
            for(int n=0;n<50&&(Down(16)||Down(17)||Down(119));n++)await Task.Delay(20);
            int count=dest.Type(draft);
            SetDraft(draft.Substring(count));
            if(draft!="")Notice("Text still held. Focus an editable field and retry.");
        }catch(Exception e){Notice(e.Message);}
        finally{dialog=false;Place();}
    }
    void Review(){
        if(dialog)return;
        dialog=true;Hide();
        try{
            using(var draftClock=new Timer{Interval=600})
            using(var reviewFont=new Font("Segoe UI",11))
            using(var f=new OwnedForm{BackColor=Brand.Plum,ForeColor=Brand.Cream,Text="StenoFox   /   Held draft",Width=570,Height=330,StartPosition=FormStartPosition.CenterScreen}){
                var box=new TextBox{BackColor=Brand.Rail,ForeColor=Brand.Cream,Dock=DockStyle.Fill,Multiline=true,MaxLength=0,ScrollBars=ScrollBars.Vertical,Text=draft,Font=reviewFont};
                var help=new Label{Dock=DockStyle.Top,Height=50,Text="Keep this draft, then focus your destination and click Insert here on the bar."+(retryBound?" You can also press "+RetryKey+".":"")};
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=46};
                var keep=new Button{Text="Keep draft",Width=150,Height=34};
                var clear=new Button{Text="Discard",Width=96,Height=34};
                var copy=new Button{Text="Copy",Width=80,Height=34};
                var done=new Button{Text="Copy & finish",Width=126,Height=34};
                keep.Click+=delegate{f.Close();};
                box.TextChanged+=delegate{if(!draftClock.Enabled)draftClock.Start();};
                draftClock.Tick+=delegate{draftClock.Stop();if(box.TextLength>0)DraftPoint(box.Text);};
                clear.Click+=delegate{
                    if(MessageBox.Show("Discard this held draft?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    if(pendingId!=null&&box.TextLength>0){
                        try{archive.Checkpoint(new Entry{Title=ShortTitle(box.Text),Source=box.Text,Language=pendingLanguage},"Cancelled");}
                        catch(Exception ex){RecoveryError(ex);return;}
                    }
                    box.Clear();f.Close();
                };
                copy.Click+=delegate{try{if(box.TextLength>0)Clipboard.SetText(box.Text);}catch{Notice("Clipboard busy.");}};
                done.Click+=delegate{try{if(box.TextLength>0){Clipboard.SetText(box.Text);if(pendingId!=null)archive.Checkpoint(new Entry{Title=ShortTitle(box.Text),Source=box.Text,Language=pendingLanguage},"Draft");}box.Clear();f.Close();}catch(Exception ex){Notice("Could not finish draft. "+ex.Message);}};
                Brand.Button(keep,true);Brand.Button(copy,false);Brand.Button(clear,false);Brand.Button(done,false);
                buttons.Controls.AddRange(new Control[]{keep,copy,done,clear});
                f.Controls.Add(box);f.Controls.Add(help);f.Controls.Add(buttons);
                f.ShowDialog();SetDraft(box.Text);
            }
        }finally{dialog=false;Place();}
    }
}
