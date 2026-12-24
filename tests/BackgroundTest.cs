using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Tauchpad;

internal static class BackgroundTest
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h,int command);

    public static int Cover()
    {
        var app = new Application();
        var cover = new Window {
            Width=420, Height=130, WindowStartupLocation=WindowStartupLocation.CenterScreen, Title="Tauchpad+",
            Content=new TextBlock {Text="Проверка фонового переключения на Telegram",
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center, FontSize=16} };
        var timeout=new DispatcherTimer {Interval=TimeSpan.FromSeconds(15)};
        timeout.Tick+=(_,_)=>cover.Close();
        timeout.Start();
        return app.Run(cover);
    }
    public static int Run()
    {
        var app = new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var hidden=new MainWindow();
        app.Startup+=async (_,_)=>{
            try { await Verify(hidden); app.Shutdown(0); }
            catch(Exception e) { Console.Error.WriteLine(e.Message); app.Shutdown(1); }
        };
        return app.Run();
    }
    static async Task Verify(MainWindow hidden)
    {
        var config=Preferences.Load(Path.GetFullPath(@"Tauchpad+\settings.json"));
        var binding=Array.Find(config.Zones,b=>b.Active && b.Path=="app:TelegramMessengerLLP.TelegramDesktop_t4vj0pshhgkwm!Telegram.TelegramDesktop.Store")?.Copy()
            ?? throw new InvalidOperationException("Telegram Desktop is not assigned");
        string target=binding.Path;
        binding.Box=new ZoneBox(42,16,20,20);
        binding.Circle=true;
        hidden.Pad.Config.Zones=[binding];
        hidden.Pad.Config.Paused = false;
        using var cover=Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--test-cover") {
            UseShellExecute=false, CreateNoWindow=true })!;
        try
        {
            nint coverWindow=0;
            for (int i=0;i<30;i++)
            {
                await Task.Delay(100);
                cover.Refresh();
                coverWindow=cover.MainWindowHandle;
                if(coverWindow!=0 && GetForegroundWindow()==coverWindow) break;
                if(i==6 && coverWindow!=0)
                    await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
            }
            if (coverWindow==0 || GetForegroundWindow()!=coverWindow)
                throw new Exception("Test inconclusive: no foreground test window.");
            await Task.Delay(350);
            async Task Check(string name)
            {
                nint prior=RunningApp.FindWindow(target);
                Console.WriteLine($"{name}: cover active={GetForegroundWindow()==coverWindow}, visible={prior!=0}, minimized={IsIconic(prior)}");
                if(GetForegroundWindow()!=coverWindow)throw new Exception("Test window no longer active");
                if (name=="Focus provider")
                {
                    if(prior==0 || IsIconic(prior))throw new Exception("Provider needs a visible window");
                    await SystemActions.FocusWindowAsync(prior,()=>GetForegroundWindow()==coverWindow);
                }
                else if(name=="Tray gesture" || name=="Double tap")
                {
                    if(hidden.IsActive || hidden.IsVisible)throw new Exception("Test instance should be hidden");
                    var finger=new Finger(4,52,26);
                    long now=Environment.TickCount64;
                    binding.DoubleTap=name=="Double tap";
                    if (binding.DoubleTap)
                    {
                        hidden.Received([finger], false, now-230);
                        hidden.Received([finger with {Down=false}], false, now-160);
                        if(GetForegroundWindow()!=coverWindow)throw new Exception("Single tap launched");
                        hidden.Received([finger], false, now-60);
                    }
                    else
                    {
                        hidden.Received([finger], false, now-binding.HoldMs-120);
                        hidden.Received([finger], false, now-16);
                    }
                    hidden.Received([finger with {Down=false,Confident=false}], false, now);
                }
                else await SystemActions.OpenAsync(target);
                await Task.Delay(name is "Tray gesture" or "Double tap" ? 950 : 350);
                nint current=RunningApp.FindWindow(target);
                bool active=current!=0 && GetForegroundWindow()==current;
                bool pinned=(GetWindowLongW(current,-20)&8)!=0;
                Console.WriteLine($"Result: front={active}, minimized={IsIconic(current)}, topmost={pinned}");
                if (!active||IsIconic(current)||pinned)throw new Exception("Expected Telegram in front once");
            }
            await Check("Background activation");
            await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
            await Task.Delay(360);
            await Check("Focus provider");
            await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
            await Task.Delay(1200);
            if(GetForegroundWindow()!=coverWindow) throw new Exception("Other window did not stay in front");
            Console.WriteLine("Cover remained in front; Telegram still open and not pinned");
            await Check("Tray gesture");
            await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
            await Task.Delay(350);
            await Check("Double tap");
            await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
            await Task.Delay(350);
            if(!ShowWindowAsync(RunningApp.FindWindow(target),6)) throw new Exception("Could not minimize Telegram");
            await Task.Delay(400);
            if(GetForegroundWindow()!=coverWindow)
            {
                await SystemActions.FocusWindowAsync(coverWindow,()=>!cover.HasExited);
                await Task.Delay(250);
            }
            await Check("Background restore");
        }
        finally { if(!cover.HasExited) {cover.Refresh();cover.CloseMainWindow();} }
    }
}
