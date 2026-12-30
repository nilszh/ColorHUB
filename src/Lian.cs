using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Pumpe der Lian Li HydroShift II LCD-S (1CBE:A034, WinUSB). Protokoll wie in lian-li-linux (MIT) beschrieben.
// Gesendet werden nur Version, Messwerte und Pumpentempo. Licht und Display fehlen mit Absicht: Das Setzen der Ringfarbe kann
// dieses Modell aufhängen (lian-li-linux #267). Beim ersten Anzeichen eines Hängers sendet ColorHUB nichts mehr.
// Kommen etwa 10 Sekunden keine Vorgaben, regelt die Kühlung selbst. Deshalb braucht es hier keinen Wächter für Abstürze.
static class Lian
{
    public const int Min = 1800, Max = 3200, NoTemp = 2800;
    const int Gap = 5000, ReadAfter = 2500, Settle = 30000;
    static readonly object gate = new object();
    static string state = "aus", text = ""; static int rpm, target;
    static volatile bool stop; static Thread thread;

    public static void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "Pumpe" }; thread.Start(); }
    public static void Stop() { stop = true; if (thread != null) thread.Join(6000); }
    public static object State() { lock (gate) return new { state, text, rpm, target }; }

    static void Say(string s, string t)
    {
        lock (gate) { if (s == state && t == text) return; state = s; text = t; if (s != "ok" && s != "alarm") rpm = target = 0; }
        if (s == "alarm") Program.Warn("Die Pumpe dreht zu langsam oder steht. Speichere deine Arbeit und fahr den PC herunter.");
        if (s == "haengt") Program.Warn("Die Kühlung antwortet nicht. Öffne ColorHUB, dort steht unter „Kühlung“, was zu tun ist.");
        Store.Log("Pumpe: " + s + (t == "" ? "" : ", " + t));
    }

    // Die Pumpe kühlt den Prozessor. Seine Temperatur ist ohne Weiteres nicht lesbar, deshalb zählt seine Last und dazu die Grafikkarte.
    public static int Want(string preset, int? gpu, double load)
    {
        int cpu = (int)(Min + Math.Max(0, Math.Min(1, (load - 15) / 55)) * 1200);
        return Math.Max(cpu, gpu == null ? NoTemp : Min + (Fans.Curve(preset, gpu.Value) - 30) * (Max - Min) / 70);
    }

    static bool On { get { return !stop && Store.Now.pump.on; } }
    static bool Rest(int ms) { for (; ms > 0 && On; ms -= 100) Thread.Sleep(100); return On; }

    static bool Vendor()
    {
        if (Program.Test) return LianSim.Mode == "lconnect";
        bool any = false; foreach (var p in Process.GetProcesses()) using (p) any |= p.ProcessName.StartsWith("L-Connect", StringComparison.OrdinalIgnoreCase); return any;
    }

    static void Loop()
    {
        bool blocked = true; // auch beim Start warten, L-Connect kann gerade erst beendet worden sein
        while (!stop)
        {
            try
            {
                if (!Store.Now.pump.on) { Say("aus", ""); blocked = true; }
                else if (Vendor()) { Say("lconnect", ""); blocked = true; }
                else if (blocked) { Say("warten", ""); blocked = false; Rest(Program.Test ? 1500 : Settle); continue; } // das Display soll sein Video erst leeren
                else using (var u = Program.Test ? (ILian)new LianSim() : new LianUsb()) Run(u);
            }
            catch (LianStuck e)
            {
                Say("haengt", ""); Store.Log("Pumpe: " + e.Message);
                while (On) Thread.Sleep(200); // erst nach Aus- und Einschalten wieder senden
            }
            catch (Exception e) { Say("fehler", e.Message); blocked = true; }
            for (int i = 0; i < 20 && !stop; i++) Thread.Sleep(100);
        }
    }

    static void Run(ILian u)
    {
        var v = Ask(u, LianPacket.Version, null);
        string fw = Encoding.ASCII.GetString(v, 8, 32).Split('\0')[0]; Store.Log("Pumpe: Firmware " + fw);
        // Das Pumpentempo hängt vom Modell ab. Bei einem unbekannten lieber gar nichts senden.
        if (!fw.StartsWith("lianlih2s_")) throw new Exception("Diese Firmware kennt ColorHUB nicht: " + fw);
        var clock = Stopwatch.StartNew(); var cpu = new CpuLoad(); int now = 0, slow = 0; long lower = 0, last = 0;
        while (On)
        {
            if (Vendor()) return;
            long t = clock.ElapsedMilliseconds; if (last > 0 && t - last > 20000) throw new Exception("Der PC war im Ruhezustand, die Verbindung wird neu aufgebaut."); last = t;
            int want = slow >= 3 ? Max : Want(Store.Now.fan.preset, Nvml.Temp(), cpu.Average);
            if (want >= now) { now = want; lower = t; } else if (t - lower > 10000) now = Math.Max(want, now - 100);
            Ask(u, LianPacket.Pump, LianPacket.PumpData(now));
            for (int ms = 0; ms < ReadAfter && On; ms += 500) { Thread.Sleep(500); cpu.Sample(); } if (!On) return;
            var r = Ask(u, LianPacket.Values, null); int n = r[20] << 8 | r[21];
            slow = n < 1000 ? slow + 1 : 0;
            lock (gate) { rpm = n; target = now; }
            if (slow >= 3) Say("alarm", ""); else Say("ok", "");
            for (int ms = ReadAfter; ms < Gap && On; ms += 500) { Thread.Sleep(500); cpu.Sample(); }
        }
    }

    static byte[] Ask(ILian u, byte cmd, byte[] data)
    {
        var r = u.Ask(LianPacket.Make(cmd, data));
        if (r == null || r.Length < 40 || r[0] != cmd) throw new LianStuck("Auf Befehl " + cmd.ToString("X2") + " kam " + (r == null ? "keine Antwort" : "eine unerwartete Antwort " + BitConverter.ToString(r, 0, Math.Min(r.Length, 12))));
        return r;
    }
}

