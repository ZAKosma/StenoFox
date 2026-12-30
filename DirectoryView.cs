using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

partial class StenoFox {
    void DirectoryView(int page){
        if(session!=null||dialog)return;
        if(preferences!=null)preferences.StopTest();
        ReleaseDecoder();dialog=true;Hide();
        try{using(var f=new PersonalView(archive,page,opts.Mic,opts.DictationCode))f.ShowDialog();}
        catch(Exception e){MessageBox.Show(e.Message,"Personal dictionary");}
        finally{personal=null;dialog=false;Place();}
    }
}
sealed class PersonalView:OwnedForm {
    readonly Color mint=Brand.Orange,surface=Brand.Surface,muted=Brand.Muted;
    readonly Archive db;
    readonly PersonalBook book;
    readonly Panel cards=new Panel(),insights=new Panel();
    readonly Button[] tabs={new Button(),new Button(),new Button()};
    readonly TextBox search=new TextBox(),name=new TextBox(),aliases=new TextBox(),group=new TextBox(),mail=new TextBox(),phone=new TextBox(),notes=new TextBox(),wordSearch=new TextBox();
    readonly ListBox list=new ListBox(),mentions=new ListBox();
    readonly CheckBox auto=new CheckBox(),showAll=new CheckBox();
    readonly ListView freq=new ListView();
    readonly ComboBox range=new ComboBox(),unit=new ComboBox();
    readonly Label heading=new Label(),summary=new Label(),status=new Label(),role=new Label(),info=new Label(),metrics=new Label();
    readonly Label hint=new Label(); 
    readonly Button teach=new Button(),delete=new Button(),link=new Button(),rename=new Button(),open=new Button();
    int page;
    volatile int version;
    bool changing,dirty;
    Card current;
    Usage usage;
    void Put(Control p,Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);p.Controls.Add(c);}
    void Caption(Control p,Label l,string text,int x,int y,int w,int h=25){
        l.Text=text;l.ForeColor=muted;l.AutoEllipsis=true;Put(p,l,x,y,w,h);
    }
    void Box(Control p,TextBox t,string hint,int x,int y,int w,int h=29){
        t.AccessibleName=hint;t.Multiline=h>30;t.AutoSize=false;t.BackColor=surface;t.ForeColor=Brand.Cream;
        t.BorderStyle=BorderStyle.FixedSingle;t.MaxLength=t.Multiline?12000:400;
        if(t.Multiline)t.ScrollBars=ScrollBars.Vertical;
        Put(p,t,x,y,w,h);
    }
    void Style(Button b,bool on){b.BackColor=on?mint:surface;b.ForeColor=on?BackColor:Brand.Cream;}
    void Btn(Control p,string title,int x,int y,int w,Action click,Button b=null,bool primary=false){
        b=b??new Button();b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        Style(b,primary);b.Click+=delegate{try{click();}catch(Exception ex){MessageBox.Show(ex.Message,"StenoFox");}};
        Put(p,b,x,y,w,35);
    }
    void Choices(ComboBox c,int x,int width,params string[] labels){
        c.DropDownStyle=ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;
        c.Items.AddRange(labels);c.SelectedIndex=0;Put(insights,c,x,95,width,30);
    }
    public PersonalView(Archive archive,int start,string microphone="",string language="en"){
        db=archive;book=db.Book();
        Text="StenoFox   /   Personal workspace";BackColor=Brand.Plum;ForeColor=Brand.Cream;
        Font=Own(new Font("Segoe UI",10));ClientSize=new Size(974,654);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;AutoScroll=true;
        Put(this,Brand.Logo(),23,16,42,42);
        Caption(this,new Label{Font=Own(new Font("Segoe UI",14,FontStyle.Bold))},"My StenoFox",75,21,205,37);
        for(int i=0;i<3;i++){int n=i;Btn(this,new[]{"Dictionary","Contacts","Word usage"}[i],481+159*i,19,151,()=>Go(n),tabs[i]);}
        Put(this,cards,24,76,926,556);Put(this,insights,24,76,926,556);
        foreach(var l in new[]{list,mentions}){
            l.BackColor=surface;l.ForeColor=Brand.Cream;l.BorderStyle=BorderStyle.None;l.HorizontalScrollbar=true;l.IntegralHeight=false;
        }
        Caption(cards,new Label(),"Search saved entries",0,0,245);Box(cards,search,"Search entries",0,27,236);
        Put(cards,list,0,69,236,376);
        Btn(cards,"New entry",0,460,114,()=>{if(LeaveCard())ShowCard(null);},null,true);
        Btn(cards,"Delete",122,460,114,Delete,delete);
        Caption(cards,new Label(),"Local to this Windows account",0,512,235,42);
        Caption(cards,heading,"",262,0,345);Box(cards,name,"Preferred name",262,27,332);
        Caption(cards,role,"",610,0,310);Box(cards,group,"Group or organization",610,27,315);
        Caption(cards,new Label(),"Also known as   ·   separate spellings or mishearings with ;",262,68,650);
        Box(cards,aliases,"Aliases",262,94,663);
        Box(cards,mail,"Email",262,156,335);Box(cards,phone,"Phone",611,156,314);
        Caption(cards,hint,"Add the spellings StenoFox hears. For a spoken example, use My pronunciation in the tray menu.",262,136,650,54);
        list.AccessibleName="Entries";mentions.AccessibleName="Saved transcripts";
        Caption(cards,info,"Email                                                         Phone",262,130,662);
        Caption(cards,new Label(),"Notes",262,194,640);Box(cards,notes,"Notes",262,219,663,58);
        auto.Text="Use preferred spelling in dictation";Put(cards,auto,262,290,320,32);
        Btn(cards,"Teach pronunciation",588,288,192,()=>{
            if(current.Name.Length>80)throw new Exception("Training supports up to 80 characters.");
            using(var f=new Trainer(microphone,current.Name,language))f.ShowDialog(this);
        },teach);
        Btn(cards,"Save entry",790,288,135,Save, null,true);
        Caption(cards,summary,"",262,342,424);
        showAll.Text="Show all to link";Put(cards,showAll,747,337,178,29);
        Put(cards,mentions,262,372,663,103);
        Btn(cards,"Read transcript",262,487,146,ReadEntry,open);
        Btn(cards,"Link",418,487,101,ToggleLink,link);
        Btn(cards,"Rename in transcript",530,487,212,Rewrite,rename);
        Btn(cards,"Copy details",753,487,172,CopyDetails);
        Caption(cards,status,"",262,531,663);status.ForeColor=mint;
        foreach(var field in new[]{name,aliases,group,mail,phone,notes})field.TextChanged+=delegate{Changed();};
        auto.CheckedChanged+=delegate{Changed();};
        search.TextChanged+=delegate{Populate();};
        list.SelectedIndexChanged+=delegate{
            if(changing||list.SelectedItem==null||list.SelectedItem==current)return;
            if(LeaveCard())ShowCard((Card)list.SelectedItem);else{changing=true;list.SelectedItem=current;changing=false;}
        };
        showAll.CheckedChanged+=delegate{if(!changing)Scan();};
        mentions.SelectedIndexChanged+=delegate{Actions();};
        mentions.DoubleClick+=delegate{if(open.Enabled)open.PerformClick();};
        FormClosing+=(o,e)=>{if(!LeaveCard())e.Cancel=true;else version++;};
        Caption(insights,metrics,"",0,0,925,46);metrics.Font=Own(new Font("Segoe UI",12,FontStyle.Bold));metrics.ForeColor=mint;
        Caption(insights,new Label(),"Saved dictations only, including edits. Translated conversations are excluded. Words are counted from text, not recording time.",0,50,912,41);
        Choices(range,0,181,"All dates","Last 7 days","Last 30 days","Today");
        Choices(unit,195,183,"Common words","Two-word phrases");
        Caption(insights,new Label(),"Filter",405,98,55);Box(insights,wordSearch,"Filter usage",453,95,234);
        Btn(insights,"Add to dictionary",705,91,213,AddWord,null,true);
        freq.View=View.Details;freq.FullRowSelect=true;freq.HideSelection=false;freq.MultiSelect=false;
        freq.BackColor=surface;freq.ForeColor=Brand.Cream;freq.BorderStyle=BorderStyle.None;
        freq.Columns.Add("Word or phrase",390);freq.Columns.Add("Occurrences",152);freq.Columns.Add("Dictations",155);freq.Columns.Add("Per 1,000 words",180);
        Put(insights,freq,0,143,920,367);freq.DoubleClick+=delegate{AddWord();};
        Caption(insights,new Label(),"Most frequent first   ·   Up to 1,000 matching results. Double-click to create a dictionary entry.",0,523,912);
        range.SelectedIndexChanged+=delegate{Stats();};unit.SelectedIndexChanged+=delegate{Rank();};wordSearch.TextChanged+=delegate{Rank();};
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Shown+=delegate{Go(start);};
    }
    bool People{get{return page==1;}}
    void Go(int n){
        if(!LeaveCard())return;
        version++;page=n;dirty=false;usage=null;
        for(int i=0;i<3;i++)Style(tabs[i],n==i);
        cards.Visible=n!=2;insights.Visible=n==2;
        if(n==2){Stats();return;}
        heading.Text=People?"Preferred name":"Preferred spelling";
        role.Text=People?"Organization or role":"Category";
        mail.Visible=phone.Visible=info.Visible=People;
        hint.Visible=!People;
        search.Clear();current=null;Populate();ShowCard(list.Items.Count==0?null:(Card)list.Items[0]);
    }
    void Populate(){
        changing=true;list.BeginUpdate();list.Items.Clear();
        foreach(var c in book.Cards.Where(c=>c.Person==People).OrderBy(c=>c.Name)){
            if((c.Name+" "+c.Aliases+" "+c.Group+" "+c.Email+" "+c.Phone+" "+c.Notes).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0)list.Items.Add(c);
        }
        if(current!=null&&list.Items.Contains(current))list.SelectedItem=current;
        list.EndUpdate();changing=false;
    }
    void ShowCard(Card c){
        changing=true;current=c;var data=c??new Card{Auto=!People};
        list.SelectedItem=c;name.Text=data.Name;aliases.Text=data.Aliases;group.Text=data.Group;
        mail.Text=data.Email;phone.Text=data.Phone;notes.Text=data.Notes;auto.Checked=data.Auto;showAll.Checked=false;
        status.Text=c==null?"Enter a spelling and save to see matching transcripts.":"Saved locally";
        dirty=changing=false;delete.Enabled=c!=null;Scan();
        if(c==null)name.Focus();
    }
    bool LeaveCard(){return !dirty||MessageBox.Show("Discard unsaved entry changes?","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    void Changed(){if(!changing){dirty=true;status.Text="Unsaved changes";Actions();}}
    void Save(){
        var c=new Card{Name=name.Text.Trim(),Aliases=aliases.Text.Trim(),Group=group.Text.Trim(),Person=People,
            Email=mail.Text.Trim(),Phone=phone.Text.Trim(),Notes=notes.Text,Auto=auto.Checked};
        if(book.Cards.Any(x=>x!=current&&x.Person==People&&x.Name.Equals(c.Name,StringComparison.OrdinalIgnoreCase)))throw new Exception("This entry already exists. Edit it from the list.");
        if(current!=null){
            c.Links=current.Links;
            if(!c.Names().Contains(current.Name,StringComparer.OrdinalIgnoreCase)&&
                MessageBox.Show("Keep “"+current.Name+"” as an alias so earlier mentions stay connected?","Rename",MessageBoxButtons.YesNo)==DialogResult.Yes)
                c.Aliases=(c.Aliases+"; "+current.Name).Trim(';',' ');
        }
        var next=new PersonalBook();next.Cards.AddRange(book.Cards.Where(x=>x!=current));next.Cards.Add(c);
        db.WriteBook(next);book.Cards=next.Cards;search.Clear();Populate();ShowCard(c);
    }
    void Delete(){
        if(current==null||MessageBox.Show("Delete this entry and its links? Transcripts will stay unchanged.","StenoFox",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        var next=new PersonalBook();next.Cards.AddRange(book.Cards.Where(x=>x!=current));db.WriteBook(next);
        book.Cards=next.Cards;ShowCard(null);Populate();
    }
    void Actions(){
        teach.Enabled=current!=null&&!dirty;
        var e=mentions.SelectedItem as Entry;
        open.Enabled=e!=null;link.Enabled=rename.Enabled=e!=null&&current!=null&&!dirty;
        link.Text=e!=null&&current!=null&&current.Links.Contains(e.Id)?"Unlink":"Link";
    }
    async void Scan(){
        int token=++version;
        mentions.Items.Clear();Actions();
        var card=current;if(card==null){summary.Text="No entry selected";return;}
        bool include=showAll.Checked;var ids=new HashSet<string>(card.Links);
        summary.Text="Checking local history…";
        try{
            int hits=0,errors=0;
            var found=await Task.Run(()=>{
                var re=card.Pattern();var rows=new List<Entry>();
                foreach(var e in db.ScanSaved(()=>token!=version,()=>errors++)){
                    if(token!=version)break;
                    try{
                        int n=re.Matches(e.Source).Count+re.Matches(e.English).Count;
                        hits+=n;
                        if(include||n>0||ids.Contains(e.Id)||re.IsMatch(e.Title))rows.Add(e);
                        e.Unload();
                    }catch{errors++;}
                }
                return rows.OrderByDescending(x=>x.When).ToList();
            });
            if(token!=version||IsDisposed)return;
            mentions.BeginUpdate();foreach(var e in found)mentions.Items.Add(e);mentions.EndUpdate();
            if(found.Count>0)mentions.SelectedIndex=0;
            summary.Text=found.Count+" shown   ·   "+hits+" text matches"+(errors>0?"   ·   "+errors+" skipped":"");
        }catch(Exception ex){if(token==version)summary.Text=ex.Message;}
    }
    void ToggleLink(){
        var id=((Entry)mentions.SelectedItem).Id;bool had=current.Links.Contains(id);
        if(had)current.Links.Remove(id);else current.Links.Add(id);
        try{db.WriteBook(book);}catch{if(had)current.Links.Add(id);else current.Links.Remove(id);throw;}
        status.Text=had?"Manual link removed. Name matches still appear.":"Linked to this entry.";Scan();
    }
    void CopyDetails(){
        string s=string.Join(Environment.NewLine,new[]{name.Text,group.Text,mail.Text,phone.Text,notes.Text}.Where(x=>x!=""));
        if(s!=""){Clipboard.SetText(s);status.Text="Details copied.";}
    }
    string Content(Entry e){return Editing.Export(e.Title,e.Source,e.English,e.Conversation);}
    bool Preview(Entry before,Entry after,int changes){
        using(var f=new OwnedForm()){
            f.Text=after==null?before.ToString():"Review spelling changes   /   "+before.Title;
            f.Font=Font;f.BackColor=BackColor;f.ForeColor=ForeColor;f.StartPosition=FormStartPosition.CenterParent;
            f.ClientSize=new Size(after==null?660:930,510);
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=after==null?1:2,RowCount=3};
            f.Controls.Add(grid);
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute,32));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
            for(int i=0;i<grid.ColumnCount;i++){
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/grid.ColumnCount));
                grid.Controls.Add(new Label{Text=i==0?"Saved transcript":"After applying all "+changes+" changes",Dock=DockStyle.Fill},i,0);
                grid.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=surface,ForeColor=ForeColor,Text=Content(i==0?before:after)},i,1);
            }
            var cancel=new Button{Text=after==null?"Close":"Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
            grid.Controls.Add(cancel,0,2);f.CancelButton=cancel;
            if(after!=null){
                var apply=new Button{Text="Apply to this transcript",Dock=DockStyle.Fill,DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat};
                Style(apply,true);grid.Controls.Add(apply,1,2);
            }
            return f.ShowDialog(this)==DialogResult.OK;
        }
    }
    void ReadEntry(){Preview(db.ReadCopy(((Entry)mentions.SelectedItem).Id),null,0);}
    void Rewrite(){
        var e=db.ReadCopy(((Entry)mentions.SelectedItem).Id);int changes;
        var next=current.Rewrite(e,out changes);
        if(changes==0){status.Text="No matching spellings need changing.";return;}
        if(!Preview(e,next,changes))return;
        var check=db.ReadCopy(e.Id);
        if(check.Source!=e.Source||check.English!=e.English||check.Title!=e.Title)throw new Exception("Transcript changed. Review again.");
        db.SaveEdit(next);Scan();status.Text="Saved "+changes+" changes. Previous text is in Recovery.";
    }
    async void Stats(){
        int token=++version;usage=null;freq.Items.Clear();metrics.Text="Counting words…";
        int days=new[]{0,7,30,1}[range.SelectedIndex];
        var start=days==0?DateTime.MinValue:DateTime.Today.AddDays(1-days);
        try{
            var u=await Task.Run(()=>{
                var data=new Usage();
                foreach(var e in db.ScanSaved(()=>token!=version,()=>data.Failed++)){
                    if(token!=version)break;
                    if(e.Conversation||e.When.ToLocalTime()<start)continue;
                    try{data.Add(e.Source);e.Unload();}catch{data.Failed++;}
                }
                return data;
            });
            if(token!=version||IsDisposed)return;
            usage=u;int count=u.Lengths.Count;
            metrics.Text=string.Format("{0:N0} dictations    ·    {1:N0} words    ·    {2:N0} distinct words{3}\r\n{4:N1} words per dictation    ·    {5:N1} median    ·    {6:N0} with 100+ words",
                count,u.Total,u.Counts.Count,u.Failed==0?"":"    ·    "+u.Failed+" unreadable",u.Total/(double)Math.Max(1,count),u.Median(),u.Long);
            Rank();
        }catch(Exception ex){if(token==version)metrics.Text=ex.Message;}
    }
    void Rank(){
        if(usage==null)return;
        var map=unit.SelectedIndex==0?usage.Counts:usage.Pairs;
        string filter=wordSearch.Text.Trim();
        freq.BeginUpdate();
        try{
            freq.Items.Clear();
            foreach(var p in map.Where(x=>x.Key.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key).Take(1000)){
                freq.Items.Add(new ListViewItem(new[]{p.Key,p.Value.ToString("N0"),usage.Documents[p.Key].ToString("N0"),(1000.0*p.Value/usage.Total).ToString("N2")}));
            }
        }finally{freq.EndUpdate();}
    }
    void AddWord(){
        if(freq.SelectedItems.Count==0){MessageBox.Show("Select a word or phrase first.");return;}
        var term=freq.SelectedItems[0].Text;
        Go(0);
        var match=book.Cards.Find(x=>!x.Person&&x.Name.Equals(term,StringComparison.OrdinalIgnoreCase));
        ShowCard(match);
        if(match==null){name.Text=term;name.Focus();name.SelectAll();}
    }
}
