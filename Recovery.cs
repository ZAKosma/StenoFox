using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

sealed class RecoveryView:OwnedForm {
    readonly Archive db;
    readonly ListBox list=new ListBox();
    readonly TextBox preview=new TextBox();
    readonly Label status=new Label();
    readonly ComboBox kind=new ComboBox();
    readonly Button recover=new Button(),copy=new Button(),erase=new Button();
    List<RecoveryFile> files;
    public Entry Added;
    readonly Color mint=Brand.Orange,panel=Brand.Surface;
    void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void ButtonAt(Button b,string label,int x,int w,Action act){
        b.Text=label;b.BackColor=panel;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;b.Click+=delegate{try{act();}catch(Exception ex){MessageBox.Show(ex.Message,"Recovery");}};
        Put(b,x,453,w,38);
    }
    public RecoveryView(Archive archive){
        db=archive;Text="StenoFox   /   Recovery";Font=Own(new Font("Segoe UI",10));
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(920,516);AutoScroll=true;
        BackColor=Brand.Plum;ForeColor=Brand.Cream;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        Put(new Label{Text="Recovery",Font=Own(new Font("Segoe UI",18,FontStyle.Bold)),ForeColor=mint},20,16,250,44);
        Put(new Label{Text="Restore a separate library copy. Recovery keeps up to "+db.EditCopies+" prior edits per transcript for up to "+db.RecoveryDays+" days."},24,63,875,30);
        kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.AccessibleName="Recovery category";kind.FlatStyle=FlatStyle.Flat;
        kind.Items.AddRange(new[]{"All categories","Interrupted","Draft","Cancelled","Deleted","Edit","Original","Interrupted save"});
        Put(kind,24,102,365,32);
        list.BackColor=panel;list.ForeColor=Brand.Cream;list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;
        list.HorizontalScrollbar=true;list.AccessibleName="Recoverable transcripts";Put(list,24,144,365,290);
        preview.BackColor=panel;preview.ForeColor=Brand.Cream;preview.Font=Own(new Font("Segoe UI",12));
        preview.Multiline=true;preview.ReadOnly=true;preview.ScrollBars=ScrollBars.Vertical;preview.BorderStyle=BorderStyle.None;
        preview.AccessibleName="Recovered text";Put(preview,408,144,488,290);
        status.ForeColor=mint;Put(status,408,103,488,36);
        ButtonAt(recover,"Restore a copy",721,175,Restore);recover.BackColor=mint;recover.ForeColor=BackColor;
        ButtonAt(copy,"Copy text",592,119,()=>Clipboard.SetText(preview.Text));
        ButtonAt(erase,"Delete this copy",24,170,Delete);erase.ForeColor=Color.LightSalmon;
        files=db.Recovery();
        list.SelectedIndexChanged+=delegate{ReadSelected();};
        kind.SelectedIndexChanged+=delegate{RefreshList();};kind.SelectedIndex=0;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
    }
    void RefreshList(){
        list.Items.Clear();
        foreach(var f in files)if(kind.SelectedIndex==0||f.Kind==kind.Text)list.Items.Add(f);
        if(list.Items.Count>0)list.SelectedIndex=0;else ReadSelected();
    }
    void ReadSelected(){
        var file=list.SelectedItem as RecoveryFile;
        preview.Clear();recover.Enabled=copy.Enabled=erase.Enabled=false;
        status.Text="No copies in this view.";
        if(file!=null){
            try{
                var e=db.Preview(file);
                preview.Text=e.Conversation?Editing.Export(e.Title,e.Source,e.English,true):e.Source;
                status.Text=file.Kind+(File.Exists(file.Path+".vka")?" + audio":"")+"    ·    "+file.Time.ToLocalTime().ToString("g");
                recover.Enabled=erase.Enabled=true;copy.Enabled=preview.TextLength>0;
            }catch(Exception ex){status.Text=ex.Message;}
        }
        if(db.Unreadable>0)status.Text+="   ·   "+db.Unreadable+" unreadable";
    }
    void Restore(){
        Added=db.Recover((RecoveryFile)list.SelectedItem);
        DialogResult=DialogResult.OK;
    }
    void Delete(){
        var f=(RecoveryFile)list.SelectedItem;
        if(MessageBox.Show("Permanently erase this recovery copy and any attached audio?","Recovery",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        db.Purge(f);files.Remove(f);RefreshList();
    }
}

partial class StenoFox {
    SafetyText safety;
    bool faultShown,pointDirty;
    readonly System.Diagnostics.Stopwatch lastPoint=new System.Diagnostics.Stopwatch();
    string pendingId,pendingLanguage="en";
    void RecoveryError(Exception error){
        if(faultShown)return;
        faultShown=true;Notice("Recovery write failed. Copy your text before closing. "+error.Message);
    }
    void Point(bool force){
        if(safety==null||dictation==null||!pointDirty)return;
        if(!force&&lastPoint.IsRunning&&lastPoint.ElapsedMilliseconds<opts.CheckpointMs)return;
        lastPoint.Restart();
        string text=safety.Value;
        try{
            if(text.Length==0)archive.ClearPoint(dictation.Id,"Interrupted");
            else archive.Checkpoint(new Entry{Id=dictation.Id,When=dictation.When,Language=dictation.Language,Title=ShortTitle(text),Source=text},"Interrupted");
            pointDirty=false;
        }catch(Exception e){RecoveryError(e);}
    }
    static string ShortTitle(string text){
        var s=text.Replace("\r"," ").Replace("\n"," ").Trim();
        return s.Substring(0,Math.Min(s.Length,48));
    }
    void DraftPoint(string text){
        if(pendingId==null)return;
        try{
            if(text=="")archive.ClearPoint(pendingId,"Draft");
            else archive.Checkpoint(new Entry{Id=pendingId,Title=ShortTitle(text),Language=pendingLanguage,Source=text},"Draft");
        }catch(Exception e){RecoveryError(e);}
    }
    void OpenRecovery(){
        if(dialog||session!=null)return;
        dialog=true;Hide();
        try{
            if(preferences!=null)preferences.StopTest();
            using(var window=new RecoveryView(archive)){
                window.ShowDialog();
                if(window.Added!=null)Notice("Recovered a copy in Transcript library.");
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Recovery");}
        finally{dialog=false;Place();}
    }
    void CheckStartup(){
        try{
            var copies=archive.Recovery(true);
            if(opts.RecoveryReminder&&copies.Any(f=>f.Kind.StartsWith("Interrupted")||f.Kind=="Draft"))
                Notice("Unfinished text is available. Open Recovery from the tray or library.");
            else if(archive.Unreadable>0)Notice("Some recovery files could not be opened. They were left in place.");
        }catch(Exception e){RecoveryError(e);}
    }
}
