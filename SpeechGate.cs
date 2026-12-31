using System;

// Adaptive RMS endpointing, not a neural VAD. Audio is never discarded.
sealed class SpeechGate {
    double noise;
    public int QuietMs{get;private set;}
    public int Threshold{get;private set;}
    public void Reset(){noise=0;QuietMs=0;Threshold=0;}
    public void Boundary(){QuietMs=0;}
    public bool Observe(int rms,int milliseconds,int floor,bool adaptive,bool? neural=null){
        int threshold=floor;
        if(adaptive){
            // Learn only near/below the configured floor; do not learn loud speech as noise.
            if(neural==false||rms<=floor){double alpha=noise==0?1:Math.Min(0.12,milliseconds/800.0);noise+=alpha*(rms-noise);}
            threshold=Math.Max(floor,(int)Math.Min(floor*1.6,noise*1.45));
        }
        Threshold=threshold;
        bool quiet=neural.HasValue?!neural.Value:rms<threshold;
        QuietMs=quiet?Math.Min(60000,QuietMs+milliseconds):0;
        return quiet;
    }
}
