using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Tauchpad;

internal sealed class PadInput : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Device { public nint Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential)] private struct Registration { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] private struct Header { public uint Type, Size; public nint Handle, WParam; }
    [DllImport("user32.dll")] private static extern uint GetRawInputDeviceList([Out] Device[]? list, ref uint n, uint size);
    [DllImport("user32.dll")] private static extern uint GetRawInputDeviceInfoW(nint h, uint what, nint data, ref uint n);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(nint raw, uint command, nint data, ref uint size, uint headerSize);
    [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern int GetMessageTime();
    private const int Input = 0xff, DeviceChange = 0xfe, Power = 0x218;
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    private readonly HwndSource window;
    private nint buffer = Marshal.AllocHGlobal(65536);
    private nint handle;
    private Decoder? decoder;
    private bool registered;
    private readonly Finger[] batch = new Finger[5];
    private int expected, used;
    private uint scan;
    private bool button, leftDown;
    public Action<string?>? Status;
    public delegate void OnFrame(ReadOnlySpan<Finger> contacts, bool button, long time, bool leftDown);
    public OnFrame? Frame;
    public Action? Invalid;
    public Decoder? Current => decoder;
    public PadInput(HwndSource source) { window = source; window.AddHook(Hook); }
    private static bool Register(uint flags, nint hwnd) => RegisterRawInputDevices(
        [new Registration { Page = 13, Usage = 5, Flags = flags, Target = hwnd }], 1, (uint)Marshal.SizeOf<Registration>());

    public void Connect()
    {
        decoder?.Dispose(); decoder = null;
        expected = used = 0;
        Invalid?.Invoke();
        if (!registered) registered = Register(0x100 | 0x2000, window.Handle);
        if (!registered) { Status?.Invoke("Нет доступа к Raw Input"); return; }
        uint size = (uint)Marshal.SizeOf<Device>(), n = 0;
        if (GetRawInputDeviceList(null, ref n, size) != uint.MaxValue && n is > 0 and < 4096)
        {
            Device[] list = new Device[n];
            if (GetRawInputDeviceList(list, ref n, size) != uint.MaxValue)
            foreach (var dev in list)
            {
                if (dev.Type != 2) continue;
                uint chars = 16384;
                if (GetRawInputDeviceInfoW(dev.Handle, 0x20000007, buffer, ref chars) == uint.MaxValue ||
                    Marshal.PtrToStringUni(buffer)?.Contains("ASUF1203", StringComparison.OrdinalIgnoreCase) != true) continue;
                uint len = 0;
                if (GetRawInputDeviceInfoW(dev.Handle, 0x20000005, 0, ref len) == uint.MaxValue || len == 0 || len > 65536) continue;
                nint ptr = Marshal.AllocHGlobal((int)len);
                if (GetRawInputDeviceInfoW(dev.Handle, 0x20000005, ptr, ref len) != uint.MaxValue &&
                    Decoder.TryCreate(ptr, out decoder))
                {
                    handle = dev.Handle;
                    Status?.Invoke(null);
                    return;
                }
                Marshal.FreeHGlobal(ptr);
            }
        }
        Status?.Invoke("Тачпад ASUF1203 не найден");
    }

    private nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == DeviceChange || (msg == Power && wParam == 18)) Connect();
        if (msg != Input || decoder == null) return 0;
        uint len = 65536;
        uint read = GetRawInputData(lParam, 0x10000003, buffer, ref len, HeaderSize);
        if (read == uint.MaxValue || read < HeaderSize + 8) { Discard(); return 0; }
        var h = Marshal.PtrToStructure<Header>(buffer);
        if (h.Type != 2 || (h.Handle != 0 && h.Handle != handle)) return 0;
        nint hid = buffer + (int)HeaderSize;
        int size = Marshal.ReadInt32(hid), count = Marshal.ReadInt32(hid, 4);
        if (size != decoder.Report.Length || count < 1 || (long)size * count + HeaderSize + 8 > read)
        { Discard(); return 0; }
        long now = Environment.TickCount64;
        uint delay = unchecked((uint)(now - GetMessageTime()));
        bool mouseLeft = (GetAsyncKeyState(1) & 0x8000) != 0;
        bool mouseRight = (GetAsyncKeyState(2) & 0x8000) != 0;
        for (int i = 0; i < count; i++)
        {
            Marshal.Copy(hid + 8 + size * i, decoder.Report, 0, size);
            Process(now - delay, mouseRight || delay > 250, mouseLeft);
        }
        return 0;
    }
    private void Discard() { used = expected = 0; Invalid?.Invoke(); }

    internal void Process(long time, bool clicked, bool mouseLeft = false)
    {
        if (decoder == null || !decoder.Read(out var item, out var total, out var stamp, out var pressed))
        { Discard(); return; }
        if (total != 0)
        {
            if (expected != 0) Discard();
            expected = (int)total; scan = stamp; button = leftDown = false;
        }
        if (expected == 0 || stamp != scan || used >= expected) { Discard(); return; }
        button |= clicked || pressed;
        leftDown |= mouseLeft;
        batch[used++] = item;
        if (used == expected)
        {
            var frame = batch.AsSpan(0, used);
            used = expected = 0;
            Frame?.Invoke(frame, button, time, leftDown);
        }
    }

    public void Dispose()
    {
        if (buffer == 0) return;
        window.RemoveHook(Hook);
        if (registered) Register(1, 0);
        decoder?.Dispose(); decoder = null;
        Marshal.FreeHGlobal(buffer); buffer = 0;
    }
}

