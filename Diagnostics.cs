using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;

static class Diagnostics {
    static readonly object Gate=new object();
    static string Folder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StenoFox","Diagnostics");}}
    static string LogPath{get{return Path.Combine(Folder,"events.log");}}
    internal static string SafeLine(string kind,Exception ex){
        // Only fixed call-site identifiers and exception type/code; never messages or paths.
        return DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture)+" "+kind+(ex==null?"":" "+ex.GetType().Name+" 0x"+ex.HResult.ToString("X8"));
    }
    public static void Write(string kind,Exception ex){
        try{lock(Gate){Directory.CreateDirectory(Folder);if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>65536){string old=LogPath+".old";if(File.Exists(old))File.Delete(old);File.Move(LogPath,old);}File.AppendAllText(LogPath,SafeLine(kind,ex)+Environment.NewLine);}}catch{}
    }
    public static string Report(){
        string header="StenoFox "+Application.ProductVersion+"\r\nWindows: "+Environment.OSVersion.Version+"\r\n64-bit process: "+Environment.Is64BitProcess+"\r\nCLR: "+Environment.Version+"\r\n";
        using(var p=Process.GetCurrentProcess()){p.Refresh();header+="Private memory: "+(p.PrivateMemorySize64/1048576)+" MiB\r\nHandles: "+p.HandleCount+"\r\n";}
        try{lock(Gate){return header+"\r\nLocal events (no transcript, audio or exception messages)\r\n"+(File.Exists(LogPath+".old")?File.ReadAllText(LogPath+".old"):"")+(File.Exists(LogPath)?File.ReadAllText(LogPath):"");}}catch{return header+"\r\nEvent log unavailable.";}
    }
    public static void Clear(){lock(Gate){File.Delete(LogPath);File.Delete(LogPath+".old");}}
}
sealed class DiagnosticsWindow:OwnedForm {
    public DiagnosticsWindow(){
        Text="StenoFox / Diagnostics";ClientSize=new Size(630,430);MinimumSize=new Size(420,280);StartPosition=FormStartPosition.CenterScreen;
        BackColor=Brand.Plum;ForeColor=Brand.Cream;Font=Own(new Font("Segoe UI",10));
        var text=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,AccessibleName="Local diagnostic report",Text=Diagnostics.Report()};
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,Padding=new Padding(6)};
        var copy=new Button{Text="Copy report",AutoSize=true};var refresh=new Button{Text="Refresh",AutoSize=true};var clear=new Button{Text="Clear events",AutoSize=true};
        copy.Click+=delegate{try{Clipboard.SetText(text.Text);}catch{MessageBox.Show("Clipboard unavailable.");}};
        refresh.Click+=delegate{text.Text=Diagnostics.Report();};
        clear.Click+=delegate{if(MessageBox.Show("Clear local diagnostic events?","StenoFox",MessageBoxButtons.YesNo)==DialogResult.Yes)try{Diagnostics.Clear();text.Text=Diagnostics.Report();}catch{MessageBox.Show("Could not clear events.");}};
        buttons.Controls.AddRange(new Control[]{copy,refresh,clear});Controls.Add(text);Controls.Add(buttons);
    }
}
