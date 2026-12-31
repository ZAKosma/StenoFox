using System;
using System.Runtime.InteropServices;
using System.Windows.Automation;

sealed class Target {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, Input[] data, int size);
    readonly IntPtr window = GetForegroundWindow();
    readonly Notepad notepad;
    readonly int method;
    readonly AutomationElement field;
    public Target(int mode=0){
        method=mode;
        try{field=AutomationElement.FocusedElement;}catch{}
        try{notepad=Notepad.Capture(window);}
        catch(System.ComponentModel.Win32Exception){}
        catch(ArgumentException){}
        catch(InvalidOperationException){}
    }

    public bool Safe() {
        try {
            var now = AutomationElement.FocusedElement;
            if(now!=null&&object.Equals(now.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true),true))return false;
            return window != IntPtr.Zero && now != null && field != null &&
                Automation.Compare(field,now) && now.Current.HasKeyboardFocus &&
                object.Equals(now.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty,true),false) &&
                (now.Current.ControlType == ControlType.Edit || now.Current.ControlType == ControlType.Document) &&
                GetForegroundWindow()==window;
        } catch { return false; }
    }
    public int Type(string text) {
        foreach(int key in new[]{16,17,18,91,92})
            if(GetAsyncKeyState(key)<0) return 0;
        if(method==0&&notepad!=null&&notepad.Available)return notepad.Insert(text,Safe);
        var keys=new Keystrokes(text);
        if(keys.Count==0||!Safe())return 0;
        return keys.Accepted(SendInput((uint)keys.Count,keys.Events,40));
    }
}