internal sealed class Decoder : IDisposable
{
    private const int Success = 0x110000;
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(nint data, [Out] ushort[] caps);
    [DllImport("hid.dll")] private static extern int HidP_GetSpecificValueCaps(int type, ushort page, ushort link, ushort usage, [Out] byte[] caps, ref ushort count, nint data);
    [DllImport("hid.dll")] private static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, nint data, byte[] buf, uint size);
    [DllImport("hid.dll")] private static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint length, nint data, byte[] buf, uint size);
    internal nint Descriptor { get; private set; }
    internal readonly byte[] Report;
    internal readonly byte Id;
    private readonly ushort[] usages = new ushort[16];
    private readonly uint length;
    private readonly double scaleX, scaleY;
    private Decoder(nint ptr, uint size, byte id, int x, int y)
    {
        Descriptor = ptr; length = size; Id = id; Report = new byte[size];
        scaleX = Surface.Asus.Width / x; scaleY = Surface.Asus.Height / y;
    }
    public static bool TryCreate(nint ptr, out Decoder? instance)
    {
        instance = null;
        var caps = new ushort[32];
        if (HidP_GetCaps(ptr, caps) != Success || caps[0] != 5 || caps[1] != 13 || caps[2] is < 4 or > 1024) return false;
        byte[] v = new byte[72];
        ushort n = 1;
        if (HidP_GetSpecificValueCaps(0, 1, 1, 0x30, v, ref n, ptr) != Success) return false;
        int x = BitConverter.ToInt32(v, 44);
        byte id = v[2]; n = 1;
        if (HidP_GetSpecificValueCaps(0, 1, 1, 0x31, v, ref n, ptr) != Success) return false;
        int y = BitConverter.ToInt32(v, 44);
        if (x < 100 || y < 100 || v[2] != id) return false;
        instance = new Decoder(ptr, caps[2], id, x, y);
        return true;
    }
    private bool Get(ushort page, ushort link, ushort usage, out uint value) =>
        HidP_GetUsageValue(0, page, link, usage, out value, Descriptor, Report, length) == Success;

    internal bool Read(out Finger item, out uint count, out uint scan, out bool button)
    {
        item = default; count = scan = 0; button = false;
        if (Report[0] != Id || !Get(13, 0, 0x54, out count) || count > 5 ||
            !Get(13, 0, 0x56, out scan) || !Get(13, 1, 0x51, out var id) ||
            !Get(1, 1, 0x30, out var x) || !Get(1, 1, 0x31, out var y)) return false;
        uint n = (uint)usages.Length;
        if (HidP_GetUsages(0, 13, 1, usages, ref n, Descriptor, Report, length) != Success) return false;
        var flags = usages.AsSpan(0, (int)n);
        item = new Finger(id, x * scaleX, y * scaleY, flags.Contains((ushort)0x42), flags.Contains((ushort)0x47));
        n = (uint)usages.Length;
        if (HidP_GetUsages(0, 9, 0, usages, ref n, Descriptor, Report, length) != Success) return false;
        button = n > 0;
        return true;
    }
    public void Dispose()
    {
        if (Descriptor != 0) Marshal.FreeHGlobal(Descriptor);
        Descriptor = 0;
    }
}
