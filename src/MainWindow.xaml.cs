using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

namespace Tauchpad;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint handle, int msg, nint w, nint l);
    internal static readonly int Restore = RegisterWindowMessage("TauchpadPlus.ASUF1203.Open.v1");
    [STAThread] public static void Main(string[] args)
    {
        using var single = new Mutex(true, @"Local\TauchpadPlus.ASUF1203.v1", out var owner);
        bool tray = args.Contains("--tray");
        if (!owner) { if (!tray && Restore != 0) PostMessage(0xffff, Restore, 0, 0); return; }
        var app = new Application();
        var window = new MainWindow();
        app.MainWindow = window;
        if (tray) new WindowInteropHelper(window).EnsureHandle(); else window.Show();
        app.Run();
        GC.KeepAlive(single);
    }
}

public partial class MainWindow : Window
{
    internal static string ZoneName(int i) => $"Зона {i+1:00}";
    private readonly string file = Path.Combine(AppContext.BaseDirectory, "settings.json");
    private readonly Preferences prefs = new();
    private readonly Gesture gesture;
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(240) };
    private readonly DispatcherTimer display = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly bool testing;
    private readonly bool damaged;
    private Forms.NotifyIcon? tray;
    private Forms.ToolStripMenuItem? pause;
    private Icon? icon;
    private PadInput? input;
    private int index = -1;
    private bool ready, quitting, dirty, configuring;
    private long lastFrame, flashUntil, nextLaunch;
    private int touchCount;
    private Binding Current => prefs.Zones[index];
    private bool Preview => testing || IsActive || configuring || Picker.Visibility == Visibility.Visible || Settings.Visibility == Visibility.Visible;
    internal MainWindow(bool test = false)
    {
        testing = test;
        if (!testing)
        {
            try { prefs = Preferences.Load(file); }
            catch (Exception) { damaged = true; }
        }
        gesture = new Gesture(prefs, Surface.Asus);
        InitializeComponent();
        double scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width-12)/1136, (SystemParameters.WorkArea.Height-12)/726));
        Width = 1136*scale; Height = 726*scale;
        ((System.Windows.Shell.WindowChrome)System.Windows.Shell.WindowChrome.GetWindowChrome(this)).CaptionHeight = 66*scale;
        Pad.Config = prefs;
        SetupEditor();
        SetTheme();
        LoadZones(Math.Max(0,Array.FindIndex(prefs.Zones,z=>z.Active)));
        saveTimer.Tick += (_,_) => Save();
        display.Tick += (_,_) => RefreshLive();
        Activated += (_,_) => { gesture.Cancel(); UpdateFooter(); };
        Deactivated += (_,_) => { gesture.Cancel(); Save(); UpdateFooter(); };
        if (testing) return;
        try { StartupToggle.IsChecked = SystemActions.AutoStart; }
        catch { StartupToggle.IsEnabled = false; }
        SourceInitialized += Init;
        Closing += (_,e) => { if (!quitting) { e.Cancel = true; SendToTray(); } };
        Closed += (_,_) =>
        {
            Save(); display.Stop(); input?.Dispose();
            if (tray != null) { tray.Visible = false; tray.ContextMenuStrip?.Dispose(); tray.Dispose(); }
            icon?.Dispose();
        };
        if (damaged) Loaded += (_,_) => MessageBox.Show(this, "Не удалось прочитать настройки. При следующем сохранении исходный файл будет скопирован в резервный файл.", "Tauchpad+");
    }

    private void Init(object? sender, EventArgs e)
    {
        NativeFrame();
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source.AddHook(RestoreHook);
        icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (Icon)System.Drawing.SystemIcons.Application.Clone();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть Tauchpad+", null, (_,_) => BringBack());
        pause = new Forms.ToolStripMenuItem("Приостановить запуски") { Checked = prefs.Paused };
        pause.Click += (_,_) =>
        {
            prefs.Paused = !prefs.Paused; pause.Checked = prefs.Paused;
            Changed(); Save(); UpdateFooter();
        };
        menu.Items.Add(pause);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выход", null, (_,_) => { quitting = true; Close(); Application.Current.Shutdown(); });
        tray = new Forms.NotifyIcon { Icon = icon, Text = "Tauchpad+", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_,args) => { if (args.Button == Forms.MouseButtons.Left) BringBack(); };
        menu.Opening += (_,_) => { configuring = true; gesture.Cancel(); };
        menu.Closed += (_,_) => { configuring = false; gesture.Cancel(); };
        input = new PadInput(source) {
            Frame = Received, Invalid = () => { gesture.Cancel(); Pad.Update([]); touchCount = 0; },
            Status = error =>
            {
                DeviceLight.Fill = error == null ? Brushes.MediumAquamarine : Brushes.Coral;
                DeviceText.Text = error ?? "ASUS Precision Touchpad";
                DeviceText.ToolTip = error == null ? "ASUF1203  ·  HID over I²C  ·  до 5 касаний" : "Проверьте, включён ли тачпад в Windows.";
            }
        };
        input.Connect();
        UpdateFooter();
    }
    private nint RestoreHook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == Program.Restore && message != 0) { Dispatcher.InvokeAsync(BringBack); handled = true; }
        return 0;
    }
    private void BringBack()
    {
        gesture.Cancel(); Show(); WindowState = WindowState.Normal; Activate();
        if (input?.Current == null) input?.Connect();
    }
    private void SendToTray() { if (Picker.Visibility==Visibility.Visible) ClosePicker(); if(Settings.Visibility==Visibility.Visible)HideSettings(); Pad.Abort(); gesture.Cancel(); Save(); Hide(); }
    private void ToTray(object sender, RoutedEventArgs e) => SendToTray();
    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void SetTimingRange()
    {
        bool doubleTap = Current.DoubleTap;
        TimingLabel.Text = doubleTap ? "Интервал между тапами" : "Время удержания";
        Duration.Minimum = doubleTap ? 150 : 300;
        Duration.Maximum = doubleTap ? 600 : 1200;
        Duration.Value = doubleTap ? Current.TapIntervalMs : Current.HoldMs;
        Duration.ToolTip = doubleTap ? "Максимальная пауза между первым и вторым касанием" : "Минимальное время удержания пальца";
        System.Windows.Automation.AutomationProperties.SetName(Duration, TimingLabel.Text + " в миллисекундах");
    }
    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        ready = false;
        Remember();
        Current.DoubleTap = sender == TapMode;
        SetTimingRange();
        ready = true;
        Changed();
    }
    private void Adjust(object sender, RoutedPropertyChangedEventArgs<double> args)
    {
        if (!ready || index<0) return;
        Remember("duration");
        if (Current.DoubleTap) Current.TapIntervalMs = (int)Math.Round(Duration.Value);
        else Current.HoldMs = (int)Math.Round(Duration.Value);
        Changed(false);
    }
    private void AlphaChanged(object sender, RoutedPropertyChangedEventArgs<double> args)
    {
        if (!ready || index<0) return;
        Remember("alpha");
        Current.Opacity = 100-(int)Math.Round(Alpha.Value);
        Changed(false);
    }
    private void ToggleCorner(object sender, RoutedEventArgs e)
    {
        if(index<0)return;
        Remember();
        Current.Enabled = EnabledToggle.IsChecked == true;
        Changed();
    }
    private void ChooseFile(object sender, RoutedEventArgs e)
    {
        configuring = true;
        gesture.Cancel();
        try
        {
            var dialog = new Microsoft.Win32.OpenFileDialog {
                Title = "Выберите приложение", Filter = "Приложения (*.exe)|*.exe",
                CheckFileExists = true, Multiselect = false, DereferenceLinks = true };
            if (dialog.ShowDialog(this) != true) return;
            if (!Path.GetExtension(dialog.FileName).Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dialog.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            { MessageBox.Show(this, "Выберите другое приложение с расширением .exe.", "Tauchpad+"); return; }
            Assign(RunningApp.Describe(dialog.FileName));
        }
        finally { configuring = false; gesture.Cancel(); }
    }
    private void Forget(object sender, RoutedEventArgs e)
    {
        Remember();
        Current.Path = ""; Current.Enabled = false;
        Pad.Apps[index]=null; Select(index); ScheduleSave();
    }
    private void ToggleStartup(object sender, RoutedEventArgs e)
    {
        try { SystemActions.AutoStart = StartupToggle.IsChecked == true; }
        catch (Exception err)
        {
            StartupToggle.IsChecked = !StartupToggle.IsChecked;
            MessageBox.Show(this, err.Message, "Не удалось изменить автозапуск");
        }
    }
    private void Changed(bool full=true)
    {
        gesture.Cancel();
        if(full)RefreshEditor(); else UpdateLabels();
        ScheduleSave();
    }
    private void ScheduleSave()
    {
        if (testing) return;
        dirty = true;
        saveTimer.Stop(); saveTimer.Start();
    }
    private bool backedUp;
    private void Save()
    {
        saveTimer.Stop();
        if (!dirty) return;
        dirty = false;
        try
        {
            if (damaged && !backedUp && File.Exists(file))
            {
                File.Copy(file, file + "." + DateTime.Now.Ticks + ".bak");
                backedUp = true;
            }
            prefs.Save(file);
        }
        catch (Exception ex) { Notify("Не удалось сохранить настройки", ex.Message); }
    }
    private void Notify(string title, string message) => tray?.ShowBalloonTip(4500, title, message, Forms.ToolTipIcon.Warning);
    private void UpdateFooter()
    {
        if (tray != null) tray.Text = prefs.Paused ? "Tauchpad+ · Пауза" : "Tauchpad+";
        FooterTitle.Text = prefs.Paused ? "Запуски на паузе" : Preview ? "Режим проверки" : "Фоновый режим";
        FooterNote.Text = prefs.Paused ? "Чтобы возобновить запуски, снимите паузу в меню значка в трее." :
            Preview && index>=0 && Current.DoubleTap ? "Приложения не запускаются. Windows может передать двойной щелчок окну под курсором." :
            Preview ? "Пока окно активно, жесты подсвечивают зоны. Изменения сохраняются автоматически." :
            "Выполните назначенный жест в любой включённой зоне.";
    }

    internal void Received(ReadOnlySpan<Finger> frame, bool button, long time, bool leftDown = false)
    {
        bool preview = Preview;
        int completed = gesture.Update(frame, button, time, preview, leftDown);
        if ((IsVisible && WindowState != WindowState.Minimized) || testing)
        {
            lastFrame = time;
            Pad.Update(frame); touchCount = 0;
            foreach (var f in frame) if (f.Down) touchCount++;
            if (completed >= 0) { Pad.Flash = completed; flashUntil = time + 1300; }
            if (touchCount > 0) Pad.Flash = -1;
            if (!display.IsEnabled || touchCount == 0) { display.Start(); RefreshLive(); }
        }
        if (preview || completed < 0 || time < nextLaunch) return;
        nextLaunch = time + 800;
        Launch(prefs.Zones[completed].Path);
    }
    private async void Launch(string target)
    {
        try { await SystemActions.OpenAsync(target); }
        catch (Exception ex) { Notify("Не удалось открыть приложение", ex.Message); }
    }
    internal void RefreshLive()
    {
        long now = Environment.TickCount64;
        if (now >= flashUntil) { if (Pad.Flash >= 0) Pad.InvalidateVisual(); Pad.Flash = -1; }
        if (now - lastFrame > 6200 || (!testing && !IsVisible))
        {
            if (touchCount != 0) Pad.Update([]);
            touchCount = 0;
        }
        double progress = gesture.Progress(now);
        Meter.Width = (Pad.Flash >= 0 ? 1 : progress) * 90;
        int waiting = gesture.WaitingAt(now);
        int highlight=gesture.Candidate>=0 ? gesture.Candidate : waiting;
        if(Pad.Tracking!=highlight || Pad.Fraction!=progress)
        {
            Pad.Tracking=highlight; Pad.Fraction=progress; Pad.InvalidateVisual();
        }
        if (Pad.Flash >= 0)
            LiveText.Text = ZoneName(Pad.Flash) + " · Жест распознан";
        else if (waiting >= 0)
            LiveText.Text = ZoneName(waiting) + " · Коснитесь ещё раз";
        else if (touchCount > 0 && gesture.Tapping)
            LiveText.Text = ZoneName(gesture.Candidate) + (gesture.SecondTap ? " · Второй тап" : " · Первый тап");
        else if (touchCount > 0 && gesture.Candidate >= 0)
            LiveText.Text = ZoneName(gesture.Candidate) + (progress >= 1 ? " · Отпустите палец" : " · Удерживайте палец");
        else if (touchCount > 0)
            LiveText.Text = "Касаний на панели: " + touchCount;
        else if(index<0)
            LiveText.Text = "Создайте зону для проверки жеста";
        else
            LiveText.Text = Current.DoubleTap
                ? $"Дважды коснитесь зоны с паузой до {Current.TapIntervalMs} мс"
                : $"Удерживайте палец в зоне {Current.HoldMs} мс и отпустите";
        if (Pad.Flash < 0 && touchCount == 0 && waiting < 0) display.Stop();
    }
}
