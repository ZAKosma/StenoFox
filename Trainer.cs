using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Cryptography;
using NAudio.Wave;

static class VoiceStore {
    static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxKey");
    static string ProfilePath(string language){return Path.Combine(Dir,LanguageSupport.Normalize(language)=="en"?"pronunciations.vkp":"pronunciations-"+LanguageSupport.Normalize(language)+".vkp");}
    public static VoiceSamples Read(string language="en"){
        string FileName=ProfilePath(language);
        if(!File.Exists(FileName))return new VoiceSamples();
        return VoiceSamples.Decode(ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser));
    }
    public static void Write(VoiceSamples p,string language="en"){
        string FileName=ProfilePath(language);
        Directory.CreateDirectory(Dir);
        string tmp=FileName+".new";
        if(p.Terms.Count==0){File.Delete(tmp);File.Delete(FileName);return;}
        var bytes=ProtectedData.Protect(p.Encode(),null,DataProtectionScope.CurrentUser);
        File.WriteAllBytes(tmp,bytes);
        if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
    }
}

partial class StenoFox {
    VoiceSamples personal;
    void Train(string device,string language){
        if(session!=null||dialog)return;
        dialog=true;Hide();ReleaseDecoder();
        try{
            if(preferences!=null)preferences.StopTest();
            using(var f=new Trainer(device,"",language,language==opts.DictationCode?opts.DictationModel:""))f.ShowDialog(preferences);
        }catch(Exception ex){MessageBox.Show(ex.Message,"Voice training");}
        finally{personal=null;dialog=false;Place();}
    }
}

