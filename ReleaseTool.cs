using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;

static class ReleaseTool {
    static int Main(string[] args){
        try{
            if(args.Length!=2)throw new Exception("Usage: ReleaseTool update|rollback|uninstall INSTALLATION_DIRECTORY");
            string dest=Path.GetFullPath(args[1]),source=AppDomain.CurrentDomain.BaseDirectory;
            using(var mutex=new Mutex(false,@"Local\VoxKeyTray")){
                bool got=false;try{
                    try{got=mutex.WaitOne(0);}catch(AbandonedMutexException){got=true;}
                    if(!got)throw new Exception("Quit StenoFox from its tray menu first.");
                    foreach(var p in Process.GetProcessesByName("StenoFox.Inference"))using(p){throw new Exception("An inference worker is running. Wait for it to exit.");}
                    if(args[0]=="update")Console.WriteLine("Updated. Rollback backup: "+ReleaseFiles.Apply(source,dest));
                    else if(args[0]=="rollback"){ReleaseFiles.Rollback(dest,ReleaseFiles.Latest(dest));Console.WriteLine("Previous files restored.");}
                    else if(args[0]=="uninstall"){
                        Console.WriteLine("Remove StenoFox executables? Models, backups and personal data remain. Type REMOVE to confirm.");
                        if(Console.ReadLine()!="REMOVE")return 2;
                        using(var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
                            string exe=Path.Combine(dest,"StenoFox.exe");
                            if(run!=null&&String.Equals((run.GetValue("StenoFox") as string??"").Trim('"'),exe,StringComparison.OrdinalIgnoreCase))run.DeleteValue("StenoFox",false);
                        }
                        ReleaseFiles.Uninstall(dest);Console.WriteLine("Executables removed. Data and models retained.");
                    }else throw new Exception("Unknown operation.");
                }finally{if(got)mutex.ReleaseMutex();}
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
