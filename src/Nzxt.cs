using System;
using System.IO;
using System.Threading;

// Lüfter am NZXT RGB & Fan Controller. Protokoll wie in liquidctl (smart_device.py) beschrieben.
// OpenRGB darf das Gerät gleichzeitig für die Farben offen haben.
class Nzxt : IDisposable
{
    public const int Count = 3;
    readonly Hid hid;
    readonly object gate = new object();
    int[] mode = new int[Count], rpm = new int[Count], duty = new int[Count]; DateTime seen = DateTime.MinValue;

    public Nzxt()
    {
        string path = Hid.Find("vid_1e71&pid_2020", 0, 0); if (path == null) throw new IOException("Der NZXT-Controller wurde nicht gefunden.");
        hid = new Hid(path);
        new Thread(Reader) { IsBackground = true, Name = "NZXT" }.Start();
    }

    // Wartet auf den Status. Die Lüftererkennung dauert etwa 5 Sekunden und kommt nur dran, wenn der Controller noch schweigt.
    public void Prepare()
    {
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < (k == 0 ? 15 : 100); i++) { if (Age < 2) return; Thread.Sleep(100); }
            if (k == 0) { hid.Send(0x60, 0x02, 0x01, 0xE8, 1, 0x01, 0xE8, 1); Thread.Sleep(300); hid.Send(0x60, 0x03); } // Status jede halbe Sekunde, dann erkennen
        }
        throw new IOException("Der NZXT-Controller meldet keine Lüfter.");
    }

    public void Dispose() { hid.Dispose(); }

    void Reader()
    {
        var b = new byte[Math.Max(hid.InLen, 64)];
        try
        {
            while (true)
            {
                if (hid.Read(b) <= 0) return;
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
        hid.Send(d);
    }
}
