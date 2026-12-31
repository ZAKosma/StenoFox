using System;

// Streaming PCM channel fold-down and rational box resampling. No per-sample allocation.
sealed class CallResampler {
    readonly int rate,channels,bits,frame;
    readonly bool floating;
    readonly byte[] output=new byte[2560];
    int fill,weight;
    double sum;
    public CallResampler(int hz,int count,int width,bool ieee){
        if(hz<8000||hz>192000||count<1||count>32||!(ieee?width==32:width==16||width==24||width==32))
            throw new NotSupportedException("Unsupported system audio format.");
        rate=hz;channels=count;bits=width;floating=ieee;frame=count*(width/8);
    }
    public void Push(byte[] data,int length,Action<byte[],int> emit){
        if(length<0||length>data.Length||length%frame!=0)throw new ArgumentException("Incomplete audio frame.");
        for(int i=0;i<length;i+=frame){
            double sample=0;
            for(int c=0;c<channels;c++){
                int p=i+c*(bits/8);double x;
                if(floating)x=BitConverter.ToSingle(data,p);
                else if(bits==16)x=BitConverter.ToInt16(data,p)/32768.0;
                else if(bits==24)x=((data[p]|data[p+1]<<8|data[p+2]<<16)<<8>>8)/8388608.0;
                else x=BitConverter.ToInt32(data,p)/2147483648.0;
                if(!double.IsNaN(x)&&!double.IsInfinity(x))sample+=Math.Max(-1,Math.Min(1,x));
            }
            sample/=channels;
            int remaining=16000;
            while(remaining>0){
                int n=Math.Min(remaining,rate-weight);sum+=sample*n;weight+=n;remaining-=n;
                if(weight==rate){
                    int v=(int)Math.Max(-32768,Math.Min(32767,Math.Round(sum/rate*32768)));
                    output[fill++]=(byte)v;output[fill++]=(byte)(v>>8);sum=0;weight=0;
                    if(fill==output.Length){emit(output,fill);fill=0;}
                }
            }
        }
        if(fill>0){emit(output,fill);fill=0;}
    }
}

// WASAPI may produce no callbacks when the endpoint is silent. Wall clock supplies
// missing time in bounded frames, with a grace interval for normal callback jitter.
sealed class CallClock {
    readonly byte[] zero=new byte[2560],pending=new byte[2560];
    int used;
    readonly Action<byte[],int> send;
    long samples;
    bool idlePadded;
    public CallClock(Action<byte[],int> write){send=write;}
    public long Samples{get{return samples;}}
    public void Gap(long target){
        if(target-samples>1920000)throw new InvalidOperationException("System audio clock paused for more than two minutes. Restart capture.");
        while(samples<target){
            int n=(int)Math.Min(zero.Length/2,target-samples);
            Data(zero,n*2);
        }
    }
    public void Data(byte[] bytes,int size){
        for(int p=0;p<size;){
            int n=Math.Min(size-p,pending.Length-used);
            Buffer.BlockCopy(bytes,p,pending,used,n);p+=n;used+=n;
            if(used==pending.Length){send(pending,used);used=0;}
        }
        samples+=size/2;
    }
    public void Flush(){if(used>0){send(pending,used);used=0;}}
    public void Before(long elapsedSamples,long incomingSamples){
        long target=Math.Max(0,elapsedSamples-incomingSamples);
        if(target>samples&&(idlePadded||target-samples>4800))Gap(target);
        idlePadded=false;
    }
    public void Idle(long elapsedSamples){if(elapsedSamples-samples>8000){Gap(elapsedSamples-4800);idlePadded=true;}}
}
