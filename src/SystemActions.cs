using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Tauchpad;

internal static class SystemActions
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Title = "Tauchpad+";
    private static string Command => $"\"{Environment.ProcessPath}\" --tray";
    public static bool AutoStart
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Title) as string == Command;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(Title, Command);
            else if (key.GetValue(Title) as string == Command) key.DeleteValue(Title, false);
        }
    }
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint hwnd, int how);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string? args, uint options, out uint pid);
    }
    private static void Activate(string target)
    {
        var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true)!;
        var manager = (IApplicationActivationManager)Activator.CreateInstance(type)!;
        try { manager.ActivateApplication(target[RunningApp.Prefix.Length..], null, 0, out _); }
        finally { Marshal.ReleaseComObject(manager); }
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] private struct InputTick { public uint Size, Tick; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputTick value);
    private static uint LastInput()
    {
        var info = new InputTick { Size = (uint)Marshal.SizeOf<InputTick>() };
        return GetLastInputInfo(ref info) ? info.Tick : 0;
    }
    private static int requestId;
    private const int Restore = 9;

    internal static Task FocusWindowAsync(nint hwnd, Func<bool> stillRequested) =>
        Task.Run(() =>
        {
            try
            {
                if (!stillRequested()) return;
                var window = AutomationElement.FromHandle(hwnd);
                if (window != null && stillRequested() && GetForegroundWindow()!=hwnd)
                    window.SetFocus();
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException
                or COMException or UnauthorizedAccessException or ArgumentException or System.TimeoutException)
            {
            }
        });

    public static async Task OpenAsync(string target)
    {
        if (!RunningApp.IsTarget(target)) throw new ArgumentException("Выберите приложение заново.");
        int request = Interlocked.Increment(ref requestId);
        nint previous = GetForegroundWindow();
        uint input = LastInput();
        long started = Environment.TickCount64;
        nint hwnd = RunningApp.FindWindow(target);
        bool package = RunningApp.IsPackage(target);
        bool launched = hwnd == 0;
        if (launched)
        {
            if (package) Activate(target);
            else
            {
                if (!File.Exists(target)) throw new FileNotFoundException("Приложение не найдено. Выберите его заново.");
                using var process = Process.Start(new ProcessStartInfo(target) {
                    UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target)!
                });
            }
        }

        long until = started + (launched ? 2200 : 1000);
        bool Pending()
        {
            if (request != Volatile.Read(ref requestId) || Environment.TickCount64 >= until) return false;
            nint foreground = GetForegroundWindow();
            if (foreground!=0 && foreground!=previous && foreground!=hwnd) return false;
            return Environment.TickCount64 - started < 150 || LastInput() == input;
        }

        nint restoring = 0;
        while (Pending())
        {
            if (hwnd!=0 && !IsIconic(hwnd)) break;
            if (hwnd!=0 && restoring!=hwnd)
            {
                restoring=hwnd;
                ShowWindowAsync(hwnd, Restore);
            }
            await Task.Delay(40);
            hwnd=RunningApp.FindWindow(target);
        }
        if (hwnd==0 || IsIconic(hwnd) || GetForegroundWindow()==hwnd || !Pending()) return;

        if (SetForegroundWindow(hwnd)) await Task.Delay(40);
        if (GetForegroundWindow()==hwnd || !Pending()) return;
        await FocusWindowAsync(hwnd, () => Pending() && RunningApp.FindWindow(target)==hwnd);
        if (!package || launched || GetForegroundWindow()==hwnd || !Pending()) return;
        await Task.Delay(90);
        if (GetForegroundWindow()!=hwnd && Pending()) Activate(target);
    }
}
