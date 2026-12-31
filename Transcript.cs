using System;
using System.Collections.Generic;
using System.Globalization;

// Only the last wrapped line changes when another phrase arrives.
sealed class Transcript {
    struct Mark { public int Count; public string Tail; }
    readonly Stack<Mark> undo=new Stack<Mark>();
    public readonly List<string> Lines=new List<string>{""};
    Mark stable=new Mark{Count=1,Tail=""};
    public int First{get;private set;}
    public bool Follow=true;
    public int Words;
    readonly Stack<int> counts=new Stack<int>();
    public void Scroll(int delta,int visible){
        int last=Math.Max(0,Lines.Count-visible);
        First=Math.Max(0,Math.Min(last,First+delta));
        Follow=First==last;
    }
    public void Position(int visible){
        int last=Math.Max(0,Lines.Count-visible);
        First=Follow?last:Math.Min(last,First);
    }
    void Restore(Mark m){
        Lines.RemoveRange(m.Count,Lines.Count-m.Count);
        Lines[m.Count-1]=m.Tail;
    }
    public void Update(string text,bool final,bool erase,Func<string,bool> fits){
        Restore(stable);
        if(erase){
            if(undo.Count>0){stable=undo.Pop();Words=counts.Pop();Restore(stable);}
            return;
        }
        if(final){undo.Push(stable);counts.Push(Words);}
        string[] paragraphs=text.Replace("\r","").Split('\n');
        for(int p=0;p<paragraphs.Length;p++){
            if(p!=0)Lines.Add("");
            foreach(var word in paragraphs[p].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)){
                if(final)Words++;
                int i=Lines.Count-1;
                string combined=Lines[i]+(Lines[i]==""||!TextPolish.Space(Lines[i][Lines[i].Length-1],word[0])?"":" ")+word;
                if(fits(combined)){Lines[i]=combined;continue;}
                if(Lines[i]!="")Lines.Add("");
                if(fits(word)){Lines[Lines.Count-1]=word;continue;}
                var glyphs=StringInfo.GetTextElementEnumerator(word);
                while(glyphs.MoveNext()){
                    string glyph=glyphs.GetTextElement();
                    i=Lines.Count-1;
                    if(Lines[i]!=""&&!fits(Lines[i]+glyph))Lines.Add(glyph);
                    else Lines[i]+=glyph;
                }
            }
        }
        if(final)stable=new Mark{Count=Lines.Count,Tail=Lines[Lines.Count-1]};
    }
}