class LianStuck : Exception { public LianStuck(string m) : base(m) { } }
interface ILian : IDisposable { byte[] Ask(byte[] packet); } // null: keine Antwort

static class LianPacket
{
    public const byte Version = 0x0A, Values = 0xFA, Pump = 0xFB;
    static readonly byte[] Key = Encoding.ASCII.GetBytes("slv3tuzx");

    public static byte[] Make(byte cmd, byte[] data)
    {
        if (cmd != Version && cmd != Values && cmd != Pump) throw new ArgumentException("Befehl nicht erlaubt");
        var p = new byte[500]; p[0] = cmd; p[2] = 0x1A; p[3] = 0x6D;
        BitConverter.GetBytes((uint)(DateTime.Now - DateTime.Today.AddDays(-1)).TotalMilliseconds).CopyTo(p, 4);
        if (data != null) data.CopyTo(p, 8);
        var o = new byte[512];
        using (var d = DES.Create()) using (var e = d.CreateEncryptor(Key, Key)) e.TransformFinalBlock(p, 0, p.Length).CopyTo(o, 0); // CBC, PKCS7: 504 Byte
        o[510] = 0xA1; o[511] = 0x1A; return o;
    }

    public static byte[] Open(byte[] packet) { using (var d = DES.Create()) using (var e = d.CreateDecryptor(Key, Key)) return e.TransformFinalBlock(packet, 0, 504); }

    // Steuerwert der LCD-S: kleiner heißt schneller
    public static int Value(int rpm)
    {
        double r = Math.Max(Lian.Min, Math.Min(Lian.Max, rpm));
        return (int)Math.Round(r <= 2600 ? 1400 - (r - 1800) : r <= 2800 ? 580 - (r - 2600) * 1.11 : r <= 3000 ? 330 - (r - 2800) * 1.2 : 90 - (r - 3000) * .45);
    }

    public static byte[] PumpData(int rpm)
    {
        var c = new byte[16]; int v = Value(rpm);
        c[0] = 0xFF; c[1] = 0x0F; c[2] = 0xA2; c[4] = (byte)(v >> 8); c[5] = (byte)v;
        c[6] = c[7] = c[8] = 178; // Lüfter direkt an der Kühlung, falls dort welche hängen: feste 70 %
        int s = Crc(c, 12); c[12] = (byte)(s >> 8); c[13] = (byte)s; return c;
    }

    public static int Crc(byte[] b, int n)
    {
        int c = 0;
        for (int i = 0; i < n; i++) { c ^= b[i] << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? (c << 1 ^ 0x1021) & 0xFFFF : c << 1 & 0xFFFF; }
        return c;
    }
}

