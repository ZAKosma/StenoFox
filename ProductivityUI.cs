using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

sealed class ProductivityWindow:OwnedForm {
    readonly DataGridView profiles=new DataGridView(),shortcuts=new DataGridView();
    static string Cell(DataGridViewRow r,int i){return Convert.ToString(r.Cells[i].Value)??"";}
    static int Choice(DataGridViewRow r,int i,string[] labels){int n=Array.IndexOf(labels,Cell(r,i));return n<0?-1:n-1;}
    static readonly string[] outputs={"Default","Live","On stop","Copy/review"},formats={"Default","Literal","Stop polish","Per pause"},refines={"Default","Off","On"};
    static void TextColumn(DataGridView grid,string name,int width){
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=name,Width=width,SortMode=DataGridViewColumnSortMode.NotSortable});
    }
    static void Choices(DataGridView grid,string name,string[] items,int width){
        var col=new DataGridViewComboBoxColumn{HeaderText=name,Width=width,FlatStyle=FlatStyle.Flat};col.Items.AddRange(items);grid.Columns.Add(col);
    }
    public ProductivityWindow(Archive db){
        Text="StenoFox / Productivity";ClientSize=new Size(875,470);MinimumSize=new Size(750,400);StartPosition=FormStartPosition.CenterParent;
        BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));
        var data=db.Productivity();
        var tabs=new TabControl{Dock=DockStyle.Fill};var a=new TabPage("App profiles");var b=new TabPage("Voice shortcuts");
        tabs.TabPages.Add(a);tabs.TabPages.Add(b);
        Setup(a,profiles,"Executable names from Task Manager (e.g. notepad.exe). Replacements: spoken=written; one pair per semicolon.");
        Setup(b,shortcuts,"Say each shortcut phrase alone. Expands finalized speech only; single-line text. Delete a row to remove a shortcut.");
        TextColumn(profiles,"Executable",180);Choices(profiles,"Output",outputs,120);Choices(profiles,"Formatting",formats,130);Choices(profiles,"Whisper final",refines,110);TextColumn(profiles,"Extra replacements",265);
        TextColumn(shortcuts,"Exact spoken phrase",280);TextColumn(shortcuts,"Insert this text",500);
        foreach(var p in data.Profiles)profiles.Rows.Add(p.App,outputs[p.Output+1],formats[p.Format+1],refines[p.Refine+1],p.Rules);
        foreach(var s in data.Shortcuts)shortcuts.Rows.Add(s.Spoken,s.Text);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=49,FlowDirection=FlowDirection.RightToLeft};
        var save=new Button{Text="Save changes",Width=138,Height=36,BackColor=Brand.Orange,ForeColor=Brand.Plum,FlatStyle=FlatStyle.Flat};
        var cancel=new Button{Text="Cancel",Width=100,Height=36,DialogResult=DialogResult.Cancel};footer.Controls.Add(save);footer.Controls.Add(cancel);
        Controls.Add(tabs);Controls.Add(footer);CancelButton=cancel;
        save.Click+=delegate{
            try{
                profiles.EndEdit();shortcuts.EndEdit();var next=new ProductivityBook();
                foreach(DataGridViewRow r in profiles.Rows)if(!r.IsNewRow&&Cell(r,0).Trim()!="")next.Profiles.Add(new AppProfile{App=Cell(r,0),Output=Choice(r,1,outputs),Format=Choice(r,2,formats),Refine=Choice(r,3,refines),Rules=Cell(r,4)});
                foreach(DataGridViewRow r in shortcuts.Rows)if(!r.IsNewRow&&(Cell(r,0)!=""||Cell(r,1)!=""))next.Shortcuts.Add(new VoiceShortcut{Spoken=Cell(r,0),Text=Cell(r,1)});
                db.SaveProductivity(next);DialogResult=DialogResult.OK;
            }catch(Exception e){MessageBox.Show(e.Message,"Productivity");}
        };
    }
    void Setup(TabPage page,DataGridView grid,string instruction){
        page.BackColor=Brand.Plum;var note=new Label{Dock=DockStyle.Top,Height=49,Text=instruction,ForeColor=Brand.Muted,Padding=new Padding(8)};
        grid.Dock=DockStyle.Fill;grid.BackgroundColor=Brand.Rail;grid.DefaultCellStyle.BackColor=Brand.Surface;grid.DefaultCellStyle.ForeColor=Brand.Cream;
        grid.SelectionMode=DataGridViewSelectionMode.RowHeaderSelect;grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;grid.RowTemplate.Height=30;
        page.Controls.Add(grid);page.Controls.Add(note);
    }
}
sealed class NotesWindow:OwnedForm {
    readonly Entry entry;
    readonly Archive archive;
    public Entry Saved;
    bool changed;
    readonly TextBox body=new TextBox(),model=new TextBox();
    readonly ComboBox template=new ComboBox();
    readonly Button generate=new Button(),ai=new Button(),cancel=new Button();
    readonly Label state=new Label();
    CancellationTokenSource cts;
    public NotesWindow(Archive db,Entry source){
        archive=db;entry=source;Text="StenoFox / Structured notes";ClientSize=new Size(780,610);MinimumSize=new Size(620,480);StartPosition=FormStartPosition.CenterParent;
        BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,Height=45};
        template.DropDownStyle=ComboBoxStyle.DropDownList;template.Items.AddRange(MeetingNotes.Templates);template.Width=155;template.SelectedIndex=0;
        generate.Text="Offline draft";generate.Width=130;ai.Text="Local AI draft";ai.Width=130;cancel.Text="Cancel AI";cancel.Enabled=false;cancel.Width=95;
        model.Width=170;model.Text="qwen2.5:3b";model.AccessibleName="Installed Ollama model";
        foreach(Control c in new Control[]{template,generate,model,ai,cancel}){c.Height=31;top.Controls.Add(c);}
        state.Dock=DockStyle.Top;state.Height=49;state.ForeColor=Brand.Muted;state.Text="Offline extracts quote potential actions. AI is optional; configure Ollama local-only before use.";
        body.Dock=DockStyle.Fill;body.Multiline=true;body.ScrollBars=ScrollBars.Vertical;body.AcceptsReturn=true;body.MaxLength=0;body.BackColor=Brand.Rail;body.ForeColor=Brand.Cream;
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
        var export=new Button{Text="Export TXT",Width=125,Height=34};var copy=new Button{Text="Copy notes",Width=125,Height=34};
        var save=new Button{Text="Save to library",Width=135,Height=34,BackColor=Brand.Orange,ForeColor=Brand.Plum,FlatStyle=FlatStyle.Flat};
        bottom.Controls.Add(export);bottom.Controls.Add(copy);bottom.Controls.Add(save);Controls.Add(body);Controls.Add(bottom);Controls.Add(state);Controls.Add(top);
        body.Text=MeetingNotes.Extract(entry,0);
        body.TextChanged+=delegate{changed=true;};
        generate.Click+=delegate{if(Replace())body.Text=MeetingNotes.Extract(entry,template.SelectedIndex);};
        ai.Click+=async delegate{
            if(!Replace())return;
            if(MessageBox.Show("Send the selected transcript to the local Ollama process? Confirm Ollama is configured with cloud features disabled (OLLAMA_NO_CLOUD=1) and the selected model is installed locally. Review generated notes for errors.","Local AI",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var name=model.Text.Trim();var idx=template.SelectedIndex;var text=MeetingNotes.Input(entry);
            var tokenSource=new CancellationTokenSource();cts=tokenSource;generate.Enabled=ai.Enabled=template.Enabled=model.Enabled=save.Enabled=false;body.ReadOnly=true;cancel.Enabled=true;state.Text="Generating locally…";
            try{var result=await Task.Run(()=>LocalNotes.Generate(name,text,idx,tokenSource.Token));if(!IsDisposed){body.Text=result;state.Text="AI draft — check against the source.";}}
            catch(Exception e){if(!IsDisposed)state.Text=tokenSource.IsCancellationRequested?"Cancelled; original notes retained.":e.Message;}
            finally{cts=null;tokenSource.Dispose();if(!IsDisposed){generate.Enabled=ai.Enabled=template.Enabled=model.Enabled=save.Enabled=true;body.ReadOnly=false;cancel.Enabled=false;}}
        };
        cancel.Click+=delegate{if(cts!=null)cts.Cancel();};
        FormClosing+=(o,e)=>{if(cts!=null){cts.Cancel();e.Cancel=true;state.Text="Cancelling local request… close again when finished.";return;}if(changed&&MessageBox.Show("Discard changes to the notes draft?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;};
        save.Click+=delegate{
            try{if(body.Text.Trim()=="")return;var row=Saved??new Entry{Title="Notes — "+entry.Title,Language=entry.Conversation&&!string.IsNullOrWhiteSpace(entry.English)?"en":entry.Language};row.Source=body.Text;
                if(Saved==null)archive.Save(row);else archive.SaveEdit(row);Saved=row;changed=false;state.Text="Notes saved as a separate protected library entry.";}catch(Exception ex){state.Text=ex.Message;}
        };
        copy.Click+=delegate{try{if(body.TextLength>0)Clipboard.SetText(body.Text);}catch(Exception ex){state.Text=ex.Message;}};
        export.Click+=delegate{using(var f=new SaveFileDialog{Filter="Text files|*.txt",FileName="StenoFox-notes.txt"})if(f.ShowDialog(this)==DialogResult.OK)try{File.WriteAllText(f.FileName,body.Text);changed=false;state.Text="Exported unencrypted text.";}catch(Exception ex){state.Text=ex.Message;}};
    }
    bool Replace(){return body.TextLength==0||MessageBox.Show("Replace the current notes draft?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
}
sealed class ContactLinksWindow:OwnedForm {
    public ContactLinksWindow(Archive db,Entry row){
        var book=db.Book();var contacts=book.Cards.Where(c=>c.Person).OrderBy(c=>c.Name).ToList();
        Text="StenoFox / Link contacts";ClientSize=new Size(420,400);StartPosition=FormStartPosition.CenterParent;BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));
        var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=Brand.Surface,ForeColor=Brand.Cream};
        foreach(var c in contacts)list.Items.Add(c,c.Links.Contains(row.Id));
        var tip=new Label{Dock=DockStyle.Top,Height=52,Text="Select contacts to link with this saved transcript. Create contacts through My words first.",ForeColor=Brand.Muted};
        var save=new Button{Dock=DockStyle.Bottom,Height=39,Text="Save links",BackColor=Brand.Orange,ForeColor=Brand.Plum};
        Controls.Add(list);Controls.Add(tip);Controls.Add(save);
        save.Click+=delegate{
            try{for(int i=0;i<contacts.Count;i++){var c=contacts[i];if(list.GetItemChecked(i)){if(!c.Links.Contains(row.Id))c.Links.Add(row.Id);}else c.Links.Remove(row.Id);}db.WriteBook(book);DialogResult=DialogResult.OK;}
            catch(Exception e){MessageBox.Show(e.Message,"Contacts");}
        };
    }
}
