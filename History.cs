using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;

sealed class History:OwnedForm {
    readonly Color bg=Brand.Plum, rail=Brand.Rail, surface=Brand.Surface,
        accent=Brand.Orange, muted=Brand.Muted, light=Brand.Cream;
    readonly Playback player=new Playback();
    readonly Archive db;
    readonly List<Entry> rows;
    readonly Panel pad=new Panel(),sidebar=new Panel(),paper=new Panel(),tools=new Panel(),finder=new Panel();
    readonly Label label=new Label(),stats=new Label(),status=new Label(),stamp=new Label(),empty=new Label(),matches=new Label();
    readonly TextBox query=new TextBox(),heading=new TextBox(),find=new TextBox(),replace=new TextBox();
    readonly RichTextBox src=new RichTextBox(),en=new RichTextBox();
    readonly ListBox list=new ListBox();
    readonly Button[] filters={new Button(),new Button(),new Button()};
    readonly Button notesButton=new Button(),contactsButton=new Button(),timeline=new Button(),pair=new Button(),original=new Button(),translated=new Button(),restore=new Button(),focus=new Button(),copy=new Button();
    readonly Timer autosave=new Timer{Interval=950};
    readonly ToolTip hints=new ToolTip();
    readonly Font bold,small;
    float scale;
    Entry row;
    int kind;
    volatile int generation;
    bool loading,dirty,zen,ready,showFind;
    RichTextBox editor;
    int D(int n){return (int)Math.Round(n*scale);}
    void At(Control c,int x,int y,int w,int h){c.SetBounds(D(x),D(y),D(w),D(h));}
    void Add(Control root,Control c,int x,int y,int w,int h){root.Controls.Add(c);At(c,x,y,w,h);}
    void Tagline(Control parent,Label l,string text,int x,int y,int w){
        l.Text=text;l.Font=small;l.ForeColor=muted;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;
        Add(parent,l,x,y,w,24);
    }
    void Style(Button b,bool on){b.BackColor=on?accent:surface;b.ForeColor=on?bg:light;}
    Button ActionButton(Control p,string text,int x,int y,int w,Action action,Button b=null){
        if(b==null)b=new Button();
        b.Text=text;b.Font=small;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        b.Click+=delegate{action();};Style(b,false);Add(p,b,x,y,w,32);return b;
    }
    void Box(Control p,TextBox box,string name,int x,int y,int w){
        box.AccessibleName=name;box.BackColor=surface;box.ForeColor=light;box.BorderStyle=BorderStyle.FixedSingle;
        box.AutoSize=false;box.MaxLength=0;Add(p,box,x,y,w,29);
    }
    readonly string microphone,language;
    public History(Archive archive,string device="",string code="en"){
        microphone=device;language=code;
        db=archive;autosave.Interval=db.SaveMs;rows=db.Load(true);Own(autosave);Own(hints);
        AutoScaleMode=AutoScaleMode.None;
        using(var g=CreateGraphics())scale=g.DpiX/96f;
        Font=Own(new Font("Segoe UI",10));small=Own(new Font("Segoe UI",9));bold=Own(new Font("Segoe UI",10,FontStyle.Bold));
        BackColor=bg;ForeColor=light;Text="StenoFox   /   Transcript library";
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(D(900),D(555));ClientSize=new Size(D(1060),D(670));
        sidebar.BackColor=rail;Controls.Add(sidebar);
        var brand=new Label{Text="Transcripts",Font=Own(new Font("Segoe UI",17,FontStyle.Bold)),ForeColor=light};
        Add(sidebar,brand,16,17,149,40);
        ActionButton(sidebar,"My words",166,18,106,MyWords);
        Tagline(sidebar,label,"Search text, speaker, contact…",18,62,256);
        Box(sidebar,query,"Search transcript library",18,91,254);
        for(int i=0;i<3;i++){
            int n=i;ActionButton(sidebar,new[]{"All","Dictation","Translated"}[i],new[]{18,75,168}[i],132,new[]{51,87,104}[i],()=>{kind=n;Filter();},filters[i]);
        }
        list.AccessibleName="Transcript history";list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=D(69);
        list.BackColor=rail;list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;list.DrawItem+=DrawRow;
        sidebar.Controls.Add(list);
        Tagline(sidebar,matches,"",18,0,250);
        recovery=ActionButton(sidebar,"Recovery",160,0,112,RecoverText);recovery.ForeColor=accent;
        hints.SetToolTip(query,"AND terms; quotes for phrases. title:, lang:, speaker:, contact:, type:dictation, has:audio.");query.MaxLength=500;query.TextChanged+=delegate{Filter();};
        list.SelectedIndexChanged+=delegate{
            if(loading||list.SelectedItem==null)return;
            var next=(Entry)list.SelectedItem;
            if(next==row)return;
            if(!Save()||!Open(next)){loading=true;list.SelectedItem=row;loading=false;}
        };
        empty.TextAlign=ContentAlignment.MiddleCenter;empty.ForeColor=muted;empty.Text="Your saved transcripts will appear here.";
        Controls.Add(empty);Controls.Add(paper);
        Tagline(paper,stamp,"",0,0,430);
        ActionButton(paper,"Focus",0,0,85,()=>{zen=!zen;LayoutEditor();},focus);
        ActionButton(paper,"Notes",0,0,83,OpenNotes,notesButton);
        ActionButton(paper,"Link contacts",0,0,108,()=>{if(row!=null&&Save())try{using(var f=new ContactLinksWindow(db,row))f.ShowDialog(this);Filter();}catch(Exception e){status.Text=e.Message;}},contactsButton);
        Box(paper,heading,"Transcript title",0,46,500);
        heading.Font=Own(new Font("Segoe UI",17,FontStyle.Bold));heading.BackColor=bg;heading.BorderStyle=BorderStyle.None;
        heading.MaxLength=220;hints.SetToolTip(heading,"Edit title");
        paper.Controls.Add(tools);
        ActionButton(tools,"Undo",0,0,58,()=>{editor.Focus();if(editor.CanUndo)editor.Undo();});
        ActionButton(tools,"Redo",64,0,58,()=>{editor.Focus();if(editor.CanRedo)editor.Redo();});
        ActionButton(tools,"Find",128,0,55,()=>ShowFind(!showFind));
        var clean=ActionButton(tools,"Clean spacing",189,0,112,Clean);
        hints.SetToolTip(clean,"Trim excess spaces and blank lines in the selection or active text.");
        ActionButton(tools,"Copy",307,0,73,CopyText,copy);
        ActionButton(tools,"Export TXT",386,0,96,Export);
        ActionButton(tools,"Restore",488,0,78,Restore,restore);
        hints.SetToolTip(restore,"Restore the version from before the first edit in this release.");
        paper.Controls.Add(finder);
        Box(finder,find,"Find text",0,0,146);Box(finder,replace,"Replacement",153,0,140);
        Tagline(finder,new Label(),"Find",0,33,146);Tagline(finder,new Label(),"Replace with",153,33,140);
        ActionButton(finder,"Next",300,0,59,Next);
        ActionButton(finder,"Replace",365,0,77,ReplaceOne);
        ActionButton(finder,"Replace all",448,0,94,ReplaceEvery);
        ActionButton(finder,"×",548,0,30,()=>ShowFind(false));
        find.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Next();}};
        ActionButton(paper,"Original",0,0,112,()=>Switch(src),original);
        ActionButton(paper,"English",118,0,104,()=>Switch(en),translated);
        ActionButton(paper,"Copy both",230,0,99,()=>{
            try{Clipboard.SetText(Editing.Windows(en.Text+"\n\n"+src.Text));status.Text="Copied both texts";}
            catch{status.Text="Clipboard busy";}
        },pair);
        ActionButton(paper,"Timeline",336,0,89,OpenTimeline,timeline);
        paper.Controls.Add(player);player.Font=small;
        player.Removed=delegate{LayoutEditor();list.Invalidate();status.Text="Recording removed";};
        pad.BackColor=rail;paper.Controls.Add(pad);
        var writing=Own(new Font("Segoe UI",13));
        foreach(var t in new[]{src,en}){
            t.AccessibleName=t==src?"Original transcript":"English translation";
            t.BackColor=rail;t.ForeColor=light;t.Font=writing;t.BorderStyle=BorderStyle.None;
            t.DetectUrls=false;t.EnableAutoDragDrop=false;t.HideSelection=false;t.MaxLength=int.MaxValue;
            t.ScrollBars=RichTextBoxScrollBars.Vertical;t.WordWrap=true;
            t.TextChanged+=delegate{Changed();};
            t.KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.V){e.SuppressKeyPress=true;try{if(Clipboard.ContainsText())t.SelectedText=Clipboard.GetText();}catch{status.Text="Clipboard unavailable";}}};
            player.Link(t);pad.Controls.Add(t);
        }
        heading.TextChanged+=delegate{Changed();};
        Tagline(paper,stats,"",0,0,280);
        Tagline(paper,status,"",0,0,290);status.ForeColor=accent;
        save=ActionButton(paper,"Save",0,0,90,()=>Save());Style(save,true);
        remove=ActionButton(paper,"Delete",0,0,78,Delete);remove.ForeColor=Color.LightSalmon;
        autosave.Tick+=delegate{autosave.Stop();Save();};
        FormClosing+=(o,e)=>{if(!Save()&&MessageBox.Show("The last changes could not be saved. Close and discard unsaved edits?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){e.Cancel=true;return;}generation++;autosave.Stop();player.StopAudio();};
        ready=true;Resize+=delegate{LayoutEditor();};
        Filter();if(rows.Count>0)Open(rows[0]);else LayoutEditor();
    }
    readonly Button save,remove,recovery;
    void OpenNotes(){
        if(row==null||!Save())return;
        using(var f=new NotesWindow(db,row)){
            f.ShowDialog(this);
            if(f.Saved!=null){rows.Insert(0,f.Saved);kind=0;query.Clear();Filter();Open(f.Saved);}
        }
    }
    void OpenTimeline(){
        if(row==null||!row.Conversation)return;
        var field=TurnTags.Tag.IsMatch(editor.Text)?editor:src;
        if(!TurnTags.Tag.IsMatch(field.Text)){status.Text="No speaker timestamps.";return;}
        using(var f=new TurnBrowser(field.Text,player.Attached)){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            Switch(field);field.Focus();field.Select(f.Selected.Index,f.Selected.Length);field.ScrollToCaret();
            if(f.Listen)player.PlayFrom(f.Selected.Seconds*32000);
        }
    }
    void MyWords(){
        if(!Save())return;
        try{
            string id=row==null?null:row.Id;
            using(var f=new PersonalView(db,0,microphone,language))f.ShowDialog(this);
            var updated=db.Load(true);
            Open(null);rows.Clear();rows.AddRange(updated);Filter();
            Open(rows.Find(x=>x.Id==id));
        }catch(Exception ex){MessageBox.Show(ex.Message,"My words");}
    }
    void RecoverText(){
        if(!Save())return;
        try{
            using(var f=new RecoveryView(db)){
                f.ShowDialog(this);
                if(f.Added!=null){
                    rows.Insert(0,f.Added);kind=0;query.Clear();Filter();Open(f.Added);
                }
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Recovery");}
    }
    void LayoutEditor(){
        if(!ready)return;
        int w=(int)(ClientSize.Width/scale),h=(int)(ClientSize.Height/scale);
        sidebar.Visible=!zen;At(sidebar,0,0,290,h);At(list,8,180,274,h-235);At(matches,18,h-43,138,25);At(recovery,160,h-48,112,32);
        int left=zen?32:314,pw=w-left-24;
        At(paper,left,18,pw,h-36);At(empty,left,18,pw,h-36);
        paper.Visible=row!=null;empty.Visible=row==null;
        focus.Text=zen?"Exit focus":"Focus";
        At(focus,pw-94,0,94,32);At(notesButton,pw-184,0,83,32);At(contactsButton,pw-298,0,108,32);At(stamp,0,2,Math.Max(1,pw-310),26);
        At(heading,0,44,pw,40);At(tools,0,95,pw,34);
        finder.Visible=showFind;At(finder,0,138,pw,58);
        int y=showFind?202:140;
        At(original,0,y,112,32);At(translated,118,y,104,32);
        At(pair,230,y,99,32);timeline.Visible=row!=null&&row.Conversation;At(timeline,336,y,89,32);At(stats,timeline.Visible?432:336,y,Math.Max(1,pw-(timeline.Visible?432:336)),32);stats.TextAlign=ContentAlignment.MiddleRight;
        if(player.Attached){At(player,0,y+39,pw,35);y+=40;}
        At(pad,0,y+43,pw,h-y-135);
        foreach(var t in new[]{src,en})At(t,18,14,pw-28,h-y-163);
        At(status,0,h-70,pw-190,32);At(remove,pw-178,h-70,78,32);At(save,pw-92,h-70,92,32);
    }
    void DrawRow(object o,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=list.Items.Count)return;
        var item=(Entry)list.Items[e.Index];
        var r=e.Bounds;bool active=item==row;
        using(var b=new SolidBrush(active?Brand.Selected:rail))e.Graphics.FillRectangle(b,r);
        if(active)using(var b=new SolidBrush(accent))e.Graphics.FillRectangle(b,r.Left,r.Top,D(3),r.Height);
        var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics,item.Title==""?"Untitled":item.Title,bold,new Rectangle(D(12),r.Y+D(7),r.Width-D(22),D(25)),light,flags);
        string detail=item.When.ToLocalTime().ToString("MMM d, yyyy   HH:mm")+"    ·    "+(item.Conversation?item.Language:"Dictation / "+LanguageSupport.Name(item.Language))+(db.HasAudio(item)?"   ·   Audio":"");
        TextRenderer.DrawText(e.Graphics,detail,small,new Rectangle(D(12),r.Y+D(33),r.Width-D(20),D(24)),active?accent:muted,flags);
    }
    async void Filter(){
        int token=++generation;
        for(int i=0;i<3;i++)Style(filters[i],i==kind);
        string q=query.Text.Trim();
        var candidates=rows.FindAll(e=>kind==0||(kind==2)==e.Conversation);
        if(q!=""){
            matches.Text="Searching…";await Task.Delay(230);
            if(token!=generation||IsDisposed)return;
            candidates=await Task.Run(()=>{
                var result=new List<Entry>();
                SearchPlan plan;PersonalBook contacts=null;try{plan=new SearchPlan(q);}catch{return result;}
                try{contacts=db.Book();}catch{}
                foreach(var item in candidates){
                    if(token!=generation)break;
                    if(db.Search(item,plan,contacts))result.Add(item);
                }
                return result;
            });
        }
        if(token!=generation||IsDisposed)return;
        loading=true;list.BeginUpdate();list.Items.Clear();
        foreach(var item in candidates)list.Items.Add(item);
        list.SelectedIndex=row==null?-1:list.Items.IndexOf(row);
        list.EndUpdate();loading=false;
        matches.Text=(candidates.Count==0?"No matches":candidates.Count+" of "+rows.Count+" entries")+(db.Errors==0?"":"   ·   "+db.Errors+" unreadable");
    }
    bool Open(Entry next){
        try{if(next!=null)db.Open(next);}
        catch(Exception e){MessageBox.Show(e.Message,"Cannot open transcript");return false;}
        if(row!=null&&next!=row)row.Unload();
        row=next;player.Attach(db,row);loading=true;dirty=false;
        list.SelectedIndex=row==null?-1:list.Items.IndexOf(row);list.Invalidate();
        if(row==null){src.Clear();en.Clear();heading.Clear();zen=false;loading=false;LayoutEditor();return true;}
        heading.Text=row.Title;src.Text=row.Source;en.Text=row.English;
        src.ClearUndo();en.ClearUndo();heading.ClearUndo();
        stamp.Text=(row.Conversation?"TRANSLATION    /    "+row.Language:"DICTATION / "+LanguageSupport.Name(row.Language))+"     ·     "+row.When.ToLocalTime().ToString("MMM d, yyyy   HH:mm");
        original.Text=row.Conversation?"Original":"Transcript";translated.Visible=pair.Visible=row.Conversation;
        restore.Enabled=db.HasOriginal(row);
        status.Text=player.Attached&&row.Conversation?"Double-click a timestamp to play":"Saved locally";loading=false;Switch(src);LayoutEditor();
        return true;
    }
    void Switch(RichTextBox box){
        editor=box;src.Visible=box==src;en.Visible=box==en;Style(original,box==src);Style(translated,box==en);
        Stats();
    }
    void Stats(){
        string text=editor.Text;
        stats.Text=Editing.Words(text).ToString("N0")+" words   ·   "+text.Length.ToString("N0")+" characters";
    }
    void Changed(){
        if(loading||row==null)return;
        dirty=true;status.Text="Editing…";if(!autosave.Enabled)autosave.Start();
    }
    bool Save(){
        autosave.Stop();
        if(!dirty||row==null)return true;
        try{
            Stats();
            var next=new Entry{Id=row.Id,When=row.When,Language=row.Language,Conversation=row.Conversation,
                Title=heading.Text.Trim(),Source=Editing.Windows(src.Text),English=Editing.Windows(en.Text)};
            db.SaveEdit(next);
            row.Title=next.Title;row.Source=next.Source;row.English=next.English;
            dirty=false;restore.Enabled=true;list.Invalidate();status.Text="Saved locally   ·   "+DateTime.Now.ToString("HH:mm:ss");
            if(query.Text.Trim()!="")Filter();
            return true;
        }catch(Exception e){status.Text="Unsaved   ·   Ctrl+S to retry";hints.SetToolTip(status,e.Message);return false;}
    }
    void ShowFind(bool on){
        showFind=on;LayoutEditor();
        if(on){find.Focus();find.SelectAll();}else editor.Focus();
    }
    void Next(){
        string term=find.Text;if(term==""){find.Focus();return;}
        string text=editor.Text;
        int offset=Math.Min(text.Length,editor.SelectionStart+editor.SelectionLength);
        int pos=text.IndexOf(term,offset,StringComparison.OrdinalIgnoreCase);
        if(pos<0)pos=text.IndexOf(term,StringComparison.OrdinalIgnoreCase);
        if(pos<0){status.Text="No match in this text";return;}
        editor.Select(pos,term.Length);editor.ScrollToCaret();status.Text="Match at character "+(pos+1);
    }
    void ReplaceOne(){
        if(find.Text!=""&&string.Equals(editor.SelectedText,find.Text,StringComparison.OrdinalIgnoreCase))
            editor.SelectedText=replace.Text;
        Next();
    }
    void ReplaceEvery(){
        int n;string text=Editing.ReplaceAll(editor.Text,find.Text,replace.Text,out n);
        if(n==0){status.Text="No matches";return;}
        if(MessageBox.Show("Replace "+n+" matches in the visible text?","StenoFox",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        editor.SelectAll();editor.SelectedText=text;editor.Focus();
    }
    void Clean(){
        if(editor.SelectionLength==0)editor.SelectAll();
        string clean=Editing.Clean(editor.SelectedText);
        if(clean!=editor.SelectedText)editor.SelectedText=clean;
        editor.Focus();
    }
    void CopyText(){
        string s=editor.SelectionLength>0?editor.SelectedText:editor.Text;
        if(s.Length==0)return;
        try{Clipboard.SetText(Editing.Windows(s));status.Text=editor.SelectionLength>0?"Copied selection":"Copied text";}
        catch{status.Text="Clipboard busy";}
    }
    void Export(){
        using(var file=new SaveFileDialog{Title="Export unencrypted text",Filter="Plain text (*.txt)|*.txt",FileName="StenoFox-"+row.When.ToLocalTime().ToString("yyyyMMdd-HHmm")+".txt"}){
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            try{File.WriteAllText(file.FileName,Editing.Export(heading.Text,src.Text,en.Text,row.Conversation),new UTF8Encoding(false));status.Text="Exported plain text";}
            catch(Exception ex){MessageBox.Show(ex.Message,"Export failed");}
        }
    }
    void Restore(){
        if(!Save()||MessageBox.Show("Replace the title and all text with the version from before the first edit in this release?","Restore transcript",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            var old=db.Original(row);heading.Text=old.Title;src.Text=old.Source;en.Text=old.English;
            if(Save())status.Text="Restored and saved";
        }catch(Exception ex){MessageBox.Show(ex.Message,"Restore failed");}
    }
    void Delete(){
        if(!Save())return;
        if(MessageBox.Show("Move this transcript and any attached audio to Recovery for "+db.RecoveryDays+" days?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            autosave.Stop();player.StopAudio();db.Trash(row);rows.Remove(row);loading=true;list.Items.Remove(row);loading=false;
            Open(null);Filter();
            if(list.Items.Count>0)Open((Entry)list.Items[0]);
        }catch(Exception ex){MessageBox.Show(ex.Message,"Delete failed");}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(row!=null){
            if(key==(Keys.Control|Keys.S)){Save();return true;}
            if(key==(Keys.Control|Keys.F)){ShowFind(true);return true;}
            if(key==(Keys.Control|Keys.H)){ShowFind(true);replace.Focus();return true;}
            if(key==Keys.Escape&&showFind){ShowFind(false);return true;}
            if(key==Keys.F11||(key==Keys.Escape&&zen)){zen=!zen;LayoutEditor();return true;}
        }
        if(key==(Keys.Control|Keys.L)){zen=false;LayoutEditor();query.Focus();query.SelectAll();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
