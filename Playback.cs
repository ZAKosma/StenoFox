using System;
using System.Drawing;
using System.Windows.Forms;
using NAudio.Wave;

sealed class Playback:Panel {
    sealed class Provider:IWaveProvider {
        readonly WaveFormat format=new WaveFormat(16000,16,1);
        public WaveFormat WaveFormat{get{return format;}}
        public Replay Audio;
        public int Read(byte[] data,int offset,int count){
            lock(this)return Audio==null?0:Audio.Read(data,offset,count);
        }
    }
    readonly Button play=new Button(),back=new Button(),remove=new Button();
    readonly TrackBar seek=new TrackBar();
    readonly Label time=new Label();
    readonly Timer tick=new Timer{Interval=150};
    WaveOutEvent output;
    Provider source;
    Archive db;
    Entry row;
    long at,start,length;
    bool paused;
    public Action Removed;
    public bool Attached{get{return row!=null;}}
    public Playback(){
        BackColor=Brand.Rail;
        foreach(var b in new[]{play,back,remove}){
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
            b.BackColor=Brand.Surface;b.ForeColor=Brand.Cream;
            Controls.Add(b);
        }
        play.Text="Play";play.ForeColor=Brand.Orange;
        back.Text="−5 s";remove.Text="Delete audio";remove.ForeColor=Color.LightSalmon;
        seek.TickStyle=TickStyle.None;seek.AutoSize=false;seek.Maximum=10000;seek.AccessibleName="Recording position";
        seek.SmallChange=50;seek.LargeChange=500;seek.BackColor=BackColor;
        time.ForeColor=Brand.Cream;time.TextAlign=ContentAlignment.MiddleCenter;
        Controls.Add(time);Controls.Add(seek);
        tick.Tick+=delegate{Try(()=>{if(output!=null&&!paused){at=Math.Min(length,start+output.GetPosition());ShowTime();}});};
        play.Click+=delegate{Try(Toggle);};
        back.Click+=delegate{Try(()=>MoveTo(at-160000));};
        seek.Scroll+=delegate{long target=length*seek.Value/10000;Try(()=>MoveTo(target));};
        remove.Click+=delegate{
            StopAudio();
            if(MessageBox.Show("Permanently delete audio from this entry? Its text and any separate recovery copies will remain.","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Try(()=>{db.RemoveAudio(row);Attach(db,null);if(Removed!=null)Removed();});
        };
        Resize+=delegate{
            int a=(int)(Height*1.65),b=(int)(Height*1.4),c=(int)(Height*3.8),d=(int)(Height*3.1);
            play.SetBounds(0,0,a,Height);back.SetBounds(a+4,0,b,Height);
            remove.SetBounds(Width-d,0,d,Height);time.SetBounds(Width-d-c,0,c,Height);
            seek.SetBounds(a+b+8,4,Math.Max(1,Width-d-c-a-b-8),Height-4);
        };
        Visible=false;
    }
    static string Clock(long n){long s=n/32000;return (s/60)+":"+(s%60).ToString("00");}
    void ShowTime(){time.Text=Clock(at)+" / "+Clock(length);seek.Value=length==0?0:(int)(at*10000/length);}
    public void Attach(Archive store,Entry entry){
        StopAudio();db=store;row=db.HasAudio(entry)?entry:null;
        Visible=row!=null;at=length=0;
        if(row==null)return;
        try{using(var r=db.Play(row))length=r.Length;ShowTime();}
        catch{time.Text="Unreadable";}
        play.Enabled=back.Enabled=seek.Enabled=length>0;
    }
    void Try(Action action){
        try{action();}catch(Exception ex){StopAudio();MessageBox.Show(ex.Message,"Recording");}
    }
    void MoveTo(long position){
        bool resume=output!=null&&!paused;StopAudio();
        at=Math.Max(0,Math.Min(length,position))&~1L;ShowTime();
        if(resume&&at<length)Toggle();
    }
    void Toggle(){
        if(output==null){
            if(at>=length)at=0;
            start=at;
            source=new Provider{Audio=db.Play(row)};
            source.Audio.Seek(at);
            var player=output=new WaveOutEvent{DesiredLatency=140};
            player.PlaybackStopped+=(o,e)=>{
                if(output!=player||IsDisposed)return;
                StopAudio();at=0;ShowTime();
                if(e.Exception!=null)MessageBox.Show(e.Exception.Message,"Audio playback");
            };
            player.Init(source);
        }else if(!paused){output.Pause();paused=true;tick.Stop();play.Text="Play";return;}
        output.Play();paused=false;play.Text="Pause";tick.Start();
    }
    public void PlayFrom(long position){
        if(!Attached||position<0||position>=length)return;
        Try(()=>{StopAudio();at=position&~1L;ShowTime();Toggle();});
    }
    public void Link(TextBoxBase text){
        text.MouseDoubleClick+=(o,e)=>{
            if(!Attached||length==0)return;
            long position=Replay.Timestamp(text.Text,text.GetCharIndexFromPosition(e.Location));
            if(position<0||position>=length)return;
            PlayFrom(position);
        };
    }
    public void StopAudio(){
        tick.Stop();play.Text="Play";paused=false;
        var device=output;output=null;
        var provider=source;source=null;
        if(provider!=null)lock(provider){provider.Audio.Dispose();provider.Audio=null;}
        if(device!=null){try{device.Stop();}catch{}try{device.Dispose();}catch{}}
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){StopAudio();tick.Dispose();}
        base.Dispose(disposing);
    }
}
