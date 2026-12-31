using System;
using System.Drawing;
using System.Windows.Forms;

sealed class TurnBrowser:OwnedForm {
    public TurnPoint Selected;
    public bool Listen;
    public TurnBrowser(string text,bool audio){
        Text="StenoFox / Conversation timeline";ClientSize=new Size(720,460);MinimumSize=new Size(500,300);
        BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));StartPosition=FormStartPosition.CenterParent;
        var filter=new TextBox{Dock=DockStyle.Top,AccessibleName="Filter turns by speaker, language or text",BackColor=Brand.Surface,ForeColor=Brand.Cream};
        var hint=new Label{Dock=DockStyle.Top,Height=28,Text="Filter by speaker, language or text",ForeColor=Brand.Muted};
        var rows=new ListBox{Dock=DockStyle.Fill,BackColor=Brand.Surface,ForeColor=Brand.Cream,HorizontalScrollbar=true,IntegralHeight=false};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=46,FlowDirection=FlowDirection.RightToLeft};
        var go=new Button{Text="Go to turn",Width=120,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Brand.Orange,ForeColor=Brand.Plum};
        var play=new Button{Text="Go and play",Width=120,Height=34,FlatStyle=FlatStyle.Flat,Enabled=audio};
        actions.Controls.Add(go);actions.Controls.Add(play);
        Controls.Add(rows);Controls.Add(actions);Controls.Add(filter);Controls.Add(hint);
        var points=TurnIndex.Read(text);
        var debounce=Own(new Timer{Interval=160});
        Action refresh=()=>{string term=filter.Text.Trim();rows.BeginUpdate();rows.Items.Clear();foreach(var p in points)if(term==""||p.Preview.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)rows.Items.Add(p);if(rows.Items.Count>0)rows.SelectedIndex=0;rows.EndUpdate();};
        Action<bool> choose=listen=>{var p=rows.SelectedItem as TurnPoint;if(p==null)return;Selected=p;Listen=listen;DialogResult=DialogResult.OK;};
        debounce.Tick+=delegate{debounce.Stop();refresh();};filter.TextChanged+=delegate{debounce.Stop();debounce.Start();};go.Click+=delegate{choose(false);};play.Click+=delegate{choose(true);};rows.DoubleClick+=delegate{choose(false);};
        AcceptButton=go;refresh();
    }
}
sealed class VocabularyDialog:OwnedForm {
    public VocabularyDialog(TurnVocabulary data,int speakers){
        Text="StenoFox / Conversation vocabulary";ClientSize=new Size(580,310);BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));StartPosition=FormStartPosition.CenterParent;
        var who=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};var words=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=1000,BackColor=Brand.Surface,ForeColor=Brand.Cream};
        var note=new Label{Text="Optional name and terminology hints for this session only. For calls, Speaker 1 is your mic and Speaker 2 is system audio. Shared-mic speaker numbers are assigned as voices appear.",ForeColor=Brand.Muted};
        note.SetBounds(18,14,544,72);who.SetBounds(18,92,544,30);words.SetBounds(18,130,544,110);
        var done=new Button{Text="Apply vocabulary",BackColor=Brand.Orange,ForeColor=Brand.Plum,FlatStyle=FlatStyle.Flat};done.SetBounds(392,254,170,38);
        Controls.AddRange(new Control[]{note,who,words,done});int previous=-1;var staged=new string[speakers];
        for(int i=0;i<speakers;i++){who.Items.Add("Speaker "+(i+1));staged[i]=data.Get(i+1);}
        who.SelectedIndexChanged+=delegate{if(previous>=0)staged[previous]=words.Text;previous=who.SelectedIndex;words.Text=staged[previous];};who.SelectedIndex=0;
        done.Click+=delegate{staged[previous]=words.Text;for(int i=0;i<speakers;i++)data.Set(i+1,staged[i]);DialogResult=DialogResult.OK;};
        AcceptButton=done;
    }
}
