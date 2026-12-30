using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;

// 16 kHz mono. A row holds a normalized log spectrum at a 20 ms step.
sealed class Take {
    public string Heard;
    public float[][] Shape;
    const int Bands=20;
    static readonly double[] coefficients=Enumerable.Range(0,Bands*3)
        .Select(i=>2*Math.Cos(2*Math.PI*170*Math.Pow(38,i/59.0)/16000)).ToArray();
    static readonly double[] window=Enumerable.Range(0,400).Select(i=>.54-.46*Math.Cos(2*Math.PI*i/399)).ToArray();
    public static float[][] Extract(byte[] pcm,int start,int end){
        int peak=0;
        start=Math.Max(0,start);end=Math.Min(end,pcm.Length/2);
        for(int i=start;i<end;i++)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(pcm,2*i)));
        if(peak<300)return null;
        int gate=Math.Max(180,peak/22);
        while(start<end&&Math.Abs((int)BitConverter.ToInt16(pcm,2*start))<gate)start++;
        while(start<end&&Math.Abs((int)BitConverter.ToInt16(pcm,2*(end-1)))<gate)end--;
        if(end-start<3200||end-start>64000)return null;
        var frames=new List<float[]>();
        double[] x=new double[400];
        for(int i=start;i+400<=end;i+=320){
            for(int j=0;j<400;j++)x[j]=BitConverter.ToInt16(pcm,2*(i+j))*window[j]/peak;
            float[] f=new float[Bands];double mean=0,norm=0;
            for(int k=0;k<Bands;k++){
                double power=.01;
                for(int s=0;s<3;s++){
                    double c=coefficients[3*k+s],a=0,b=0;
                    for(int j=0;j<400;j++){double v=x[j]+c*a-b;b=a;a=v;}
                    power+=a*a+b*b-c*a*b;
                }
                f[k]=(float)Math.Log(power);mean+=f[k];
            }
            mean/=Bands;
            for(int k=0;k<Bands;k++){f[k]-=(float)mean;norm+=f[k]*f[k];}
            norm=Math.Sqrt(Math.Max(.01,norm));
            for(int k=0;k<Bands;k++)f[k]/=(float)norm;
            frames.Add(f);
        }
        return frames.ToArray();
    }
    // Time alignment with a bounded duration ratio and stretch penalty.
    public static double Distance(float[][] a,float[][] b){
        int n=a.Length,m=b.Length;
        if(Math.Min(n,m)<.56*Math.Max(n,m))return 1;
        double[] last=Enumerable.Repeat(1e6,m+1).ToArray(),next=new double[m+1];last[0]=0;
        for(int i=1;i<=n;i++){
            next[0]=1e6;
            for(int j=1;j<=m;j++){
                double d=0;for(int k=0;k<Bands;k++){double delta=a[i-1][k]-b[j-1][k];d+=delta*delta;}
                next[j]=.5*d+Math.Min(last[j-1],.04+Math.Min(last[j],next[j-1]));
            }
            var swap=last;last=next;next=swap;
        }
        return last[m]/Math.Max(n,m);
    }
}

sealed class Term {
    public string Text;
    public readonly List<Take> Takes=new List<Take>();
    public override string ToString(){return Text;}
    public double Score(float[][] shape){
        return Takes.Select(t=>Take.Distance(shape,t.Shape)).OrderBy(x=>x).ElementAt(1);
    }
    public double Limit{
        get{
            var a=Takes[0].Shape;var b=Takes[1].Shape;var c=Takes[2].Shape;
            double median=new[]{Take.Distance(a,b),Take.Distance(b,c),Take.Distance(a,c)}.OrderBy(x=>x).ElementAt(1);
            return Math.Min(.25,Math.Max(.105,median*1.25+.035));
        }
    }
    public static bool Reserved(string text){
        string s=text.Trim().ToLowerInvariant();
        return LanguageSupport.Command(s,"en")!=LanguageSupport.Edit.None||LanguageSupport.Command(s,"it")!=LanguageSupport.Edit.None;
    }
}

sealed class VoiceSamples {
    public readonly List<Term> Terms=new List<Term>();
    public bool Enabled=true;
    public byte[] Encode(){
        using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
            w.Write(1);w.Write(Enabled);w.Write(Terms.Count);
            foreach(var term in Terms){
                if(term.Takes.Count!=3)throw new InvalidDataException();
                w.Write(term.Text);
                foreach(var t in term.Takes){
                    w.Write(t.Heard);w.Write(t.Shape.Length);
                    foreach(var f in t.Shape)foreach(float v in f)w.Write(v);
                }
            }
            w.Flush();return ms.ToArray();
        }
    }
    public static VoiceSamples Decode(byte[] data){
        var p=new VoiceSamples();
        using(var r=new BinaryReader(new MemoryStream(data))){
            if(r.ReadInt32()!=1)throw new InvalidDataException();
            p.Enabled=r.ReadBoolean();int count=r.ReadInt32();
            if(count<0||count>48)throw new InvalidDataException();
            for(int i=0;i<count;i++){
                var term=new Term{Text=r.ReadString()};
                for(int j=0;j<3;j++){
                    string heard=r.ReadString();int n=r.ReadInt32();
                    if(n<1||n>201)throw new InvalidDataException();
                    float[][] shape=new float[n][];
                    for(int f=0;f<n;f++){shape[f]=new float[20];for(int k=0;k<20;k++)shape[f][k]=r.ReadSingle();}
                    term.Takes.Add(new Take{Heard=heard,Shape=shape});
                }
                p.Terms.Add(term);
            }
        }
        return p;
    }
    public string Match(string heard,float[][] shape){
        if(!Enabled||shape==null||Term.Reserved(heard))return null;
        double best=1,second=1;string result=null;
        foreach(var term in Terms){
            bool known=term.Takes.Any(t=>t.Heard==heard);
            if(!known&&!term.Takes.Any(t=>Math.Abs(t.Heard.Split(' ').Length-heard.Split(' ').Length)<=1))continue;
            double d=term.Score(shape);
            if(d<best){second=best;best=d;result=d<=(known?term.Limit:Math.Min(.095,term.Limit))?term.Text:null;}
            else second=Math.Min(second,d);
        }
        return second-best<.035?null:result;
    }
}


// Keep only a short, bounded utterance. Never substitute a substring.
sealed class VoiceWindow {
    readonly byte[] pcm=new byte[6*32000];
    int length;bool overflow;
    public void Feed(byte[] data){
        if(overflow)return;
        if(length==0){
            int peak=0;
            for(int i=0;i+1<data.Length;i+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(data,i)));
            if(peak<180)return;
        }
        if(length+data.Length>pcm.Length){overflow=true;return;}
        Buffer.BlockCopy(data,0,pcm,length,data.Length);length+=data.Length;
    }
    public string Finish(VoiceSamples profile,string raw){
        try{
            if(overflow||raw.Length==0||raw.Split(' ').Length>10||Term.Reserved(raw))return null;
            return profile.Match(raw,Take.Extract(pcm,0,length/2));
        }finally{Reset();}
    }
    public void Reset(){Array.Clear(pcm,0,length);length=0;overflow=false;}
}
