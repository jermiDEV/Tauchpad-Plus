using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tauchpad;
using Binding = Tauchpad.Binding;

static partial class Check
{
    static int checks;
    static void Expect(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        checks++;
    }
    static void Logic()
    {
        var settings = new Preferences();
        var g = new Gesture(settings, Surface.Asus);
        var p = new Finger(1, 4, 5);
        var q = new Finger(2, 20, 20);
        for (int i=0; i<4;i++)
        {
            var a = new Finger(0, i % 2 == 0 ? 2 : 100, i<2 ? 3 : 50);
            var b = a with { Down=false };
            Expect(g.Update([a], false, 1, false)==-1 && g.Candidate==-1 && Surface.Asus.Hit(a,settings.Zones)==i, "inactive zone "+i);
            Expect(g.Update([b], false, 500, false)==-1,"unassigned");
            Expect(g.Update([a],false,800,true)==-1 && g.Update([b],false,1200,true)==i,"preview");
            settings.Zones[i] = new Binding {Box=ZoneBox.Corner(i,13),Enabled=true,Path=Path.GetFullPath("dummy.exe")};
            Expect(g.Update([a],false,1,false)==-1 && g.Update([b],false,400,false)==-1,"short");
            Expect(g.Update([a],false,2,false)==-1 && g.Update([a],false,700,false)==-1 &&
                g.Update([b],false,701,false)==i && g.Update([b],false,720,false)==-1,"one launch");
        }
        var upper = new Finger(4, 99, 3);
        var lift = upper with { Down=false, Confident=false };
        settings.Zones[1].Box = ZoneBox.Corner(1,9);
        settings.Zones[1].HoldMs = 300;
        foreach (int duration in new[] { 703, 1000, 781 })
        {
            g.Update([upper],false,0,false);
            g.Update([upper with {X=98.4}],false,duration-8,false);
            Expect(g.Update([lift],false,duration,false)==1,"confidence reset on lift");
            Expect(g.Update([lift],false,duration+1,false)==-1,"no duplicate");
        }
        foreach(var bad in new[] { lift with {Id=2}, lift with {X=80} })
        {
            g.Update([upper],false,0,false);
            Expect(g.Update([bad],false,700,false)==-1,"invalid lift");
        }
        g.Update([upper],false,0,false);
        Expect(g.Update([lift],false,299,false)==-1,"too short");
        g.Update([upper],false,0,false);
        Expect(g.Update([lift],true,750,false)==-1,"button on lift");
        g.Update([upper],false,0,false);
        g.Update([upper with {Confident=false}],false,660,false);
        Expect(g.Update([lift],false,700,false)==-1,"low confidence before lift");
        void Reject(Finger start, Finger[] middle, bool press=false, bool mode=false)
        {
            g.Reset();
            g.Update([start],false,0,mode); g.Update(middle,press,300,false); g.Update([p],false,450,false);
            Expect(g.Update([p with {Down=false}],false,600,false)==-1,"must cancel");
        }
        Reject(p,[q]); Reject(p,[p,q]); Reject(p,[p],true); Reject(p,[p],false,true);
        Reject(p,[p with {X=7}]); Reject(p,[p with {Confident=false}]);
        Reject(p with {X=22},[p]);
        settings.Paused=true; Reject(p,[p]); settings.Paused=false;
        settings.Zones[0].Enabled=false; Reject(p,[p]); settings.Zones[0].Enabled=true;
        settings.Zones[0].HoldMs=800; Reject(p,[p]);
        settings.Zones[0].Box=ZoneBox.Corner(0,18);
        Expect(Surface.Asus.Hit(p with {X=16},settings.Zones)==0,"zone resize");
        string file = Path.GetFullPath("work/test-prefs.json");
        settings.Save(file);
        var copy=Preferences.Load(file);
        Expect(copy.Zones[0].HoldMs==800 && copy.Zones[0].Box.W==18 && copy.Zones[3].Active,"reload");
    }
    static void DoubleTapLogic()
    {
        const string example="work/old-taps.json";
        File.WriteAllText(example, """{"Corners":[{"HoldMs":750},{"Millimeters":9},{},{}]}""");
        var pref=Preferences.Load(example);
        Expect(!pref.Zones[0].DoubleTap && pref.Zones[0].HoldMs==750 &&
            pref.Zones[1].Box.W==9 && pref.Zones[1].TapIntervalMs==300,"old config defaults");
        var g=new Gesture(pref,Surface.Asus);
        var p=new Finger(1,99,3);
        var q=new Finger(3,3,3);
        var zone=pref.Zones[1];
        foreach(var b in pref.Zones)
        {
            b.DoubleTap=true; b.Enabled=true; b.Path=Path.GetFullPath("demo.exe");
        }
        int Tap(Finger finger, long time, int duration=65, bool preview=false, bool mouse=false, bool hard=false)
        {
            Expect(g.Update([finger], false, time, preview)==-1, "no launch on contact");
            return g.Update([finger with {Down=false,Confident=false}], hard, time+duration, preview,mouse);
        }
        for (int i=0;i<4;i++)
        {
            var a=new Finger(0,i%2==0?4:99,i<2?4:49);
            Expect(Tap(a,0)==-1 && g.WaitingAt(365)==i && g.WaitingAt(366)==-1,"one tap and timeout");
            Expect(Tap(a with {Id=2},365)==i && g.WaitingAt(431)<0,"gap inclusive, new ID");
            Expect(Tap(a,450)==-1,"third tap cannot repeat prior pair");
            g.Reset();
        }
        Expect(Tap(p,0)==-1 && Tap(p,366)==-1 && Tap(p,540)==1,"late second tap starts a new pair");
        Expect(Tap(p,0)==-1 && Tap(q,100)==-1 && Tap(p,200)==-1,"different corners");
        g.Reset();
        Expect(Tap(p,0,251)==-1 && g.WaitingAt(252)<0 && Tap(p,300)==-1,"long first");
        Expect(Tap(p,430,480)==-1 && g.WaitingAt(910)<0,"long second");
        Expect(Tap(p,0,mouse:true)==-1 && g.Update([p],false,125,false,true)==-1 &&
               g.Update([p with {Down=false}],false,175,false,true)==1,"Windows synthesized tap buttons");
        Expect(Tap(p,0)==-1 && Tap(p,120,hard:true)==-1 && Tap(p,240)==-1,"physical button");
        g.Cancel();
        Expect(Tap(p,350)==-1,"cancel preview or settings");
        g.Reset();
        Expect(Tap(p,0,preview:true)==-1 && Tap(p,100)==-1,"preview cannot arm background");
        g.Reset();
        zone.Enabled=false;
        Expect(Tap(p,0)==-1 && Tap(p,100)==-1 && g.WaitingAt(190)<0,"disabled");
        Expect(Tap(p,200,preview:true)==-1 && Tap(p,320,preview:true)==1,"disabled test mode");
        zone.Enabled=true;
        pref.Paused=true;
        Expect(Tap(p,0)==-1 && Tap(p,125)==-1 && g.WaitingAt(200)<0,"paused");
        pref.Paused=false;
        foreach (var other in new Finger[][] { [q,p], [p with {X=95}], [p with {Confident=false}] })
        {
            g.Reset();
            Tap(p,0); g.Update([p],false,110,false);
            g.Update(other,false,130,false);
            Expect(g.Update([p with {Down=false}],false,170,false)==-1 && Tap(p,220)==-1, "invalid contact cancels pair");
        }
        g.Reset();
        zone.DoubleTap=false;
        Expect(Tap(p,0)==-1 && Tap(p,160)==-1 && Tap(p,400,480)==1,"hold mode unchanged");
        zone.DoubleTap=true; zone.TapIntervalMs=550;
        pref.Save("work/test-taps.json");
        var copy=Preferences.Load("work/test-taps.json").Zones[1];
        Expect(copy.DoubleTap && copy.TapIntervalMs==550 && copy.HoldMs==400 && copy.Active, "persist");
        Expect(Tap(p,0)==-1 && Tap(p,565)==1,"custom interval");
    }
    static void DoubleTapUI(MainWindow w)
    {
        w.Select(1);
        w.Duration.Value=850;
        w.TapMode.IsChecked=true;
        Expect(w.Duration.Value==300 && w.Duration.Minimum==150 && w.Duration.Maximum==600 &&
            w.Pad.Config.Zones[1].DoubleTap, "mode selector changes timing");
        w.Duration.Value=450;
        w.Select(3);
        Expect(w.HoldMode.IsChecked==true && w.Duration.Value==400,"independent corner mode");
        w.Select(1);
        Expect(w.TapMode.IsChecked==true && w.Duration.Value==450, "tap timing stays");
        w.HoldMode.IsChecked=true;
        Expect(w.Duration.Value==850 && w.Duration.Maximum==1200, "hold timing stays");
        w.TapMode.IsChecked=true;
        var ui=w.Layout;
        ui.Measure(new Size(1136,726)); ui.Arrange(new Rect(0,0,1136,726)); ui.UpdateLayout();
        File.WriteAllBytes("work/double-tap.png",Png(ui,1136,726));
        var finger=new Finger(1,99,3);
        long now=Environment.TickCount64;
        w.Received([finger],false,now-170);
        w.Received([finger with {Down=false}],false,now-100);
        Expect(w.LiveText.Text.Contains("ещё раз") && w.Meter.Width==45,"first tap feedback");
        w.Received([finger],false,now-55);
        w.Received([finger with {Down=false}],false,now);
        Expect(w.Pad.Flash==1 && w.LiveText.Text.Contains("распознан"),"second tap feedback");
        w.HoldMode.IsChecked=true; w.Duration.Value=400; w.Select(0);
    }
    static byte[] Png(FrameworkElement element, int w, int h)
    {
        var drawing = new DrawingVisual();
        using (var ctx = drawing.RenderOpen())
            ctx.DrawRectangle(new VisualBrush(element) {Stretch=Stretch.Fill},null,new Rect(0,0,w,h));
        var b = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        b.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(b));
        using var s = new MemoryStream();
        encoder.Save(s);
        return s.ToArray();
    }
    static void Icon(FrameworkElement logo)
    {
        int[] sizes = [16,24,32,48,64,128,256];
        using var memory = new MemoryStream();
        using var w = new BinaryWriter(memory);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int start=6+16*sizes.Length;
        var pngs = new byte[sizes.Length][];
        for (int i=0;i<sizes.Length;i++)
        {
            int side=sizes[i];
            var bytes=pngs[i]=Png(logo,side,side);
            w.Write((byte)side); w.Write((byte)side); w.Write((short)0);
            w.Write((short)1); w.Write((short)32); w.Write(bytes.Length); w.Write(start);
            start+=bytes.Length;
        }
        foreach(var bytes in pngs) w.Write(bytes);
        File.WriteAllBytes("work/pad.ico", memory.ToArray());
    }
    [DllImport("hid.dll")] static extern int HidP_SetUsageValue(int type,ushort page,ushort link,ushort usage,uint value,nint descriptor,[In,Out] byte[] bytes,uint size);
    [DllImport("hid.dll")] static extern int HidP_SetUsages(int type,ushort page,ushort link,ushort[] usages,ref uint count,nint descriptor,[In,Out] byte[] bytes,uint size);
    static void Hardware(MainWindow window)
    {
        var source=(HwndSource)HwndSource.FromHwnd(new WindowInteropHelper(window).EnsureHandle());
        using var pad=new PadInput(source);
        pad.Status = error=>Console.WriteLine(error??"Connected to ASUF1203 with Raw Input");
        pad.Connect();
        var d=pad.Current??throw new Exception("Missing device");
        var pref=new Preferences();
        var g=new Gesture(pref,Surface.Asus);
        int result=-1,frames=0, contacts=0,invalid=0;
        pad.Frame=(items,button,time,leftDown)=>{
            frames++; contacts=items.Length;
            result=g.Update(items,button,time,true,leftDown);
            window.Received(items,button,time,leftDown);
        };
        pad.Invalid=()=>{invalid++;g.Cancel();};
        void Report(uint total,uint id,uint x,uint y,bool down,uint scan,long time,bool confident=true)
        {
            var data=d.Report; Array.Clear(data); data[0]=d.Id;
            uint len=(uint)data.Length;
            void Set(ushort page,ushort link,ushort code,uint value) =>
                Expect(HidP_SetUsageValue(0,page,link,code,value,d.Descriptor,data,len)==0x110000,"encode "+code);
            Set(13,0,0x54,total);Set(13,0,0x56,scan);Set(13,1,0x51,id);Set(1,1,0x30,x);Set(1,1,0x31,y);
            ushort[] flags=!confident ? [] : down ? [(ushort)0x42,(ushort)0x47] : [(ushort)0x47];
            uint n=(uint)flags.Length;
            if (n!=0) Expect(HidP_SetUsages(0,13,1,flags,ref n,d.Descriptor,data,len)==0x110000,"tip");
            pad.Process(time,false);
        }
        long now=Environment.TickCount64;
        Report(1,0,3200,40,true,1,now-500);
        Expect(g.Candidate==1,"right corner via HID");
        Report(1,0,3200,40,false,2,now);
        Expect(result==1,"right corner release");
        Report(1,0,3200,40,true,3,now+100);
        Report(1,0,3200,40,false,4,now+803,false);
        Expect(result==1,"ASUF1203 lift without Confidence via HID");
        pref.Zones[1].DoubleTap=true;
        Report(1,1,3200,40,true,5,now+910);
        Report(1,1,3200,40,false,6,now+980,false);
        Expect(result<0 && g.WaitingAt(now+1000)==1,"first HID tap");
        Report(1,3,3180,60,true,7,now+1090);
        Report(1,3,3180,60,false,8,now+1150,false);
        Expect(result==1,"second HID tap");
        for (uint j=0;j<5;j++) Report(j==0?5u:0,j,400+j*535,450+j*160,true,9,now+1200);
        Expect(invalid==0 && frames==9 && contacts==5 && result==-1,"5 contacts per frame");
        Console.WriteLine("Single and five-contact HID frames OK");
        window.Select(1);
        window.Layout.UpdateLayout();
        File.WriteAllBytes("work/touch.png",Png(window.Layout,1136,726));
    }
    private const string ProbeKey = "TAUCHPAD_LOCAL_TEST_CHILD";
    static void LaunchCheck()
    {
        string exe=Environment.ProcessPath!;
        Expect(Path.GetFileName(exe).Equals("Check.exe",StringComparison.OrdinalIgnoreCase),"Run Check.exe from the tests build");
        string token=Guid.NewGuid().ToString("N");
        using var receipt = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.ManualReset, "TauchpadTest-"+token);
        Environment.SetEnvironmentVariable(ProbeKey,token);
        try { SystemActions.OpenAsync(exe).GetAwaiter().GetResult(); }
        finally { Environment.SetEnvironmentVariable(ProbeKey,null); }
        Expect(receipt.WaitOne(5000),"Test child did not confirm launch");
        Console.WriteLine("EXE launch confirmed by child process");
    }
    static void CheckList(bool wantTelegram)
    {
        var list = System.Threading.Tasks.Task.Run(RunningApp.List).GetAwaiter().GetResult();
        Console.WriteLine("Running apps: "+list.Length);
        var ids = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in list)
        {
            Expect(ids.Add(a.Target) && RunningApp.IsTarget(a.Target),"unique launchable targets");
            Expect(a.Image==null || a.Image.IsFrozen,"icon usable across threads");
        }
        Expect(!RunningApp.IsTarget("app:bad!a") && !RunningApp.IsTarget("app:abc_123!x --flag") &&
               !RunningApp.IsTarget("app:abc_123!x/evil"), "invalid target filtering");
        if (!wantTelegram) return;
        var tg = Array.Find(list, app => app.Packaged &&
            app.Target.Contains("Telegram", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Open Telegram Desktop from the Microsoft Store first.");
        Expect(tg.Image != null, "Store app metadata");
        Expect(RunningApp.FindWindow(tg.Target) != 0, "Telegram window");
        var p = new Preferences();
        p.Zones[0].Path = tg.Target;
        p.Zones[0].Enabled = true;
        const string json = "work/test-pick.json";
        p.Save(json);
        var b = Preferences.Load(json).Zones[0];
        Expect(b.Path == tg.Target && b.Active, "Store app saved and restored");
    }
    static void CheckPicker(MainWindow w)
    {
        w.ShowActivated=false; w.ShowInTaskbar=false; w.Opacity=0; w.Show();
        w.Select(1);
        w.ChooseApp.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Expect(w.Picker.Visibility == Visibility.Visible, "picker appears");
        var wait = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        long until = Environment.TickCount64 + 8000;
        timer.Tick += (_,_) => { if (w.Choices.Items.Count > 0 || Environment.TickCount64 > until) wait.Continue=false; };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(wait);
        timer.Stop();
        w.Search.Text = "zzxx123noSuchMatch";
        Expect(w.Choices.Items.Count==0 && w.NoApps.Text.Length>0,"empty filter");
        w.Search.Text = "TeLeGr";
        Expect(w.Choices.Items.Count>0 && w.Choices.Items[0] is RunningApp {Packaged:true},"search store app");
        w.UpdateLayout(); w.Layout.Measure(new Size(1136,726)); w.Layout.Arrange(new Rect(0,0,1136,726)); w.Layout.UpdateLayout();
        File.WriteAllBytes("work/picker.png",Png(w.Layout,1136,726));
        var container=w.Choices.ItemContainerGenerator.ContainerFromIndex(0);
        var button=VisualTreeHelper.GetChild(container,0) as System.Windows.Controls.Button;
        Expect(button!=null,"selectable button");
        button!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Expect(w.Picker.Visibility==Visibility.Collapsed && w.Pad.Config.Zones[1].Active &&
               w.AppName.Text.Contains("Telegram") && w.AppIcon.Source!=null,"select Telegram");
        Expect(!w.Pad.Config.Zones[0].Active,"other corner unchanged");
        w.UpdateLayout(); w.Layout.Measure(new Size(1136,726)); w.Layout.Arrange(new Rect(0,0,1136,726)); w.Layout.UpdateLayout();
        File.WriteAllBytes("work/picked.png",Png(w.Layout,1136,726));
        w.RemoveApp.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Expect(!w.Pad.Config.Zones[1].Active && w.AppIcon.Source==null,"remove");
        Console.WriteLine("Picker -> search -> select Telegram -> remove OK (test config)");
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            if(Environment.GetEnvironmentVariable(ProbeKey) is string token && Guid.TryParseExact(token,"N",out _))
            {
                using var receipt = System.Threading.EventWaitHandle.OpenExisting("TauchpadTest-"+token);
                receipt.Set();
                return 0;
            }
            if(Array.Exists(args,a=>a=="--test-cover")) return BackgroundTest.Cover();
            if(Array.Exists(args,a=>a=="--background")) return BackgroundTest.Run();
            if(Array.Exists(args,a=>a=="--foreground")) return ForegroundTest.Run();
            if(Array.Exists(args,a=>a=="--observe-taps")) return Live.Observe(true);
            if(Array.Exists(args,a=>a=="--observe-corner")) return Live.Observe();
            Directory.CreateDirectory("work");
            if (Array.Exists(args,a=>a=="--launch")) LaunchCheck();
            Logic(); DoubleTapLogic();
            if(Array.Exists(args,a=>a=="--list"||a=="--telegram")) CheckList(Array.Exists(args,a=>a=="--telegram"));
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            EditorTests();
            var window=new MainWindow(true);
            var ui=window.Layout;
            ui.Measure(new Size(1136,726)); ui.Arrange(new Rect(0,0,1136,726)); ui.UpdateLayout();
            File.WriteAllBytes("work/preview.png",Png(ui,1136,726));
            Icon(window.Logo);
            DoubleTapUI(window);
            if (Array.Exists(args,a=>a=="--telegram")) CheckPicker(window);
            window.Select(2); window.CommitArea(2,ZoneBox.Corner(2,20)); window.Duration.Value=1200;
            Expect(window.Pad.Config.Zones[2].Box.W==20 && window.Pad.Config.Zones[2].HoldMs==1200,"slider binding");
            window.Select(0); Expect(window.Pad.Config.Zones[0].Box.W==13,"independent zones");
            if (!Array.Exists(args,a=>a=="--offline")) Hardware(window);
            window.Close();
            if (Array.Exists(args,a=>a=="--smoke"))
            {
                app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                var real = new MainWindow();
                new WindowInteropHelper(real).EnsureHandle();
                Console.WriteLine("Tray start: "+real.DeviceText.Text);
                Expect(real.DeviceText.Text=="ASUS Precision Touchpad","tray start");
                real.ShowActivated=false;real.ShowInTaskbar=false;real.Opacity=0;
                real.Show();real.UpdateLayout();
                real.TrayButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                Expect(!real.IsVisible,"hidden");
                real.Show();Expect(real.IsVisible,"reopened");
                Console.WriteLine("Reopen from tray OK");
                app.Shutdown();
            }
            Console.WriteLine("All checks passed: "+checks);
            return 0;
        } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
    }
}
