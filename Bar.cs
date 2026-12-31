using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class StenoFox {
    static readonly Color[] accents={Brand.Orange,Color.FromArgb(112,208,255),Color.FromArgb(198,172,255),Color.FromArgb(255,209,105),Color.FromArgb(107,237,199)};
    Color accent{get{return accents[opts.Accent];}}
    readonly Color muted=Brand.Muted;
    readonly Font regular=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font strong=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly ToolTip tip=new ToolTip{ShowAlways=true};
    bool clicked,escape,drag;
    string message="";
    int hover=-1,pressed=-1;
    float scale;
    Point offset;
    readonly Rectangle[] zones={new Rectangle(0,0,30,56),new Rectangle(30,6,128,44),new Rectangle(158,0,180,56),new Rectangle(338,4,88,48),new Rectangle(0,56,213,34),new Rectangle(213,56,213,34)};
    void Place(){
        int h=session==null?90:56;
        Size=new Size((int)(426*scale),(int)(h*scale));
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        bool saved=opts.X!=int.MinValue;
        if(saved){
            var pt=new Point(opts.X,opts.Y);
            area=Screen.FromPoint(pt).WorkingArea;
            saved=area.Contains(pt);
        }
        MoveBar(saved?new Point(opts.X,opts.Y):new Point(area.Left+(area.Width-Width)/2,area.Bottom-(int)(132*scale)),area);
        if(session!=null&&reader!=null){
            anchor=Location;above=Top-area.Top>=area.Bottom-Bottom;
            PositionPreview();
        }
        Opacity=opts.Alpha/100.0;
        var old=Region;
        using(var p=Round(0,0,Width,Height,16*scale))Region=new Region(p);
        if(old!=null)old.Dispose();
        if(!dialog&&(session!=null||!opts.HideIdle||!bound||draft!=""))Show();else Hide();
        Invalidate();
    }
    void MoveBar(Point p,Rectangle a){
        Location=new Point(Interaction.Clamp(p.X,a.Left,a.Right,Width),Interaction.Clamp(p.Y,a.Top,a.Bottom,Height));
    }
    static GraphicsPath Round(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();float d=2*r;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    void DrawText(Graphics g,string s,Font f,Color c,int x,int y,int w,int h){
        using(var brush=new SolidBrush(c))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
            g.DrawString(s,f,brush,new RectangleF(x,y,w,h),fmt);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;
        g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        bool live=session!=null;g.TranslateTransform(0,header);
        Color ink=live?Brand.Cream:accent;
        using(var b=new SolidBrush(hover==0?accent:muted))
            for(int i=0;i<6;i++)g.FillEllipse(b,10+6*(i%2),20+6*(i/2),3,3);
        using(var p=Round(30,7,128,42,12))
        using(var b=new SolidBrush(hover==1?ControlPaint.Light(ink):ink))g.FillPath(b,p);
        // Keep the listening fox in the fixed header, including compact mode.
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(Brand.Fox,34,9,38,38);
        if(live&&!stopping){
            using(var dot=new SolidBrush(tape!=null?Color.Firebrick:Brand.Plum))
                g.FillRectangle(dot,76,24,8,8);
        }
        DrawText(g,live?(stopping?"Finishing":tape!=null?"REC  Stop":"Stop"):draft!=""?"Review":"Dictate",strong,BackColor,live&&!stopping?84:69,6,live&&!stopping?73:88,44);
        if(live){
            using(var pen=new Pen(accent,3)){
                for(int i=0;i<24;i++){int h=1+levels[i]/13;g.DrawLine(pen,191+i*5,17-h,191+i*5,17+h);}
            }
            DrawText(g,processing||progress!=""?progress:session.Held?"Held for review":opts.ConfidenceHints&&ConfidenceScore.Low(lastConfidence,opts.ConfidenceFloor)?"Check last phrase · "+Math.Round(lastConfidence*100)+"%":(sessionProfile==""?opts.DictationCode.ToUpperInvariant()+" · ":sessionProfile+" · ") + (!bound?"Click Stop":clicked||!opts.Hold?opts.Key+" to stop":"Release "+opts.Key),regular,opts.ConfidenceHints&&ConfidenceScore.Low(lastConfidence,opts.ConfidenceFloor)&&!processing?Color.FromArgb(255,209,105):muted,158,28,180,22);
        }else{
            DrawText(g,draft!=""?"Insert here":message!=""?message:bound?(opts.Hold?"Hold ":"Press ")+opts.Key:"Set shortcut",strong,Brand.Cream,158,6,180,25);
            DrawText(g,draft!=""?(retryBound?RetryKey:"Click to insert"):((opts.DictationCode.ToUpperInvariant()+" · ")+(opts.RecordDictation||recordNext?"Audio saving on":"Microphone off")),regular,muted,158,28,180,22);
        }
        using(var pen=new Pen(Brand.Line))g.DrawLine(pen,338,12,338,44);
        DrawText(g,live?(escape?"Esc  Cancel":"Cancel"):"Settings",regular,hover==3?Brand.Cream:live?ink:muted,339,4,84,48);
        if(!live){
            using(var pen=new Pen(Brand.Line)){g.DrawLine(pen,12,56,414,56);g.DrawLine(pen,213,62,213,84);}
            DrawText(g,"Live translation",regular,hover==4?Brand.Cream:accent,0,56,213,32);
            DrawText(g,"Transcript library",regular,hover==5?Brand.Cream:muted,213,56,213,32);
        }
        if(live&&!opts.Compact&&reader!=null)DrawReader(g);
    }
    int Hit(Point pt){
        int y=(int)(pt.Y/scale)-header;
        if((y<0||y>=56)&&reader!=null&&!opts.Compact)return ReaderHit((int)(pt.X/scale),y);
        for(int i=0;i<(session==null?zones.Length:4);i++)if(zones[i].Contains((int)(pt.X/scale),y))return i;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(drag){var p=Cursor.Position;MoveBar(new Point(p.X-offset.X,p.Y-offset.Y),Screen.FromPoint(p).WorkingArea);return;}
        int i=Hit(e.Location);if(hover==i)return;hover=i;
        Cursor=i==0?Cursors.SizeAll:i>0?Cursors.Hand:Cursors.Default;
        tip.SetToolTip(this,i==0?"Drag to move":session==null&&draft!=""&&i==2?"Insert at current caret":i==1||i==2?"Click to toggle dictation":i==3?(session==null?"Open preferences":"Discard pending text"):"");
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||dialog)return;
        pressed=Hit(e.Location);Capture=true;drag=pressed==0;offset=e.Location;
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){drag=false;pressed=-1;}
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        int i=pressed;bool moved=drag;pressed=-1;Capture=false;
        if(moved){
            drag=false;opts.X=Left;opts.Y=Top+(int)(header*scale);opts.Sync(true);
            anchor=new Point(opts.X,opts.Y);
            var area=Screen.FromPoint(anchor).WorkingArea;
            above=anchor.Y-area.Top>area.Bottom-anchor.Y-56*scale;
            PositionPreview();return;
        }
        if(i!=Hit(e.Location)||dialog)return;
        if(i>=6){ReaderClick(i);return;}
        if(i==2&&session==null&&draft!=""){InsertDraft();return;}
        if(i==1||i==2){if(session!=null)Stop(false);else if(draft!="")Review();else StartSession(true);}
        if(i==4||i==5){OpenDesk(i==4);return;}
        if(i==3){if(session!=null)Stop(true);else Configure(false);}
    }
}
