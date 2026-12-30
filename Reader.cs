using System;
using System.Drawing;
using System.Windows.Forms;

partial class StenoFox {
    Transcript reader;
    Font reading;
    int shown,header,rows;
    bool expanded,above;
    Point anchor;
    readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
    int Pitch{get{return opts.TextSize+8;}}
    void StartPreview(){
        reader=new Transcript();expanded=opts.Expanded;header=0;rows=1;
        reading=new Font("Segoe UI",opts.TextSize,FontStyle.Regular,GraphicsUnit.Pixel);
        elapsed.Restart();
    }
    void EndPreview(){
        if(reading!=null)reading.Dispose();
        reading=null;reader=null;header=0;elapsed.Reset();
    }
    void PositionPreview(){
        if(reader==null||opts.Compact||drag)return;
        var a=Screen.FromPoint(anchor).WorkingArea;
        int space=(int)((above?anchor.Y-a.Top:a.Bottom-anchor.Y-56*scale)/scale);
        int capacity=Math.Max(1,(space-48)/Pitch);
        int limit=Math.Min(capacity,expanded?32:opts.PreviewLines);
        rows=expanded?limit:Math.Min(limit,Math.Max(rows,reader.Lines.Count));
        shown=rows;reader.Position(shown);
        int extra=48+Pitch*shown;
        header=above?extra:0;
        int h=(int)Math.Ceiling((56+extra)*scale);
        if(Height!=h){
            Height=h;
            using(var p=Round(0,0,Width,Height,16*scale))Region=new Region(p);
        }
        MoveBar(new Point(anchor.X,anchor.Y-(int)(header*scale)),a);
        Invalidate();
    }
    void UpdatePreview(string text,bool final,bool erase){
        if(reader==null||opts.Compact)return;
        using(var g=CreateGraphics()){
            reader.Update(text,final,erase,s=>g.MeasureString(s,reading).Width<=384);
        }
        PositionPreview();
    }
    void DrawReader(Graphics g){
        int y=above?-header:56;
        using(var pen=new Pen(Brand.Line))g.DrawLine(pen,16,above?0:56,410,above?0:56);
        for(int i=0;i<shown&&reader.First+i<reader.Lines.Count;i++){
            string line=reader.Lines[reader.First+i];
            if(reader.Lines.Count==1&&line=="")line="Listening…";
            using(var brush=new SolidBrush(Brand.Cream))g.DrawString(line,reading,brush,16,y+8+i*Pitch);
        }
        int footer=y+shown*Pitch+12;
        DrawText(g,((int)elapsed.Elapsed.TotalMinutes).ToString("00")+":"+elapsed.Elapsed.Seconds.ToString("00")+"    "+reader.Words+" words",regular,muted,8,footer,138,29);
        DrawText(g,"↑",strong,muted,146,footer,40,29);
        DrawText(g,"↓",strong,muted,186,footer,40,29);
        DrawText(g,reader.Follow?"● Live":"Go live",strong,accent,226,footer,86,29);
        DrawText(g,expanded?"Collapse":"Expand",strong,Brand.Cream,312,footer,108,29);
        int total=reader.Lines.Count;
        if(total>shown){
            int track=shown*Pitch;
            int thumb=Math.Max(7,track*shown/total);
            using(var b=new SolidBrush(accent))g.FillRectangle(b,412,y+9+(track-thumb)*reader.First/(total-shown),3,thumb);
        }
    }
    int ReaderHit(int x,int y){
        int local=y-(above?-header:56);
        if(local<0||local<shown*Pitch+10||x<146)return -1;
        return x<186?6:x<226?7:x<312?8:9;
    }
    void ReaderClick(int i){
        if(reader==null)return;
        int page=Math.Max(1,shown-1);
        if(i==9)expanded=!expanded;
        else if(i==8)reader.Follow=true;
        else reader.Scroll(i==6?-page:page,shown);
        PositionPreview();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(reader!=null&&!opts.Compact){reader.Scroll(e.Delta>0?-opts.ScrollLines:opts.ScrollLines,shown);Invalidate();}
        else base.OnMouseWheel(e);
    }
}
