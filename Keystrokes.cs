using System;
using System.Runtime.InteropServices;

// Windows x64 INPUT with the KEYBDINPUT union at offset 8.
[StructLayout(LayoutKind.Explicit, Size=40)]
struct Input {
    [FieldOffset(0)] public uint type;
    [FieldOffset(8)] public ushort key;
    [FieldOffset(10)] public ushort scan;
    [FieldOffset(12)] public uint flags;
}
sealed class Keystrokes {
    public readonly Input[] Events;
    public readonly int Count;
    readonly int[] ends;
    public Keystrokes(string text){
        Events=new Input[checked(text.Length*2)];
        ends=new int[text.Length+1];
        int n=0;
        for(int i=0;i<text.Length;i++){
            char c=text[i];
            bool enter=c=='\r'||c=='\n';
            if(c=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;
            var input=new Input{type=1};
            if(enter)input.key=13;
            else{input.scan=c;input.flags=4;}
            Events[n++]=input;input.flags|=2;Events[n++]=input;
            ends[n/2]=i+1;
        }
        Count=n;
    }
    public int Accepted(uint events){return ends[Math.Min(Count,(int)events)/2];}
}
