using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("StenoFox")]
[assembly: AssemblyProduct("StenoFox")]
[assembly: AssemblyDescription("Offline dictation and multilingual conversation transcription")]
[assembly: AssemblyVersion("0.18.0.0")]
[assembly: AssemblyFileVersion("0.18.0.0")]

static class Brand {
    public static readonly Color Plum=Color.FromArgb(35,15,36), Rail=Color.FromArgb(50,25,48),
        Surface=Color.FromArgb(74,41,64),Selected=Color.FromArgb(99,48,51),Line=Color.FromArgb(109,75,94),
        Cream=Color.FromArgb(255,241,220),Muted=Color.FromArgb(231,201,197),Orange=Color.FromArgb(255,134,74);
    // One process-wide image. Detach the scaled copy from the embedded stream.
    public static readonly Bitmap Fox=Load();
    static Bitmap Load(){
        using(var s=typeof(Brand).Assembly.GetManifestResourceStream("StenoFox.png"))
        using(var original=Image.FromStream(s)){
            var icon=new Bitmap(160,160);
            using(var g=Graphics.FromImage(icon)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(original,0,0,160,160);
            }
            return icon;
        }
    }
    public static PictureBox Logo(){
        return new PictureBox{Image=Fox,SizeMode=PictureBoxSizeMode.Zoom,AccessibleName="StenoFox",TabStop=false,BackColor=Cream};
    }
    public static void Button(Button b,bool primary){
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=primary?Orange:Surface;b.ForeColor=primary?Plum:Cream;
    }
}