class LianUsb : ILian
{
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, int flags);
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, int flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string f, uint a, int s, IntPtr x, int m, int g, IntPtr t);
    [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_Initialize(SafeFileHandle f, out IntPtr h);
    [DllImport("winusb")] static extern bool WinUsb_Free(IntPtr h);
    [DllImport("winusb")] static extern bool WinUsb_AbortPipe(IntPtr h, byte p);
    [DllImport("winusb")] static extern bool WinUsb_SetPipePolicy(IntPtr h, byte p, uint policy, uint len, ref uint v);
    [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_WritePipe(IntPtr h, byte p, byte[] b, uint n, out uint done, IntPtr o);
    [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr h, byte p, byte[] b, uint n, out uint done, IntPtr o);

    readonly SafeFileHandle file; readonly IntPtr usb; readonly Thread reader; volatile bool closing;
    readonly BlockingCollection<byte[]> replies = new BlockingCollection<byte[]>();

    public LianUsb()
    {
        var g = new Guid("88BAE032-5A81-49F0-BC3D-A4FF138216D6"); int n; CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0);
        var b = new char[Math.Max(n, 1)]; CM_Get_Device_Interface_ListW(ref g, null, b, n, 0);
        string path = new string(b).Split('\0').FirstOrDefault(x => x.IndexOf("vid_1cbe&pid_a034", StringComparison.OrdinalIgnoreCase) >= 0);
        if (path == null) throw new IOException("Die Kühlung wurde nicht gefunden.");
        file = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000080, IntPtr.Zero);
        if (file.IsInvalid) { int e = Marshal.GetLastWin32Error(); file.Dispose(); throw new IOException(e == 5 || e == 32 ? "Ein anderes Programm hält die Kühlung fest." : "Die Kühlung lässt sich nicht öffnen (Fehler " + e + ")."); }
        if (!WinUsb_Initialize(file, out usb)) { int e = Marshal.GetLastWin32Error(); file.Dispose(); throw new IOException("Die Kühlung lässt sich nicht öffnen (Fehler " + e + ")."); }
        uint wait = 5000, none = 0; WinUsb_SetPipePolicy(usb, 0x01, 3, 4, ref wait); WinUsb_SetPipePolicy(usb, 0x81, 3, 4, ref none);
        // Es steht immer genau eine Leseanfrage an. Ungelesene oder abgebrochene Antworten bringen die Firmware durcheinander.
        reader = new Thread(Read) { IsBackground = true, Name = "Pumpe lesen" }; reader.Start();
        Thread.Sleep(300);
    }

    void Read()
    {
        var b = new byte[512]; uint n;
        while (!closing) if (WinUsb_ReadPipe(usb, 0x81, b, 512, out n, IntPtr.Zero)) { if (n > 0) replies.Add(b.Take((int)n).ToArray()); } else Thread.Sleep(50);
    }

    public byte[] Ask(byte[] packet)
    {
        byte[] r; while (replies.TryTake(out r)) { }
        uint n;
        if (!WinUsb_WritePipe(usb, 0x01, packet, (uint)packet.Length, out n, IntPtr.Zero))
        {
            int e = Marshal.GetLastWin32Error(); if (e == 121) throw new LianStuck("Die Kühlung nimmt keine Befehle mehr an.");
            throw new IOException("Die Verbindung zur Kühlung ist abgebrochen (Fehler " + e + ").");
        }
        return replies.TryTake(out r, 2000) ? r : null;
    }

    public void Dispose() { closing = true; WinUsb_AbortPipe(usb, 0x81); reader.Join(2000); WinUsb_Free(usb); file.Dispose(); }
}

// Ersatz für die echte Kühlung. Im Testbetrieb (--test) wird immer er benutzt, dann geht nichts an das Gerät.
// Das Verhalten steht in pumpe.txt im Testordner: leer, "lconnect", "stumm" oder "steht".
class LianSim : ILian
{
    int rpm = 1700; int sent = -99999;
    public static string Mode { get { try { return File.ReadAllText(Path.Combine(Store.Dir, "pumpe.txt")).Trim(); } catch { return ""; } } }

    public byte[] Ask(byte[] packet)
    {
        var p = LianPacket.Open(packet); var r = new byte[512]; r[0] = p[0]; r[1] = 0xC8;
        if (packet.Length != 512 || packet[510] != 0xA1 || packet[511] != 0x1A || p.Length != 500) throw new Exception("Testgerät: falsches Paket");
        if (Mode == "stumm") return null;
        if (p[0] == LianPacket.Version) Encoding.ASCII.GetBytes("lianlih2s_test").CopyTo(r, 8);
        if (p[0] == LianPacket.Pump)
        {
            var d = p.Skip(8).Take(16).ToArray(); int v = d[4] << 8 | d[5], now = Environment.TickCount;
            if (LianPacket.Crc(d, 12) != (d[12] << 8 | d[13]) || v > 1400) throw new Exception("Testgerät: falsche Pumpendaten");
            if (now - sent < 3600) throw new Exception("Testgerät: Befehle zu dicht hintereinander"); sent = now;
            for (rpm = Lian.Min; rpm < Lian.Max && LianPacket.Value(rpm) > v; ) rpm++;
            Store.Log("Testgerät: Pumpe " + rpm);
        }
        if (Mode == "steht") rpm = 0;
        if (p[0] == LianPacket.Values) { r[20] = (byte)(rpm >> 8); r[21] = (byte)rpm; }
        return r;
    }
    public void Dispose() { }
}
