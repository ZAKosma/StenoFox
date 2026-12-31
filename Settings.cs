using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using NAudio.Wave;
using System.Collections.Generic;

partial class Options {
    public void Sync(bool save){
        using(var p=Registry.CurrentUser.CreateSubKey(@"Software\VoxKey\v3")){
            using(var previous=Registry.CurrentUser.OpenSubKey(@"Software\VoxKey\v2")){
            foreach(var field in GetType().GetFields()){
                if(field.IsStatic)continue;
                if(save)p.SetValue(field.Name,field.GetValue(this).ToString());
                else {
                    object stored=p.GetValue(field.Name);
                    if(stored==null&&previous!=null&&field.Name!="Key")stored=previous.GetValue(field.Name);
                    ReadValue(field.Name,stored);
                }
            }
            }
        }
        if(!save)Normalize();
    }
    public static List<string> Devices(){
        var names=new List<string>{""};
        for(int i=0;i<WaveIn.DeviceCount;i++)names.Add(WaveIn.GetCapabilities(i).ProductName);
        return names;
    }
}

sealed partial class Settings:OwnedForm {
    readonly Color mint=Brand.Orange, muted=Brand.Muted, surface=Brand.Surface;
    readonly Panel[] pages=new Panel[10];
    readonly Button[] tabs=new Button[10];
    readonly Button back=new Button(),next=new Button();
    readonly Label title=new Label(),note=new Label();
    readonly string[] names={"Dictation","Audio","Preview","General","Conversations","Speaker tracking","Recovery","Performance","Advanced","Intelligence"};
    readonly string[] heads={"How do you want to start?","Check your microphone","Read along as you speak","Startup and privacy","Conversation defaults","Speaker tracking","History and recovery","Performance","Advanced controls","Intelligent transcription"};
    readonly Options value;
    readonly bool wizard;
    readonly Func<Options,bool> apply;
    readonly Button train=new Button();
    readonly ProgressBar meter=new ProgressBar();
    readonly Timer timer=new Timer{Interval=65};
    readonly Button test=new Button();
    readonly Label feedback=new Label();
    volatile int peak;
    WaveInEvent input;
    readonly CheckBox refine=new CheckBox(),commands=new CheckBox();
    ComboBox key,mode,mic,output,profile,pause,view,idle,dictationLanguage,liveModel;
    ComboBox insertMethod;
    TextBox rules;
    ComboBox lines,size;
    readonly CheckBox reviewFirst=new CheckBox(),history=new CheckBox(),startup=new CheckBox();
    const string runPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    bool starting;
    public void Recording(bool on){
        if(on){StopTest();CancelBenchmark();}
        train.Enabled=test.Enabled=!on;next.Enabled=!on;
        if(!wizard)next.Text=on?"Recording…":"Save changes";
    }
    TrackBar alpha;
    int page;
    readonly List<string> devices=Options.Devices();
    void Add(Control parent,Control c,int x,int y,int w,int h){
        c.SetBounds(x,y,w,h);parent.Controls.Add(c);
    }
    void LabelAt(Control parent,string text,int y){
        Add(parent,new Label{Text=text,ForeColor=muted},0,y,480,40);
    }
    void Style(Button b,string text,bool primary){
        b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=primary?mint:surface;b.ForeColor=primary?BackColor:Brand.Cream;b.Cursor=Cursors.Hand;
    }
    ComboBox Choice(int n,string name,int y,int index,params string[] choices){
        var c=new ComboBox{FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=name,BackColor=surface,ForeColor=Brand.Cream};
        c.Items.AddRange(choices);c.SelectedIndex=Math.Max(0,Math.Min(index,choices.Length-1));
        Add(pages[n],new Label{Text=name,ForeColor=muted},0,y+3,149,26);
        Add(pages[n],c,150,y,330,30);return c;
    }
    public Settings(Options current,bool first,Func<Options,bool> callback,Action<string,string> trainer=null){
        Own(timer);value=current;wizard=first;apply=callback;
        Text=first?"Welcome to StenoFox":"StenoFox  /  Preferences";
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;MinimizeBox=!first;AutoScroll=true;
        Font=Own(new Font("Segoe UI",10));BackColor=Brand.Plum;ForeColor=Brand.Cream;
        ClientSize=first?new Size(540,540):new Size(748,574);
        int x=first?30:236;
        Add(this,Brand.Logo(),first?30:18,10,38,38);
        Add(this,new Label{Text=first?"StenoFox     /     QUICK SETUP":"StenoFox",ForeColor=mint,Font=Own(new Font(Font,FontStyle.Bold))},first?80:64,19,first?420:86,28);
        for(int i=0;i<(first?4:10);i++){
            int n=i;var tab=tabs[i]=new Button();tab.Click+=delegate{Go(n);};
            if(first)Add(this,tab,30+i*122,60,114,36);
            else{
                tab.TextAlign=ContentAlignment.MiddleLeft;tab.Padding=new Padding(9,0,0,0);
                Add(this,tab,18,100+i*40,190,36);
            }
            pages[i]=new Panel();
            Add(this,pages[i],x,first?161:87,480,first?295:360);
        }
        title.Font=Own(new Font("Segoe UI",17,FontStyle.Bold));Add(this,title,x-4,first?108:24,498,44);
        key=Choice(0,"Shortcut",0,Array.IndexOf(Interaction.Keys,current.Key),Interaction.Keys);
        mode=Choice(0,"Activation",44,current.Hold?1:0,"Tap to start and stop","Hold to talk");
        output=Choice(0,"Insert text",88,current.Buffer?1:0,"After each phrase","When I stop");
        mode.SelectedIndexChanged+=delegate{Hint();};key.SelectedIndexChanged+=delegate{Hint();};
        refine.Text="Accurate final pass   ·   offline, adds processing time";refine.Checked=current.WhisperFinal;
        commands.Text="Voice editing   ·   say each command separately";commands.Checked=current.Commands;
        Add(pages[0],refine,0,124,480,30);Add(pages[0],commands,0,156,480,30);
        output.SelectedIndexChanged+=delegate{Hint();};
        note.ForeColor=mint;Add(pages[0],note,0,193,480,46);Hint();
        dictationLanguage=Choice(0,"Spoken language",241,Array.IndexOf(LanguageSupport.Codes,current.DictationCode),LanguageSupport.Names);
        if(!wizard){liveModel=Choice(0,"Live model",279,0,"Default");}
        dictationLanguage.SelectedIndexChanged+=delegate{RefreshLiveModel("");CommandHint();};RefreshLiveModel(current.DictationModel);CommandHint();
        if(!devices.Contains(current.Mic))devices.Add(current.Mic);
        var labels=devices.ToArray();if(!Options.Devices().Contains(current.Mic))labels[labels.Length-1]+=" (offline)";labels[0]="Windows default";
        mic=Choice(1,"Input",0,devices.IndexOf(current.Mic),labels);
        mic.SelectedIndexChanged+=delegate{StopTest();};
        Style(test,"Test microphone",false);Add(pages[1],test,0,45,150,36);
        Add(pages[1],meter,166,54,314,15);Add(pages[1],feedback,0,89,480,30);
        feedback.ForeColor=mint;feedback.Text="Test locally. No audio is saved.";
        test.Click+=delegate{if(input==null)StartTest();else StopTest();};
        timer.Tick+=delegate{
            meter.Value=peak;peak=0;
            if(meter.Value>4)feedback.Text="Signal detected. Speak at your normal volume.";
        };
        pause=Choice(1,"Quiet pause",134,(current.Pause-300)/150,"Short   /   300 ms","Medium   /   450 ms","Standard   /   600 ms","750 ms","900 ms","1.05 seconds","1.2 seconds","1.35 seconds","1.5 seconds");
        profile=Choice(1,"Audio buffers",178,current.Profile,"Automatic","Responsive   /   40 ms","Economy   /   80 ms");
        Style(train,"Teach a pronunciation",false);
        Add(pages[1],train,0,229,205,40);
        train.Enabled=trainer!=null;
        train.Click+=delegate{StopTest();if(trainer!=null)trainer(devices[mic.SelectedIndex],LanguageSupport.Codes[dictationLanguage.SelectedIndex]);};
        Add(pages[1],new Label{Text=trainer==null?"Finish setup to start teaching names and phrases.":"Train short names and terms using the selected microphone.",ForeColor=muted},218,226,260,62);
        view=Choice(2,"While recording",0,current.Compact?1:0,"Expanding transcript","Compact waveform");
        idle=Choice(2,"When idle",43,current.HideIdle?1:0,"Keep bar visible","Hide in tray");
        Add(pages[2],new Label{Text="Opacity",ForeColor=muted},0,95,142,28);
        alpha=new TrackBar{Minimum=55,Maximum=100,Value=current.Alpha,TickFrequency=5,AccessibleName="Bar opacity"};
        Add(pages[2],alpha,144,87,276,46);
        var percent=new Label{Text=current.Alpha+"%"};Add(pages[2],percent,424,95,55,28);
        alpha.ValueChanged+=delegate{percent.Text=alpha.Value+"%";};
        lines=Choice(2,"Preview lines",143,Array.IndexOf(new[]{3,5,8,12,16,24},current.PreviewLines),"3","5","8","12","16","24");
        size=Choice(2,"Text size",186,Array.IndexOf(new[]{14,16,19,22},current.TextSize),"Small","Standard","Large","Extra large");
        view.SelectedIndexChanged+=delegate{lines.Enabled=size.Enabled=view.SelectedIndex==0;};
        lines.Enabled=size.Enabled=view.SelectedIndex==0;
        LabelAt(pages[2],"Scroll or page through long sessions. Go live follows new words. Drag the dotted grip to move the bar.",236);
        using(var run=Registry.CurrentUser.OpenSubKey(runPath))starting=run!=null&&(run.GetValue("StenoFox")!=null||run.GetValue("VoxKey")!=null);
        startup.Checked=starting;startup.Text="Start StenoFox when I sign in to Windows";
        history.Checked=current.KeepDictation;history.Text="Save dictations and recovery copies";
        Add(pages[3],startup,0,0,480,30);Add(pages[3],history,0,34,480,30);
        reviewFirst.Checked=current.ReviewFirst;reviewFirst.Text="Review buffered dictation before inserting";
        Add(pages[3],reviewFirst,0,66,480,30);
        LabelAt(pages[3],"History includes cancelled drafts. Conversations save separately.",103);
        LabelAt(pages[3],"Phrase replacements   /   one per line, like cos ma = Kosma",134);
        rules=new TextBox{Multiline=true,Text=current.Rules,ScrollBars=ScrollBars.Vertical,MaxLength=8000,BackColor=surface,ForeColor=Brand.Cream,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Phrase replacements"};
        Add(pages[3],rules,0,164,480,112);
        if(first){Add(this,back,30,474,120,40);Add(this,next,330,474,180,40);}
        else{
            BuildExtra();
            Add(this,back,410,511,116,40);Add(this,next,536,511,180,40);
        }
        back.Click+=delegate{if(wizard&&page>0)Go(page-1);else Close();};
        next.Click+=delegate{if(wizard&&page<3)Go(page+1);else Save();};
        FormClosing+=delegate{StopTest();CancelBenchmark();};
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Go(0);
    }
    void RefreshLiveModel(string selected){
        if(liveModel==null)return;
        string code=LanguageSupport.Codes[dictationLanguage.SelectedIndex];liveModel.Items.Clear();
        foreach(var m in LanguageSupport.Models)if(!m.Final&&m.Code==code)liveModel.Items.Add(m);
        liveModel.SelectedItem=LanguageSupport.Live(code,selected);
    }
    void CommandHint(){commands.Text="Voice edits · "+LanguageSupport.Commands(LanguageSupport.Codes[dictationLanguage.SelectedIndex]);commands.AutoEllipsis=true;}
    void Hint(){
        bool copyOnly=insertMethod==null?value.InsertMethod==2:insertMethod.SelectedIndex==2;
        output.Enabled=mode.SelectedIndex==0&&!copyOnly;
        refine.Enabled=commands.Enabled=!output.Enabled||output.SelectedIndex==1||(!wizard&&clickBuffer!=null&&clickBuffer.Checked);
        note.Text=copyOnly?"Copy-only mode keeps a reviewable draft and never types into the active window.":!wizard&&clickBuffer!=null&&clickBuffer.Checked&&output.Enabled&&output.SelectedIndex==0?"Final refinement and voice editing apply to bar clicks. The hotkey inserts each phrase.":!refine.Enabled?"Choose When I stop or Hold to talk to enable these options.":output.Enabled?"Tap "+key.Text+" once to listen. Tap again to finish.":"Hold "+key.Text+" while speaking. Release to insert. Clicking the bar always toggles recording.";
    }
    void Go(int n){
        StopTest();page=n;title.Text=heads[n];
        for(int i=0;i<(wizard?4:10);i++){pages[i].Visible=i==n;Style(tabs[i],wizard?(i+1)+"   "+names[i]:names[i],i==n);}
        if(!wizard){sectionNote.Text=help[n];reset.Text="Reset section";if(!next.Enabled)next.Text="Recording…";}
        Style(back,wizard&&n>0?"Back":"Cancel",false);
        Style(next,wizard?(n==3?"Finish setup":"Continue"):"Save changes",true);
    }
    void StartTest(){
        try{
            if(mic.SelectedIndex>WaveIn.DeviceCount||Options.Devices().IndexOf(devices[mic.SelectedIndex])!=mic.SelectedIndex)throw new Exception("Reconnect the microphone and reopen Settings.");
            var capture=input=new WaveInEvent{DeviceNumber=mic.SelectedIndex-1,WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=60};
            capture.DataAvailable+=(o,e)=>{
                int p=0;
                for(int i=0;i+1<e.BytesRecorded;i+=2)p=Math.Max(p,Math.Abs((int)BitConverter.ToInt16(e.Buffer,i)));
                peak=Math.Min(100,(int)Math.Sqrt(p));
            };
            capture.RecordingStopped+=(o,e)=>{if(input==capture){StopTest();feedback.Text="Input disconnected. Try another device."; }};
            capture.StartRecording();timer.Start();test.Text="Stop test";feedback.Text="Listening for a signal…";
        }catch(Exception ex){StopTest();MessageBox.Show(ex.Message,"Microphone unavailable");}
    }
    public void StopTest(){
        timer.Stop();var old=input;input=null;
        if(old!=null){old.Dispose();feedback.Text="Test stopped. No audio saved.";}
        test.Text="Test microphone";peak=meter.Value=0;
    }
    void Save(){
        StopTest();
        try{new Vocabulary(rules.Text);}catch(Exception e){if(!wizard)search.Clear();Go(3);MessageBox.Show(e.Message);return;}
        var o=value.Copy();
        o.PreviewLines=int.Parse(lines.Text);o.TextSize=new[]{14,16,19,22}[size.SelectedIndex];
        o.ReviewFirst=reviewFirst.Checked;o.KeepDictation=history.Checked;o.WhisperFinal=refine.Checked;
        o.DictationCode=LanguageSupport.Codes[dictationLanguage.SelectedIndex];o.DictationModel=liveModel!=null?((SpeechModel)liveModel.SelectedItem).Id:LanguageSupport.Live(o.DictationCode,o.DictationModel).Id;o.Commands=commands.Checked;o.Key=key.Text;o.Hold=mode.SelectedIndex==1;o.Buffer=output.SelectedIndex==1;
        o.Mic=devices[mic.SelectedIndex];o.Pause=300+pause.SelectedIndex*150;o.Profile=profile.SelectedIndex;
        o.HideIdle=idle.SelectedIndex==1;o.Compact=view.SelectedIndex==1;o.Alpha=alpha.Value;o.Rules=rules.Text;o.Ready=true;
        if(!wizard&&!SaveExtra(o))return;
        o.Normalize();
        if(!LanguageSupport.Installed(Application.StartupPath,o.DictationCode,o.DictationModel)){if(MessageBox.Show("This model is not installed. Save anyway and install it using the tray Speech models menu?","Speech model missing",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
        if(!next.Enabled)return; if(!apply(o)){if(!wizard)search.Clear();Go(0);return;}
        if(starting!=startup.Checked){
            try{
                using(var run=Registry.CurrentUser.CreateSubKey(runPath)){
                    if(startup.Checked)run.SetValue("StenoFox","\""+Application.ExecutablePath+"\"");
                    else run.DeleteValue("StenoFox",false);
                    run.DeleteValue("VoxKey",false);
                }
            }catch(Exception e){MessageBox.Show(e.Message,"Startup setting unchanged");}
        }
        if(wizard)DialogResult=DialogResult.OK;else Close();
    }
}
