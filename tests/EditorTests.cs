using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Tauchpad;
using Binding = Tauchpad.Binding;

static partial class Check
{
    static void ProfileMigration()
    {
        const string legacy = "work/legacy-profile.json";
        const string converted = "work/converted-profile.json";
        const string target = "app:Example.Mail_123abc!Mail";
        File.WriteAllText(legacy, """
            {
              "Corners": [
                { "Millimeters": 18, "HoldMs": 650 },
                { "Millimeters": 12, "Path": "app:Example.Mail_123abc!Mail", "Enabled": true,
                  "DoubleTap": true, "TapIntervalMs": 350 },
                {},
                { "Millimeters": 20 }
              ]
            }
            """);

        Preferences.Load(legacy).Save(converted);
        var zones = Preferences.Load(converted).Zones;
        Expect(zones.Length == 4, "legacy zone count");
        int[] sizes = [18, 12, 13, 20];
        for (int i = 0; i < sizes.Length; i++)
            Expect(zones[i].Box == ZoneBox.Corner(i, sizes[i]) && zones[i].Millimeters == null,
                "migrated corner " + i);
        Expect(!zones[0].Active && !zones[0].DoubleTap && zones[0].HoldMs == 650, "migrated hold");
        Expect(zones[1].Active && zones[1].Path == target && zones[1].DoubleTap &&
            zones[1].TapIntervalMs == 350, "migrated app and double tap");
    }

