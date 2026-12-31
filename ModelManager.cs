using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class ModelManager:OwnedForm {
    readonly ListView models=new ListView();
    readonly Button download=new Button(),import=new Button(),use=new Button(),remove=new Button(),cancel=new Button();
    readonly Label status=new Label();
    readonly ProgressBar progress=new ProgressBar();
    readonly string root,storage;
    readonly Options options;
    CancellationTokenSource job;
    public Options Selection{get;private set;}
    SpeechModel Selected{get{return models.SelectedItems.Count==1?(SpeechModel)models.SelectedItems[0].Tag:null;}}
    public ModelManager(Options current,string appRoot){
        options=current;root=appRoot;storage=LanguageSupport.Storage;
        Text="StenoFox · Speech models";StartPosition=FormStartPosition.CenterScreen;BackColor=Brand.Plum;ForeColor=Brand.Cream;
        Font=Own(new Font("Segoe UI",10));ClientSize=new Size(775,490);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        Put(Brand.Logo(),20,14,42,42);Put(new Label{Text="Speech models",Font=Own(new Font("Segoe UI",18,FontStyle.Bold))},72,15,670,39);
        Put(new Label{Text="Install only what you need. Downloads are verified; speech stays on your device.",ForeColor=Brand.Muted},20,63,735,30);
        models.View=View.Details;models.FullRowSelect=true;models.MultiSelect=false;models.HideSelection=false;models.BackColor=Brand.Surface;models.ForeColor=Brand.Cream;
        models.Columns.Add("Model",335);models.Columns.Add("Download",105);models.Columns.Add("Status",265);Put(models,20,100,735,253);
        models.SelectedIndexChanged+=delegate{Buttons();};
        AddButton(download,"Download",20,365,132,()=>Install(null),true);
        AddButton(import,"Import file…",160,365,132,()=>{if(Selected==Parakeet.Catalog){using(var folder=new FolderBrowserDialog{Description="Select the extracted official Parakeet model directory."})if(folder.ShowDialog(this)==DialogResult.OK)Install(folder.SelectedPath);return;}using(var f=new OpenFileDialog{Filter="Speech model (*.zip;*.bin)|*.zip;*.bin",CheckFileExists=true})if(f.ShowDialog(this)==DialogResult.OK)Install(f.FileName);});
        AddButton(use,"Use selected",300,365,142,Use);
        AddButton(remove,"Remove",450,365,117,Remove);
        AddButton(cancel,"Cancel download",575,365,180,()=>{if(job!=null)job.Cancel();});
        Put(progress,20,417,735,12);status.ForeColor=Brand.Muted;Put(status,20,438,735,40);
        FormClosing+=(o,e)=>{if(job!=null){e.Cancel=true;job.Cancel();status.Text="Cancelling. Close again when finished.";}};
        RefreshRows();Shown+=delegate{if(models.Items.Count>0&&models.SelectedItems.Count==0)models.Items[0].Selected=true;Buttons();};AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        status.Text="Select a model. Parakeet is optional and uses more RAM. Whisper Small remains available in Settings.";
    }
    void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void AddButton(Button b,string name,int x,int y,int w,Action act,bool primary=false){b.Text=name;Brand.Button(b,primary);b.Click+=delegate{act();};Put(b,x,y,w,36);}
    bool Active(SpeechModel m){return m.Final?options.FinalModel==m.Id||(m.Id=="whisper-base"&&options.ConversationModel==m.Id):options.DictationCode==m.Code&&LanguageSupport.Live(m.Code,options.DictationModel).Id==m.Id;}
    void RefreshRows(){
        var selected=Selected;models.Items.Clear();
        foreach(var m in LanguageSupport.Models.Concat(new[]{Parakeet.Catalog})){
            bool installed=m.Valid(m.Resolve(root,storage));
            var item=new ListViewItem(new[]{m.Title,(m.Bytes/1000000)+" MB",installed?(Active(m)?"Active · installed":"Installed"):(Active(m)?"Selected · missing":"Not installed")});
            item.Tag=m;models.Items.Add(item);if(m==selected||selected==null&&Active(m))item.Selected=true;
        }
        Buttons();
    }
    void Buttons(){
        var m=Selected;bool busy=job!=null,installed=m!=null&&m.Valid(m.Resolve(root,storage));
        models.Enabled=!busy;download.Enabled=import.Enabled=!busy&&m!=null&&!installed;
        use.Enabled=!busy&&installed;remove.Enabled=!busy&&m!=null&&!Active(m)&&(File.Exists(m.Managed(storage))||Directory.Exists(m.Managed(storage)));
        cancel.Enabled=busy;import.Text=m==Parakeet.Catalog?"Import folder…":"Import file…";
    }
    async void Install(string source){
        var m=Selected;if(m==null||job!=null)return;
        if(m==Parakeet.Catalog&&source==null&&MessageBox.Show(this,"Download the optional 671 MB Parakeet model? It uses more memory than the lightweight live models.","Parakeet model",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        job=new CancellationTokenSource();Buttons();
        var report=new Progress<Tuple<int,string>>(p=>{if(IsDisposed||job==null)return;progress.Value=Math.Max(0,Math.Min(100,p.Item1));status.Text=p.Item2;});
        try{
            await Task.Run(()=>ModelStore.Install(m,storage,source,job.Token,(n,s)=>((IProgress<Tuple<int,string>>)report).Report(Tuple.Create(n,s))));
            status.Text="Installed and verified. Select Use selected to activate it.";
        }catch(Exception ex){status.Text=job.IsCancellationRequested?"Cancelled. No incomplete model activated.":ex.Message;}
        finally{job.Dispose();job=null;RefreshRows();}
    }
    void Use(){
        var m=Selected;if(m==null||!m.Valid(m.Resolve(root,storage)))return;
        var next=options.Copy();
        if(m.Final){next.FinalModel=m.Id;next.WhisperFinal=true;next.Buffer=true;}
        else{next.DictationCode=m.Code;next.DictationModel=m.Id;}
        Selection=next;DialogResult=DialogResult.OK;
    }
    void Remove(){
        var m=Selected;if(m==null||Active(m))return;
        if(MessageBox.Show(this,"Remove this downloaded model? Bundled models and transcript history will not be touched.","Remove model",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        try{ModelStore.Remove(m,storage);RefreshRows();status.Text="Downloaded model removed.";}catch(Exception ex){status.Text=ex.Message;}
    }
}
