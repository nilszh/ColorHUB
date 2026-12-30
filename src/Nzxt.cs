using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Lüfter am NZXT RGB & Fan Controller. Protokoll wie in liquidctl (smart_device.py) beschrieben.
// OpenRGB darf das Gerät gleichzeitig für die Farben offen haben.
class Nzxt : IDisposable
{
    public const int Count = 3;
    [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, Page, In, Out, Feature; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest; }
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, int flags);
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, int flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string f, uint access, int share, IntPtr sec, int mode, int flags, IntPtr t);
    [DllImport("hid")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid")] static extern int HidP_GetCaps(IntPtr p, out Caps c);

    readonly FileStream read, write;
    readonly int inLen, outLen;
    readonly object gate = new object();
    int[] mode = new int[Count], rpm = new int[Count], duty = new int[Count]; DateTime seen = DateTime.MinValue;

    static string Find()
    {
        var g = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030"); int n;
        if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0) return null;
        var b = new char[n]; if (CM_Get_Device_Interface_ListW(ref g, null, b, n, 0) != 0) return null;
        foreach (var p in new string(b).Split('\0')) if (p.IndexOf("vid_1e71&pid_2020", StringComparison.OrdinalIgnoreCase) >= 0) return p;
        return null;
    }

    static SafeFileHandle Open(string path)
    {
        var h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); int e = Marshal.GetLastWin32Error();
        if (h.IsInvalid) throw new IOException(e == 32 || e == 5 ? "belegt" : "Der NZXT-Controller lässt sich nicht öffnen (Fehler " + e + ").");
        return h;
    }

    public Nzxt()
    {
        string path = Find(); if (path == null) throw new IOException("Der NZXT-Controller wurde nicht gefunden.");
        var a = Open(path); IntPtr p; Caps c;
        if (!HidD_GetPreparsedData(a, out p)) { a.Close(); throw new IOException("Der NZXT-Controller antwortet nicht."); }
        HidP_GetCaps(p, out c); HidD_FreePreparsedData(p); inLen = c.In; outLen = c.Out;
        read = new FileStream(a, FileAccess.ReadWrite, 1, true);
        try
        {
            write = new FileStream(Open(path), FileAccess.ReadWrite, 1, true);
            new Thread(Reader) { IsBackground = true, Name = "NZXT" }.Start();
        }
        catch { Dispose(); throw; }
    }

    // Wartet auf den Status. Die Lüftererkennung dauert etwa 5 Sekunden und kommt nur dran, wenn der Controller noch schweigt.
    public void Prepare()
    {
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < (k == 0 ? 15 : 100); i++) { if (Age < 2) return; Thread.Sleep(100); }
            if (k == 0) { Send(0x60, 0x02, 0x01, 0xE8, 1, 0x01, 0xE8, 1); Thread.Sleep(300); Send(0x60, 0x03); } // Status jede halbe Sekunde, dann erkennen
        }
        throw new IOException("Der NZXT-Controller meldet keine Lüfter.");
    }

    public void Dispose() { try { read.Close(); } catch { } try { if (write != null) write.Close(); } catch { } }

    void Send(params byte[] d) { var b = new byte[Math.Max(outLen, d.Length)]; d.CopyTo(b, 0); write.Write(b, 0, b.Length); write.Flush(); }

    void Reader()
    {
        var b = new byte[Math.Max(inLen, 64)];
        try
        {
            while (true)
            {
                if (read.Read(b, 0, b.Length) <= 0) return;
                if (b[0] != 0x67 || b[1] != 0x02) continue;
                lock (gate) { for (int i = 0; i < Count; i++) { mode[i] = b[16 + i]; rpm[i] = b[24 + 2 * i] | b[25 + 2 * i] << 8; duty[i] = b[40 + i]; } seen = DateTime.UtcNow; }
            }
        }
        catch { } // geschlossen oder abgezogen, das fällt am fehlenden Status auf
    }

    // Sekunden seit der letzten Meldung des Controllers
    public double Age { get { lock (gate) return (DateTime.UtcNow - seen).TotalSeconds; } }
    public int[] Rpm { get { lock (gate) return (int[])rpm.Clone(); } }
    public int[] Duty { get { lock (gate) return (int[])duty.Clone(); } }
    public bool[] Used { get { lock (gate) return Array.ConvertAll(mode, m => m != 0); } }

    public void Set(int fan, int percent)
    {
        var d = new byte[] { 0x62, 0x01, (byte)(1 << fan), 0, 0, 0 };
        d[3 + fan] = (byte)Math.Max(30, Math.Min(100, percent)); // nie langsamer als 30 %
        Send(d);
    }
}
