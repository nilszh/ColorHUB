using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Ein offenes USB-HID-Gerät. Lesen und Schreiben dürfen aus zwei Threads kommen.
class Hid : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, Page, In, Out, Feature; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest; }
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, int flags);
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, int flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string f, uint access, int share, IntPtr sec, int mode, int flags, IntPtr t);
    [DllImport("hid")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid")] static extern int HidP_GetCaps(IntPtr p, out Caps c);

    readonly FileStream read, write;
    public readonly int InLen, OutLen;

    static SafeFileHandle Open(string path, uint access) { return CreateFileW(path, access, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); }

    // Sucht nach "vid_xxxx&pid_xxxx", bei page und outLen über 0 auch nach diesen Merkmalen. null: nicht angeschlossen.
    public static string Find(string id, int page, int outLen)
    {
        var g = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030"); int n;
        if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0) return null;
        var b = new char[n]; if (CM_Get_Device_Interface_ListW(ref g, null, b, n, 0) != 0) return null;
        foreach (var p in new string(b).Split('\0'))
        {
            if (p.IndexOf(id, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (page == 0) return p;
            Caps c; using (var h = Open(p, 0)) if (!h.IsInvalid && Read(h, out c) && c.Page == page && c.Out == outLen) return p;
        }
        return null;
    }

    static bool Read(SafeFileHandle h, out Caps c)
    {
        IntPtr p; c = new Caps(); if (!HidD_GetPreparsedData(h, out p)) return false;
        HidP_GetCaps(p, out c); HidD_FreePreparsedData(p); return true;
    }

    public Hid(string path)
    {
        SafeFileHandle a = Open(path, 0xC0000000); int e = Marshal.GetLastWin32Error(); Caps c;
        if (a.IsInvalid) throw new IOException(e == 32 || e == 5 ? "belegt" : "Das Gerät lässt sich nicht öffnen (Fehler " + e + ").");
        if (!Read(a, out c)) { a.Close(); throw new IOException("Das Gerät antwortet nicht."); }
        InLen = c.In; OutLen = c.Out;
        read = new FileStream(a, FileAccess.ReadWrite, 1, true);
        var w = Open(path, 0xC0000000); if (w.IsInvalid) { read.Close(); throw new IOException("belegt"); }
        write = new FileStream(w, FileAccess.ReadWrite, 1, true);
    }

    public void Send(params byte[] d) { var b = new byte[Math.Max(OutLen, d.Length)]; d.CopyTo(b, 0); write.Write(b, 0, b.Length); write.Flush(); }
    public int Read(byte[] b) { return read.Read(b, 0, b.Length); }

    IAsyncResult open; byte[] into;
    // Wartet höchstens ms auf eine Meldung. Eine offene Leseanfrage bleibt für den nächsten Aufruf bestehen.
    public byte[] Read(int ms)
    {
        if (open == null) { into = new byte[Math.Max(InLen, 64)]; open = read.BeginRead(into, 0, into.Length, null, null); }
        if (!open.AsyncWaitHandle.WaitOne(ms)) return null;
        var r = open; open = null; read.EndRead(r); return into;
    }

    public void Dispose() { try { read.Close(); } catch { } try { write.Close(); } catch { } }
}
