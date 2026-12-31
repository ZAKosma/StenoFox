using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

static class EditorPolicy {
    public static bool IsNotepad(string name){
        return string.Equals(name,"Notepad",StringComparison.OrdinalIgnoreCase);
    }
    public static bool Supported(string name){
        return name.Equals("Edit",StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase);
    }
    public static int Accepted(string text,int before,int after,int end){
        if(before<0||after!=end||after<=before)return 0;
        int moved=after-before;
        // RichEdit may store each CRLF as a single paragraph boundary.
        if(moved==text.Length||moved==text.Replace("\r\n","\r").Length)return text.Length;
        return 0;
    }
}

sealed class Notepad {
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public int left,top,right,bottom;
    }
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int max);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern IntPtr Replace(IntPtr hwnd,uint msg,IntPtr undo,string text,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",ExactSpelling=true)]
    static extern IntPtr Selection(IntPtr hwnd,uint msg,out int start,out int end,uint flags,uint timeout,out IntPtr result);
    const uint TimeoutFlags=0x22; // ABORTIFHUNG | ERRORONEXIT
    readonly IntPtr parent,editor;
    readonly int process;
    public static Notepad Capture(IntPtr window){
        int pid;GetWindowThreadProcessId(window,out pid);
        if(pid<=0)return null;
        using(var app=Process.GetProcessById(pid)){
            if(!EditorPolicy.IsNotepad(app.ProcessName))return null;
        }
        return new Notepad(window,pid);
    }
    Notepad(IntPtr window,int pid){parent=window;process=pid;editor=Focused();}
    IntPtr Focused(){
        int pid;
        uint thread=GetWindowThreadProcessId(parent,out pid);
        var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        if(thread==0||pid!=process||!GetGUIThreadInfo(thread,ref info)||!IsChild(parent,info.focus))return IntPtr.Zero;
        GetWindowThreadProcessId(info.focus,out pid);
        var name=new StringBuilder(128);
        if(pid!=process||GetClassName(info.focus,name,name.Capacity)==0||!EditorPolicy.Supported(name.ToString()))return IntPtr.Zero;
        return info.focus;
    }
    public bool Available {get{return editor!=IntPtr.Zero;}}
    public int Insert(string text,Func<bool> safe){
        if(editor==IntPtr.Zero||editor!=Focused()||!safe())return 0;
        return InsertAt(editor,text,()=>safe()&&Focused()==editor);
    }
    internal static int InsertAt(IntPtr hwnd,string text,Func<bool> safe){
        int before,unused,after,end;
        IntPtr result;
        if(text.Length==0||text.IndexOf('\0')>=0)return 0;
        if(Selection(hwnd,0xB0,out before,out unused,TimeoutFlags,500,out result)==IntPtr.Zero||!safe())return 0;
        // EM_REPLACESEL with undo enabled. Never retry an ambiguous send.
        if(Replace(hwnd,0xC2,new IntPtr(1),text,TimeoutFlags,1500,out result)==IntPtr.Zero)return 0;
        if(Selection(hwnd,0xB0,out after,out end,TimeoutFlags,500,out result)==IntPtr.Zero)return 0;
        return EditorPolicy.Accepted(text,before,after,end);
    }
}
