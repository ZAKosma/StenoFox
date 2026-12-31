using System;
using System.IO;
using System.Collections.Generic;

partial class Archive {
    public Tape Record(Entry e,int channels){return new Tape(AudioPath(e),channels,protect);}
    public Replay Play(Entry e){return new Replay(AudioPath(e),unprotect);}
    public void ClearUnfinishedAudio(){
        if(!Directory.Exists(folder))return;
        foreach(var path in Directory.GetFiles(folder,"*.vkt.vka.partial"))File.Delete(path);
    }
}

// Mono 16 kHz PCM per device. Each second is independently protected.
sealed class Tape {
    const int Size=32000;
    readonly string path;
    readonly Func<byte[],byte[]> seal;
    readonly byte[][] pending;
    readonly int[] used;
    BinaryWriter writer;
    bool done;
    public string Error;
    public bool Received{get;private set;}
    public Tape(string destination,int tracks,Func<byte[],byte[]> protect){
        path=destination;seal=protect;
        used=new int[tracks];pending=new byte[tracks][];
        for(int i=0;i<tracks;i++)pending[i]=new byte[Size];
    }
    void Block(int track){
        int n=used[track];if(n==0)return;
        if(writer==null){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            writer=new BinaryWriter(new FileStream(path+".partial",FileMode.CreateNew,FileAccess.Write,FileShare.None));
            writer.Write(0x31414B56);writer.Write(used.Length);
        }
        byte[] raw=pending[track];
        if(n!=Size){raw=new byte[n];Buffer.BlockCopy(pending[track],0,raw,0,n);}
        try{
            var enc=seal(raw);
            writer.Write(track);writer.Write(n);writer.Write(enc.Length);writer.Write(enc);
        }finally{Array.Clear(raw,0,n);Array.Clear(pending[track],0,n);used[track]=0;}
    }
    public void Add(int track,byte[] data){
        if(done||Error!=null)return;
        try{
            for(int p=0;p<data.Length;){
                int n=Math.Min(Size-used[track],data.Length-p);
                Buffer.BlockCopy(data,p,pending[track],used[track],n);
                used[track]+=n;p+=n;Received=true;
                if(used[track]==Size)Block(track);
            }
        }catch(Exception ex){Error=ex.Message;}
    }
    public void Finish(bool keep){
        if(done)return;done=true;
        try{
            try{
                if(keep&&Error==null)for(int i=0;i<used.Length;i++)Block(i);
            }finally{if(writer!=null)writer.Dispose();}
            if(keep&&Error==null&&writer!=null)File.Move(path+".partial",path);
        }catch(Exception e){Error=e.Message;}
        finally{
            foreach(var b in pending)Array.Clear(b,0,b.Length);
            if(writer!=null)try{File.Delete(path+".partial");}catch(Exception ex){Error=ex.Message;}
        }
    }
}

sealed class Replay:IDisposable {
    sealed class Block {public long Offset;public int Bytes,Encoded;}
    readonly BinaryReader input;
    readonly Func<byte[],byte[]> open;
    readonly List<Block>[] tracks;
    byte[] mix;
    int loaded=-1;
    public static long Timestamp(string text,int cursor){
        if(text.Length==0||cursor<0||cursor>=text.Length)return -1;
        int i=text.LastIndexOf('\n',cursor)+1;
        int end=text.IndexOf(']',i);if(end<0||cursor>end||text[i]!='[')return -1;
        var match=System.Text.RegularExpressions.Regex.Match(text.Substring(i,Math.Min(end-i+1,256)),@"^\[(\d+):(\d\d):(\d\d)(?: \||\])");
        if(!match.Success||cursor-i>match.Length-1)return -1;
        long h;int m,s;
        if(!long.TryParse(match.Groups[1].Value,out h)||h>100000||!int.TryParse(match.Groups[2].Value,out m)||!int.TryParse(match.Groups[3].Value,out s)||m>=60||s>=60)return -1;
        return (h*3600+m*60+s)*32000L;
    }
    public long Length{get;private set;}
    public long Position{get;private set;}
    public Replay(string path,Func<byte[],byte[]> decrypt){
        open=decrypt;input=new BinaryReader(File.OpenRead(path));
        try{
            var stream=input.BaseStream;
            if(input.ReadInt32()!=0x31414B56)throw new InvalidDataException();
            int count=input.ReadInt32();if(count<1||count>2)throw new InvalidDataException();
            tracks=new List<Block>[count];for(int i=0;i<count;i++)tracks[i]=new List<Block>();
            while(stream.Position<stream.Length){
                int t=input.ReadInt32(),n=input.ReadInt32(),size=input.ReadInt32();
                if(t<0||t>=count||n<2||n>32000||(n&1)!=0||size<1||size>131072||size>stream.Length-stream.Position)throw new InvalidDataException();
                var list=tracks[t];
                if(list.Count>0&&list[list.Count-1].Bytes!=32000)throw new InvalidDataException();
                Length=Math.Max(Length,32000L*list.Count+n);
                list.Add(new Block{Offset=stream.Position,Bytes=n,Encoded=size});
                stream.Position+=size;
            }
            if(Length==0)throw new InvalidDataException();
        }catch{input.Dispose();throw;}
    }
    public void Seek(long bytes){Position=Math.Max(0,Math.Min(Length,bytes))&~1L;}
    void Load(int index){
        if(loaded==index)return;
        if(mix==null)mix=new byte[32000];else Array.Clear(mix,0,mix.Length);
        foreach(var list in tracks){
            if(index>=list.Count)continue;
            var b=list[index];input.BaseStream.Position=b.Offset;
            byte[] raw=open(input.ReadBytes(b.Encoded));
            try{
                if(raw.Length!=b.Bytes)throw new InvalidDataException();
                if(tracks.Length==1)Buffer.BlockCopy(raw,0,mix,0,raw.Length);
                else for(int j=0;j<raw.Length;j+=2){
                    int v=BitConverter.ToInt16(mix,j)+BitConverter.ToInt16(raw,j)/2;
                    mix[j]=(byte)v;mix[j+1]=(byte)(v>>8);
                }
            }finally{Array.Clear(raw,0,raw.Length);}
        }
        loaded=index;
    }
    public int Read(byte[] output,int offset,int count){
        int total=0;
        while(count>0&&Position<Length){
            int p=(int)(Position%32000);Load((int)(Position/32000));
            int n=(int)Math.Min(Length-Position,Math.Min(count,32000-p));
            Buffer.BlockCopy(mix,p,output,offset,n);
            total+=n;offset+=n;count-=n;Position+=n;
        }
        return total;
    }
    public void Dispose(){input.Dispose();if(mix!=null)Array.Clear(mix,0,mix.Length);}
}
