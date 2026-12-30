using System;
static class Interaction {
    public static readonly string[] Keys={"F8","F9","F10","F6","F7","F11","F13","F14","F15","F16","F17","F18","F19","F20","F21","F22","F23","F24","Ctrl + Shift + Space","Ctrl + Shift + D","Ctrl + Shift + H","Ctrl + Space","Alt + Q","Ctrl + Alt + H","Ctrl + Alt + J","Ctrl + Alt + D","Ctrl + Alt + K"};
    public static int Code(string key){
        if(key.StartsWith("F"))return 111+int.Parse(key.Substring(1));
        return key.EndsWith("Space")?32:key[key.Length-1];
    }
    public static uint Mods(string key){return (key.Contains("Ctrl")?2u:0u)|(key.Contains("Alt")?1u:0u)|(key.Contains("Shift")?4u:0u);}
    public static bool ReleaseStops(bool hold,bool clicked){return hold&&!clicked;}
    public static int Clamp(int x,int left,int right,int size){return Math.Max(left,Math.Min(x,right-size));}
}
