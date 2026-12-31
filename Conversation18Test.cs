using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
class Conversation18Test {
    static int passed;
    static void Check(bool x,string name){if(!x)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
    static byte[] Convert(int rate,int channels,int bits,bool ieee,byte[] input,int split){
        var resampler=new CallResampler(rate,channels,bits,ieee);
        var result=new List<byte>();
        for(int i=0;i<input.Length;i+=split){
            int n=Math.Min(split,input.Length-i);var b=new byte[n];Buffer.BlockCopy(input,i,b,0,n);
            resampler.Push(b,n,(p,count)=>{for(int j=0;j<count;j++)result.Add(p[j]);});
        }
        return result.ToArray();
    }
    static void Main(){
        var stereo=new byte[48000*8];
        for(int i=0;i<48000;i++){Buffer.BlockCopy(BitConverter.GetBytes(.75f),0,stereo,i*8,4);Buffer.BlockCopy(BitConverter.GetBytes(-.25f),0,stereo,i*8+4,4);}
        var a=Convert(48000,2,32,true,stereo,8*127);
        Check(a.Length==32000&&Enumerable.Range(0,16000).All(i=>BitConverter.ToInt16(a,2*i)==8192),"48 kHz float stereo folds to 16 kHz PCM");
        Check(a.SequenceEqual(Convert(48000,2,32,true,stereo,stereo.Length)),"resampling invariant across callback boundaries");
        var pcm=new byte[44100*2];for(int i=0;i<44100;i++)Buffer.BlockCopy(BitConverter.GetBytes((short)-12345),0,pcm,i*2,2);
        a=Convert(44100,1,16,false,pcm,2*111);
        Check(a.Length==32000&&Enumerable.Range(0,16000).All(i=>BitConverter.ToInt16(a,2*i)==-12345),"44.1 kHz PCM exact sample count");
        a=Convert(16000,1,24,false,new byte[]{0,0,128,255,255,127},6);
        Check(BitConverter.ToInt16(a,0)==-32768&&BitConverter.ToInt16(a,2)==32767,"24-bit signed extremes");
        a=Convert(16000,1,32,true,BitConverter.GetBytes(float.NaN),4);
        Check(a.Length==2&&BitConverter.ToInt16(a,0)==0,"nonfinite float safe");
        var bytes=new List<byte>();var frames=new List<int>();var clock=new CallClock((b,n)=>{frames.Add(n);bytes.AddRange(b.Take(n));});
        clock.Before(32000,1600);clock.Data(Enumerable.Repeat((byte)5,3200).ToArray(),3200);
        clock.Idle(48000);clock.Gap(48000);clock.Flush();
        Check(clock.Samples==48000&&bytes.Count==96000&&bytes.Take(60800).All(x=>x==0)&&bytes.Skip(60800).Take(3200).All(x=>x==5)&&bytes.Skip(64000).All(x=>x==0),"silent loopback gaps and timeline aligned");
        Check(frames.Take(frames.Count-1).All(x=>x==2560),"bounded queue frame batching");
        var stream=new CallResampler(48000,2,32,true);var silent=new byte[480*8];long produced=0;
        Action<byte[],int> countBytes=(b,n)=>produced+=n;
        for(int i=0;i<12000;i++)stream.Push(silent,silent.Length,countBytes);
        Check(produced==120L*32000,"two simulated minutes of continuous audio retain exact duration");
        var v=new TurnVocabulary();v.Set(1,"StenoFox; Kosma; StenoFox");v.Set(2,"Milano");
        Check(v.Get(1)=="StenoFox, Kosma"&&v.Get(2)=="Milano"&&v.Get(0)=="","speaker hints isolated and unknown speaker unprompted");
        string text=TurnTags.Prefix(16000*9,2,"it","System audio")+"ciao\r\n"+TurnTags.Prefix(16000*2,1,"en","Microphone")+"hello\r\n"+TurnTags.Prefix(99L*3600*16000,0,"fr")+"bonjour";
        var points=TurnIndex.Read(text);
        Check(points.Count==3&&points[0].Seconds==2&&points[1].Seconds==9&&points[2].Seconds==99*3600,"timeline chronological despite completion order");
        Check(TurnIndex.Read(text,"ciao").Count==1&&TurnIndex.Read(text,"Speaker 1").Count==1&&TurnIndex.Read(text," | fr]").Count==1,"timeline text speaker and language search");
        Check(text.Substring(points[1].Index,points[1].Length).Contains("System audio"),"timeline selection stays tied to original exact offset");
        Check(TurnIndex.Partner(text,"[00:00:02 | Speaker 1 · Microphone | en] hola\r\n"+text,points[1]).Preview.EndsWith("ciao"),"paired transcript navigation matches generated tags");
        Check(Replay.Timestamp(text,points[2].Index+3)==99L*3600*32000,"long recording timestamp navigation");
        var cluster=new Clusters();var vector=new[]{2f,0f};
        Check(cluster.Assign(vector,150)==1&&vector[0]==2,"voice centroid does not mutate caller embedding");
        Check(cluster.Assign(new[]{float.NaN,0f},150)==0&&cluster.Assign(new[]{0f,0f},150)==0,"invalid embeddings unassigned");
        Check(cluster.Assign(new[]{0f,1f},130)==2&&cluster.Assign(new[]{.707f,.707f},180)==0,"ambiguous embeddings avoid confident assignment");
        Check(cluster.Assign(new[]{1f,.1f},150)==1&&cluster.Assign(new[]{0f,1f},150)==2,"stable speaker IDs across turns");
        Exception error;
        int calls=0;
        Check(ConversationDecode.English("hello",ConversationDecode.Language("auto","en"),_=>{calls++;return "wrong";},out error)=="hello"&&calls==0&&error==null,"English original skips redundant translation decode");
        Check(ConversationDecode.English("ciao",ConversationDecode.Language("auto","it"),language=>{calls++;return language=="it"?"hello":"";},out error)=="hello"&&calls==1&&error==null,"Italian turn translated using detected language");
        Check(ConversationDecode.English("bonjour",ConversationDecode.Language("auto","fr"),language=>{throw new IOException("worker failed");},out error)=="[Translation unavailable]"&&error is IOException,"translation failure returns aligned placeholder");
        Check(ConversationDecode.Language("es","it")=="es"&&ConversationDecode.Language("auto","bad|tag")=="auto","fixed language respected and invalid tag sanitized");
        var opts=new Options{ConversationMode=4};opts.Normalize();Check(opts.ConversationMode==4,"new call modes persist");
        Console.WriteLine(passed+" checks passed.");
    }
}
