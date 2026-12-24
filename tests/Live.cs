using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Tauchpad;
static class Live
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    internal static int Observe(bool doubleTapPreview=false)
    {
        var config=Preferences.Load(Path.GetFullPath(@"Tauchpad+\settings.json"));
        if(config.Zones.Length<2)throw new InvalidOperationException("Add a second zone to run this diagnostic.");
        if(doubleTapPreview) config.Zones[1].DoubleTap=true;
        var target=config.Zones[1].Path;
        if(!doubleTapPreview && !config.Zones[1].Active) throw new Exception("No binding");
        var a = new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var w=new Window();
        using var source = HwndSource.FromHwnd(new WindowInteropHelper(w).EnsureHandle());
        var g=new Gesture(config,Surface.Asus);
        using var pad=new PadInput(source);
        int attempts=0,success=0,confirmed=0;
        long at=0;
        bool before=false;
        pad.Invalid=()=>g.Cancel();
        pad.Frame=(c,click,time,leftDown)=>{
            if(c.Length==0)return;
            bool start=!g.Tracking && c[0].Down;
            int id=g.Update(c,click,time,doubleTapPreview,leftDown);
            if(doubleTapPreview)
            {
                if(start && Surface.Asus.Hit(c[0],config.Zones)==1) attempts++;
                if(!c[0].Down && g.WaitingAt(time)==1) Console.WriteLine("First tap accepted");
                if(id==1){success++; Console.WriteLine("Double tap accepted");}
                return;
            }
            if(start && g.Candidate==1)
            {
                attempts++;
                before=RunningApp.FindWindow(target)==GetForegroundWindow();
            }
            if(id==1){success++; at=Environment.TickCount64; Console.WriteLine($"Recognized zone 02, confidence on lift={c[0].Confident}, foreground before={before}");}
        };
        pad.Connect();
        Console.WriteLine("READY");
        var wait = new DispatcherFrame();
        long until=Environment.TickCount64 + 75000;
        var timer = new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        timer.Tick+=(_,_)=>{
            if(at>0 && Environment.TickCount64-at>=950)
            {
                at=0;
                nint window=RunningApp.FindWindow(target);
                bool front=window!=0 && GetForegroundWindow()==window;
                Console.WriteLine($"Foreground after={front}");
                if(!before && front)confirmed++;
            }
            if(Environment.TickCount64>=until || confirmed>0 || (doubleTapPreview && success>0)) wait.Continue=false;
        };
        timer.Start(); Dispatcher.PushFrame(wait); timer.Stop();
        Console.WriteLine($"Zone 02 attempts={attempts} matches={success} switches={confirmed}");
        return 0;
    }
}
