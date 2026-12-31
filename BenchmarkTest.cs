using System;
class BenchmarkTest {
    static void Main(string[] args){
        var o=new Options{FinalModel="whisper-base",Threads=2,Backend=0};
        o.Normalize();
        string report=PerformanceProbe.Run(args[0],o,()=>false);
        if(!report.Contains("Actual backend: Whisper CPU")||!report.Contains("Warm real-time factor"))throw new Exception(report);
        Console.WriteLine(report);
        o.Backend=99;o.Normalize();if(o.Backend!=0)throw new Exception("Invalid backend not normalized.");
        Console.WriteLine("PASS benchmark and invalid backend migration");
    }
}
