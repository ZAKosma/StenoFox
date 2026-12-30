using System;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

class OwnedForm:Form {
    public OwnedForm(){Icon=Own(Icon.ExtractAssociatedIcon(Application.ExecutablePath));}
    readonly List<IDisposable> resources=new List<IDisposable>();
    protected T Own<T>(T item) where T:IDisposable {resources.Add(item);return item;}
    protected override void Dispose(bool disposing){
        try{base.Dispose(disposing);}
        finally{
            if(disposing){
                for(int i=resources.Count-1;i>=0;i--)resources[i].Dispose();
                resources.Clear();
            }
        }
    }
}

partial class StenoFox {
    AudioPipe pipe;
    Timer idle=new Timer{Interval=60000};
    bool released;
    void ReleaseDecoder(){
        idle.Stop();
        if(session==null&&decoder!=null){decoder.Dispose();decoder=null;}
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!released){
            released=true;
            if(IsHandleCreated){UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);UnregisterHotKey(Handle,3);}
            pulse.Dispose();idle.Dispose();tip.Dispose();EndPreview();
            if(mic!=null){cancel=true;pipe.Complete();mic.Dispose();mic=null;}
            if(session==null&&decoder!=null)decoder.Dispose();
            tray.Visible=false;
            var menu=tray.ContextMenuStrip;var icon=tray.Icon;
            tray.Dispose();if(menu!=null)menu.Dispose();if(icon!=null)icon.Dispose();
            regular.Dispose();strong.Dispose();
        }
        base.Dispose(disposing);
    }
}