sealed class Trainer:OwnedForm {
    readonly Color mint=Brand.Orange,surface=Brand.Surface;
    readonly TextBox term=new TextBox();
    readonly ListBox list=new ListBox();
    readonly Label step=new Label(),message=new Label(),heard=new Label();
    readonly CheckBox enabled=new CheckBox();
    readonly Button record=new Button(),reset=new Button(),remove=new Button(),save=new Button();
    readonly ProgressBar meter=new ProgressBar();
    readonly Timer timer=new Timer{Interval=60};
    readonly VoiceSamples profile;
    readonly string language,modelId;
    readonly string device;
    readonly byte[] pcm=new byte[160000];
    WaveInEvent mic;
    Decoder decoder;
    volatile int length,peak;
    bool busy,ending,verified;
    Term pending=new Term();
    void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void Caption(string s,int x,int y,int w,int h){
        Put(new Label{Text=s,ForeColor=Brand.Muted},x,y,w,h);
    }
    void ButtonAt(Button b,string s,int x,int y,int width,Action act,bool main=false){
        b.Text=s;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=main?mint:surface;b.ForeColor=main?BackColor:Brand.Cream;b.Cursor=Cursors.Hand;
        b.Click+=delegate{try{act();}catch(Exception ex){MessageBox.Show(ex.Message,"Voice training");}};
        Put(b,x,y,width,38);
    }
    public Trainer(string name,string initial="",string code="en",string model=""){
        modelId=model;
        language=LanguageSupport.Normalize(code);
        profile=VoiceStore.Read(language);
        Own(timer);device=name;
        Text="StenoFox   /   My pronunciation · "+LanguageSupport.Name(language);BackColor=Brand.Plum;ForeColor=Brand.Cream;
        Font=Own(new Font("Segoe UI",10));ClientSize=new Size(735,485);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;AutoScroll=true;
        Put(new Label{Text="Teach a name or phrase",Font=Own(new Font("Segoe UI",17,FontStyle.Bold))},22,17,435,44);
        enabled.Text="Use learned phrases";enabled.Checked=profile.Enabled;Put(enabled,495,22,215,32);
        enabled.CheckedChanged+=delegate{
            bool old=profile.Enabled;profile.Enabled=enabled.Checked;
            try{VoiceStore.Write(profile,language);}catch(Exception e){profile.Enabled=old;MessageBox.Show(e.Message);Close();}
        };
        Caption("SAVED PHRASES",24,82,192,25);
        list.BackColor=surface;list.ForeColor=Brand.Cream;list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;
        list.AccessibleName="Saved pronunciations";Put(list,24,110,200,240);
        list.SelectedIndexChanged+=delegate{remove.Enabled=!busy&&list.SelectedItem!=null;};
        ButtonAt(remove,"Forget selected",24,365,200,Forget);
        Caption("What should StenoFox type?",249,82,412,25);
        term.MaxLength=80;term.AccessibleName="Preferred spelling";term.BackColor=surface;term.ForeColor=Brand.Cream;term.BorderStyle=BorderStyle.FixedSingle;
        Put(term,249,110,460,30);term.Text=initial;
        Caption("Say only this phrase, then press Stop. Record three natural takes and one test. Pause before and after the phrase in dictation.",249,151,460,57);
        step.ForeColor=mint;Put(step,249,212,455,24);
        Put(meter,249,242,460,8);
        ButtonAt(record,"Record",249,265,145,Record,true);
        ButtonAt(reset,"Start over",405,265,125,Reset);
        ButtonAt(save,"Save phrase",542,265,167,SavePhrase);
        Put(heard,249,315,460,26);Put(message,249,343,460,64);
        Caption("Microphone  ·  "+(device==""?"Windows default":device),24,414,684,22);
        Caption("Saved locally under your Windows account. Stores sound features, recognition guesses and spelling. No audio files.",24,441,685,44);
        timer.Tick+=delegate{meter.Value=peak;peak=0;if(length>=pcm.Length-2560)Stop();};
        FormClosing+=(o,e)=>{if(busy){e.Cancel=true;if(mic!=null)Stop();}};
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Reset();
    }
    void State(){
        int n=pending.Takes.Count;
        step.Text=verified?"Test passed":n<3?"Training take "+(n+1)+" of 3":"Test your pronunciation";
        record.Enabled=!busy||mic!=null&&!ending;
        record.Text=mic!=null?"Stop":busy?"Checking…":n==3?"Test again":"Record";
        save.Enabled=verified&&!busy;reset.Enabled=list.Enabled=enabled.Enabled=!busy;
        remove.Enabled=!busy&&list.SelectedItem!=null;term.ReadOnly=busy||n!=0;
    }
    void Reset(){
        pending=new Term();verified=false;heard.Text=message.Text="";
        list.Items.Clear();foreach(var t in profile.Terms)list.Items.Add(t);State();
    }
    void Forget(){
        var old=list.SelectedItem as Term;
        if(old==null||MessageBox.Show("Remove the saved pronunciation for "+old.Text+"?","StenoFox",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        profile.Terms.Remove(old);
        try{VoiceStore.Write(profile,language);}catch{profile.Terms.Add(old);throw;}
        list.Items.Remove(old);State();
    }
    void Record(){
        if(mic!=null){Stop();return;}
        string target=term.Text.Trim();
        if(target.Length==0||Term.Reserved(target)){message.Text="Enter a spelling that is not a voice command.";return;}
        int index=Options.Devices().IndexOf(device)-1;
        if(index< -1){message.Text="Choose an available microphone in Settings.";return;}
        busy=true;verified=ending=false;length=peak=0;pending.Text=target;message.Text="Listening for up to five seconds…";
        try{
            mic=new WaveInEvent{DeviceNumber=index,WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=40};
            mic.DataAvailable+=(o,e)=>{
                int pos=length,n=Math.Min(e.BytesRecorded,pcm.Length-pos);
                Buffer.BlockCopy(e.Buffer,0,pcm,pos,n);
                int p=0;for(int i=0;i+1<n;i+=2)p=Math.Max(p,Math.Abs((int)BitConverter.ToInt16(e.Buffer,i)));
                peak=Math.Min(100,(int)Math.Sqrt(p));length=pos+n;
            };
            mic.RecordingStopped+=Complete;mic.StartRecording();timer.Start();State();
        }catch{Release();busy=false;State();throw;}
    }
    void Stop(){
        if(ending)return;
        ending=true;timer.Stop();State();
        try{mic.StopRecording();}catch(Exception e){Release();busy=false;State();message.Text=e.Message;}
    }
    void Release(){
        timer.Stop();meter.Value=0;var capture=mic;mic=null;
        if(capture!=null){capture.RecordingStopped-=Complete;capture.Dispose();}
    }
    async void Complete(object sender,StoppedEventArgs e){
        if(sender!=mic)return;
        try{
            Release();State();message.Text="Checking locally…";
            if(e.Exception!=null)throw e.Exception;
            var take=await Task.Run(()=>Analyze(length));
            heard.Text="Heard   ·   "+take.Heard;
            if(pending.Takes.Count<3){
                foreach(var prior in pending.Takes)if(Take.Distance(take.Shape,prior.Shape)>.40)
                    throw new Exception("That take sounded different. Repeat the same phrase at a steady distance.");
                pending.Takes.Add(take);
                message.Text=pending.Takes.Count==3?"One more time to test before saving.":"Take accepted. Repeat at your usual speaking pace.";
            }else{
                var trial=new VoiceSamples();
                trial.Terms.AddRange(profile.Terms.FindAll(t=>!t.Text.Equals(pending.Text,StringComparison.OrdinalIgnoreCase)));
                trial.Terms.Add(pending);
                verified=trial.Match(take.Heard,take.Shape)==pending.Text;
                message.Text=verified?"Would type   ·   "+pending.Text:"No clear match. Try again, or start over with a longer phrase.";
            }
        }catch(Exception ex){message.Text=ex.Message;}
        finally{Array.Clear(pcm,0,pcm.Length);busy=false;State();}
    }
    Take Analyze(int bytes){
        var shape=Take.Extract(pcm,0,bytes/2);
        if(shape==null)throw new Exception("Use a clear phrase between 0.2 and 4 seconds.");
        if(decoder==null)decoder=new Decoder(LanguageSupport.Model(Application.StartupPath,language,modelId));
        string raw="";int phrases=0;
        decoder.Output=(s,f)=>{if(f){raw=s;phrases++;}};
        decoder.Begin();
        try{
            for(int i=0;i<bytes;i+=1280){
                byte[] block=new byte[Math.Min(1280,bytes-i)];Buffer.BlockCopy(pcm,i,block,0,block.Length);decoder.Feed(block);
            }
            decoder.End(false);
        }finally{decoder.End(true);decoder.Output=null;}
        if(phrases!=1||raw.Split(' ').Length>10||Term.Reserved(raw))throw new Exception("Say one short phrase without pauses or voice commands.");
        return new Take{Shape=shape,Heard=raw};
    }
    void SavePhrase(){
        if(!verified)return;
        var old=profile.Terms.Find(t=>t.Text.Equals(pending.Text,StringComparison.OrdinalIgnoreCase));
        if(old!=null&&MessageBox.Show("Replace this phrase's previous training?","StenoFox",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        if(old==null&&profile.Terms.Count>=48){message.Text="48 phrases saved. Forget a phrase first.";return;}
        if(old!=null)profile.Terms.Remove(old);
        profile.Terms.Add(pending);
        try{VoiceStore.Write(profile,language);}catch{profile.Terms.Remove(pending);if(old!=null)profile.Terms.Add(old);throw;}
        term.Clear();Reset();message.Text=enabled.Checked?"Saved. Pause before and after your phrase.":"Saved. Enable learned phrases to use it.";
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){Release();if(decoder!=null)decoder.Dispose();Array.Clear(pcm,0,pcm.Length);}
        base.Dispose(disposing);
    }
}
