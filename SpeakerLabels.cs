using System;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Collections.Generic;

sealed class SpeakerLabels:OwnedForm {
    readonly ComboBox turns=new ComboBox(),number=new ComboBox(),gender=new ComboBox();
    readonly TextBox person=new TextBox();
    readonly CheckBox every=new CheckBox();
    readonly MatchCollection tags;
    readonly string left,right;
    public string Original,English;
    void Put(Control c,int x,int y,int w,int h=30){c.SetBounds(x,y,w,h);Controls.Add(c);}
    public SpeakerLabels(string original,string english){
        left=original;right=english;
        string text=TurnTags.Tag.IsMatch(left)?left:right;
        tags=TurnTags.Tag.Matches(text);
        Text="StenoFox   /   Edit speaker tags";ClientSize=new Size(620,322);BackColor=Brand.Plum;ForeColor=Brand.Cream;
        Font=Own(new Font("Segoe UI",10));StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;AutoScroll=true;
        Put(new Label{Text="Choose a turn"},20,15,560);
        turns.DropDownStyle=number.DropDownStyle=ComboBoxStyle.DropDownList;
        foreach(Match m in tags){
            int end=text.IndexOf('\n',m.Index);if(end<0)end=text.Length;
            turns.Items.Add(text.Substring(m.Index,Math.Min(150,end-m.Index)).Trim());
        }
        Put(turns,20,43,578);turns.DropDownWidth=790;
        Put(new Label{Text="Speaker"},20,88,106);Put(new Label{Text="Name (optional)"},136,88,246);Put(new Label{Text="Gender (optional)"},403,88,195);
        number.Items.Add("?");for(int i=1;i<=16;i++)number.Items.Add(i.ToString());
        gender.Items.AddRange(new[]{"","Woman","Man","Nonbinary"});
        person.MaxLength=60;gender.MaxLength=32;
        Put(number,20,115,103);Put(person,136,115,254);Put(gender,403,115,195);
        Put(every,20,158,577);
        Put(new Label{Text="Changes both transcripts. Review the result, then choose Save edits.",ForeColor=Brand.Muted},20,202,578,48);
        var apply=new Button{Text="Apply labels",BackColor=Brand.Orange,ForeColor=BackColor,FlatStyle=FlatStyle.Flat};
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
        Put(cancel,295,260,140,40);Put(apply,452,260,146,40);CancelButton=cancel;
        turns.SelectedIndexChanged+=delegate{
            var m=tags[turns.SelectedIndex];var x=m.Groups[3].Value.Split('·');
            number.SelectedItem=m.Groups[2].Value;person.Text=x.Length>1&&x[0].Trim()=="Gender"?"":x[0].Trim();gender.Text=x.Length>1?x[1].Trim():"";
            every.Text="Update all turns for Speaker "+m.Groups[2].Value;
            every.Checked=every.Enabled=m.Groups[2].Value!="?";
        };
        turns.SelectedIndex=0;
        apply.Click+=delegate{
            string name=person.Text.Trim(),g=gender.Text.Trim();
            if((name+g).IndexOfAny("[]|·\r\n".ToCharArray())>=0){MessageBox.Show("Omit brackets, separators and line breaks.");return;}
            int i=turns.SelectedIndex;string old=tags[i].Groups[2].Value;
            if(!every.Checked){
                var a=TurnTags.Tag.Matches(left);var b=TurnTags.Tag.Matches(right);
                if(a.Count!=b.Count||a[i].Value!=b[i].Value){MessageBox.Show("Turn tags differ. Edit this turn directly in each transcript.");return;}
            }
            string label=name+(g==""?"":(name==""?"Gender · ":" · ")+g);
            Original=TurnTags.Edit(left,old,number.Text,label,every.Checked?-1:i);
            English=TurnTags.Edit(right,old,number.Text,label,every.Checked?-1:i);
            DialogResult=DialogResult.OK;
        };
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
    }
}
