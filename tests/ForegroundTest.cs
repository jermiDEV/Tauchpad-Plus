using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Tauchpad;

static class ForegroundTest
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd, int action);
    [DllImport("user32.dll")] static extern bool IsIconic(nint hwnd);

    public static int Run()
    {
        var config=Preferences.Load(Path.GetFullPath(@"Tauchpad+\settings.json"));
        var target=Array.Find(config.Zones,b=>b.Active && b.Path=="app:TelegramMessengerLLP.TelegramDesktop_t4vj0pshhgkwm!Telegram.TelegramDesktop.Store")?.Path
            ?? throw new InvalidOperationException("Telegram Desktop is not assigned");
        var app = new Application();
        var demo = new Window {
            Width=420, Height=130, WindowStartupLocation=WindowStartupLocation.CenterScreen, Title="Tauchpad+",
            Content=new TextBlock {Text="Проверка переключения окон Telegram",HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center, FontSize=16} };
        int status=1;
        bool started=false;
        demo.ContentRendered += async (_,_) =>
        {
            if (started) return;
            started=true;
            try
            {
                nint own=new WindowInteropHelper(demo).Handle;
                async Task SwitchBack()
                {
                    demo.Activate();
                    await Task.Delay(180);
                    if (GetForegroundWindow()!=own) throw new Exception("Test window did not receive focus");
                }
                async Task CheckTarget(string scenario)
                {
                    var prior=RunningApp.FindWindow(target);
                    Console.WriteLine($"{scenario} before: visible={prior!=0}, minimized={IsIconic(prior)}, front={GetForegroundWindow()==prior}");
                    await SystemActions.OpenAsync(target);
                    await Task.Delay(250);
                    var current=RunningApp.FindWindow(target);
                    bool front=current!=0 && GetForegroundWindow()==current;
                    bool pinned=(GetWindowLongW(current,-20)&8)!=0;
                    Console.WriteLine($"{scenario} after: front={front}, minimized={IsIconic(current)}, topmost={pinned}");
                    if(!front||IsIconic(current)||pinned)throw new Exception("Expected Telegram in front without pinning");
                }
                await SwitchBack();
                var initial=RunningApp.FindWindow(target);
                bool wasMinimized=initial!=0 && IsIconic(initial);
                await CheckTarget("First activation");

                var shown=RunningApp.FindWindow(target);
                if (shown==0 || !ShowWindowAsync(shown,6)) throw new Exception("Cannot minimize Telegram");
                await Task.Delay(350);
                await SwitchBack();
                await Task.Delay(1050);
                if(GetForegroundWindow()!=own)throw new Exception("Focus was reclaimed");
                Console.WriteLine("Returned to previous window and stayed in front");
                await CheckTarget("Restore");
                if (wasMinimized) ShowWindowAsync(RunningApp.FindWindow(target),6);
                Console.WriteLine("One-shot foreground checks passed");
                status=0;
            }
            catch(Exception e) {Console.Error.WriteLine(e);}
            finally {demo.Close();}
        };
        app.Run(demo);
        return status;
    }
}