    static void EditorTests()
    {
        ProfileMigration();
        void Render(MainWindow w,string file)
        {
            w.Layout.Measure(new Size(1136,726));
            w.Layout.Arrange(new Rect(0,0,1136,726));
            w.Layout.UpdateLayout();
            File.WriteAllBytes("work/"+file+".png",Png(w.Layout,1136,726));
        }
        var grid = ZoneBox.Draw(30.4,22.7,10.2,12.4,true);
        Expect(grid==new ZoneBox(10,12.5,20,10),"reverse drawing on grid");
        Expect(grid.Move(100,100,true)==new ZoneBox(82.6,42.82,20,10),"move clips to edge");
        Expect(grid.Size(10,10,true).Contains(20,17.5,true),"circle center");
        Expect(!grid.Size(10,10,true).Contains(15,12.5,true),"circle cuts corners");
        var random=new Random(19);
        Edge[] edges=[Edge.Left,Edge.Top,Edge.Bottom,Edge.Right,Edge.Top|Edge.Left,Edge.Top|Edge.Right,Edge.Bottom|Edge.Left,Edge.Bottom|Edge.Right];
        for(int i=0;i<2000;i++)
        {
            bool circle=i%2==1;
            var z=new ZoneBox(random.Next(-5,120),random.Next(-5,65),random.Next(150),random.Next(90)).Fit(circle);
            var r=z.Resize(edges[(i/2)%8],random.Next(-160,160),random.Next(-100,100),i%3==0,circle);
            if(r.X<0||r.Y<0||r.W<5||r.H<5||r.X+r.W>102.60001||r.Y+r.H>52.82001 || (circle && r.W!=r.H))
                throw new Exception("Resize escaped surface "+r);
        }
        Console.WriteLine("2,000 resize and boundary cases passed");
        var w=new MainWindow(true);
        var pad=w.Pad;
        var cfg=pad.Config;
        Render(w,"editor-base");
        static Point Pt(double x,double y)=>new(x*680/102.6,y*350/52.82);
        pad.BeginEdit(Pt(20,12.5)); pad.EndEdit(Pt(50,27.5));
        Expect(cfg.Zones.Length==5 && pad.Selected==4 && cfg.Zones[4].Box==new ZoneBox(20,12.5,30,15),"draw fifth zone");
        var first=cfg.Zones[4].Box;
        pad.BeginEdit(Pt(35,20)); pad.EndEdit(Pt(40,25));
        Expect(cfg.Zones[4].Box==first.Move(5,5,true),"drag existing zone");
        pad.BeginEdit(Pt(55,32.5));pad.EndEdit(Pt(60,37.5));
        Expect(cfg.Zones[4].Box==new ZoneBox(25,17.5,35,20),"bottom-right resize");
        pad.BeginEdit(Pt(50,25));pad.Abort();pad.EndEdit(Pt(70,35));
        Expect(cfg.Zones[4].Box.W==35 && cfg.Zones[4].Box.X==25,"abort without commit");
        w.History(false); Expect(cfg.Zones[4].Box==first.Move(5,5,true),"undo resize");
        w.History(true); Expect(cfg.Zones[4].Box.W==35,"redo resize");
        w.CircleMode.IsChecked=true;
        var zone=cfg.Zones[4];
        Expect(zone.Circle && zone.Box.W==20 && zone.Box.H==20,"shape conversion");
        w.SizeW.Text="18,5"; w.ApplyNumber(w.SizeW);
        Expect(zone.Box.W==18.5 && zone.Box.H==18.5,"decimal input for diameter");
        w.PosX.Text="41.5";w.ApplyNumber(w.PosX);
        w.PosY.Text="17";w.ApplyNumber(w.PosY);
        w.SizeH.Text="NaN";w.ApplyNumber(w.SizeH);
        Expect(zone.Box==new ZoneBox(41.5,17,18.5,18.5),"exact coordinates and malformed value");
        Expect(pad.Hit(Pt(42,17.5))<0 && pad.Hit(Pt(50,26))==4,"drawing hit test matches shape");
        w.Alpha.Value=44;
        ((Button)w.ZoneColors.Children[4]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(zone.Tint==4 && zone.Opacity==56,"colour and alpha");
        w.Assign(new RunningApp(Path.GetFullPath("demo.exe"),"Пример",null));
        w.TapMode.IsChecked=true; w.Duration.Value=350;
        var inside=new Finger(2,50,26);
        var g=new Gesture(cfg,Surface.Asus);
        int Tap(long t)
        {
            g.Update([inside],false,t,false);
            return g.Update([inside with {Down=false,Confident=false}],false,t+70,false);
        }
        Expect(Tap(0)<0 && Tap(245)==4,"custom location triggers at lift");
        w.CommitArea(-1,new ZoneBox(16,31,20,10));
        w.CommitArea(-1,new ZoneBox(70,23,22,18));
        w.Select(4);
        w.Received([inside],false,Environment.TickCount64);
        w.RefreshLive();
        Render(w,"circles");
        w.Received([inside with {Down=false}],false,Environment.TickCount64);
        w.ThemeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(cfg.Light,"light theme");
        Render(w,"light");
        w.SettingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(w.Settings.Visibility==Visibility.Visible,"settings dialog");
        ((Button)w.AccentColors.Children[3]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Render(w,"settings");
        cfg.Save("work/zones-test.json");
        var copy=Preferences.Load("work/zones-test.json");
        Expect(copy.Zones.Length==7 && copy.Light && copy.Accent==3 && copy.Zones[4].Tint==4 && copy.Zones[4].Circle &&
               copy.Zones[4].Box==zone.Box && copy.Zones[4].Active && copy.Zones[4].TapIntervalMs==350,"new format roundtrip");
        w.Close();
        var overlap=new Preferences{Zones=[zone.Copy(),zone.Copy()]};
        Expect(Surface.Asus.Hit(inside,overlap.Zones,false)==1,"most recent hit");
        overlap.Zones[1].Enabled=false;
        Expect(Surface.Asus.Hit(inside,overlap.Zones,false)==0,"disabled overlays do not interfere");
        var empty=new MainWindow(true);
        for(int i=0;i<4;i++)empty.RemoveZone();
        Expect(empty.Pad.Selected==-1 && empty.Pad.Config.Zones.Length==0,"delete all zones");
        Render(empty,"empty");
        empty.Pad.Config.Save("work/empty-zones.json");
        Expect(Preferences.Load("work/empty-zones.json").Zones.Length==0,"keep empty saved state");
        empty.History(false);
        Expect(empty.Pad.Config.Zones.Length==1 && empty.Pad.Selected==0,"undo delete");
        empty.History(true);
        empty.CommitArea(-1,new ZoneBox(21,8,18,8));
        Expect(empty.Pad.Config.Zones.Length==1 && empty.Pad.Selected==0,"create after empty");
        empty.Close();
        Console.WriteLine("Zone editor checks passed");
    }
}
