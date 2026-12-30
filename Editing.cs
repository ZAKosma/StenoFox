using System;
using System.Text;
using System.Text.RegularExpressions;

static class Editing {
    public static string Windows(string s){return s.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");}
    public static string Clean(string s){
        string t=Windows(s).Replace("\r\n","\n");
        t=Regex.Replace(t,@"[ \t]+"," ");
        t=Regex.Replace(t,@" *\n *","\n");
        return Regex.Replace(t,@"\n{3,}","\n\n").Trim();
    }
    public static int Words(string s){
        bool space=true;int count=0;
        foreach(char ch in s){if(!char.IsWhiteSpace(ch)&&space)count++;space=char.IsWhiteSpace(ch);}
        return count;
    }
    public static string ReplaceAll(string s,string key,string value,out int count){
        count=0;if(key=="")return s;
        int pos=0,idx;
        var b=new StringBuilder();
        while((idx=s.IndexOf(key,pos,StringComparison.OrdinalIgnoreCase))>=0){
            b.Append(s,pos,idx-pos);b.Append(value);pos=idx+key.Length;count++;
        }
        return b.Append(s,pos,s.Length-pos).ToString();
    }
    public static string Export(string title,string source,string english,bool both){
        return Windows(title+"\n\n"+(both?"English\n"+english+"\n\nOriginal\n":"")+source);
    }
}
