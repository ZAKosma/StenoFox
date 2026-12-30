using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

// Serialized producers and one consumer. Late device callbacks are harmless after close.
sealed class AudioPipe:IDisposable {
    struct Frame {public byte[] Data;public int Track;}
    readonly BlockingCollection<Frame> pending;
    readonly Stack<byte[]> free=new Stack<byte[]>();
    readonly object gate=new object();
    readonly int bytes;
    bool closed,disposed;
    public AudioPipe(int capacity,int frameBytes){pending=new BlockingCollection<Frame>(capacity);bytes=frameBytes;}
    public bool Write(byte[] buffer,int size,int track=0){
        lock(gate){
            if(closed||size==0)return true;
            if(pending.Count>=pending.BoundedCapacity)return false;
            byte[] frame=size==bytes&&free.Count>0?free.Pop():new byte[size];
            Buffer.BlockCopy(buffer,0,frame,0,size);
            return pending.TryAdd(new Frame{Data=frame,Track=track});
        }
    }
    public void Complete(){lock(gate){if(!closed){closed=true;pending.CompleteAdding();}}}
    public void Drain(Action<byte[]> consume){
        DrainTracks((track,data)=>consume(data));
    }
    public void DrainTracks(Action<int,byte[]> consume){
        foreach(var item in pending.GetConsumingEnumerable()){
            var frame=item.Data;consume(item.Track,frame);
            if(frame.Length==bytes)lock(gate)free.Push(frame);
        }
    }
    // Dispose after the consumer exits. Closing wakes a waiting consumer.
    public void Dispose(){
        lock(gate){
            if(disposed)return;
            Complete();disposed=true;free.Clear();
            Frame unused;while(pending.TryTake(out unused)){}
            pending.Dispose();
        }
    }
}
