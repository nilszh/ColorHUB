using System;
using System.IO;
using System.Threading;

// Cherry MX 3.1. Sie fehlt in OpenRGB, spricht aber dasselbe Protokoll wie dessen CherryKeyboardController.
// Die Leisten links und rechts sind ein eigener Bereich mit denselben Werten, sie leuchten immer wie die Tasten.
// Die Effekte rechnet die Tastatur selbst. Gesendet wird nur bei Änderungen, weil sie die Einstellung vermutlich speichert.
static class Cherry
{
    static readonly object gate = new object();
    static bool found; static string error = "";
    static volatile bool stop; static Thread thread;

    public static void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "Cherry" }; thread.Start(); }
    public static void Stop() { stop = true; if (thread != null) thread.Join(3000); }
    public static bool Found { get { lock (gate) return found; } }
    public static string Error { get { lock (gate) return error; } }

    static void Loop()
    {
        string path = null, sent = "", want = ""; int looked = -99999, since = 0, tries = 0;
        while (!stop)
        {
            int t = Environment.TickCount;
            try
            {
                if (t - looked > 5000)
                {
                    looked = t; string p = Hid.Find("vid_046a&pid_01d7", 0xFF1C, 64);
                    if (p != path) { path = p; sent = ""; tries = 0; }
                    lock (gate) found = p != null;
                }
                var s = Store.Now; Look k = s.profs[s.prof].d["keys"];
                byte[] d = Data(k, !s.on || s.locked && Light.SessionLocked); string key = BitConverter.ToString(d);
                if (key != want) { want = key; since = t; tries = 0; }
                // Erst senden, wenn der Regler kurz stillsteht. Nach drei Fehlern auf die nächste Änderung warten.
                if (path != null && key != sent && t - since > 400 && tries < 3)
                {
                    tries++;
                    using (var h = new Hid(path)) Send(h, d);
                    sent = key; lock (gate) error = "";
                }
            }
            catch (Exception e) { lock (gate) error = "Die Tastatur nimmt die Farbe nicht an: " + e.Message; Store.Log("Cherry: " + e.Message); Thread.Sleep(1000); }
            Thread.Sleep(100);
        }
    }

    static byte[] Data(Look k, bool dark)
    {
        int c = Convert.ToInt32(k.c.Substring(1), 16), br = dark || k.br == 0 ? 0 : Math.Max(1, (int)Math.Round(k.br / 25.0));
        byte mode = (byte)(k.fx == "atmen" ? 2 : k.fx == "verlauf" ? 1 : 3);
        return new byte[] { 0, mode, (byte)br, 2, 0, 0, (byte)(c >> 16), (byte)(c >> 8), (byte)c };
    }

    static void Send(Hid h, byte[] d)
    {
        Write(h, 0, d);
        var side = new byte[8]; Array.Copy(d, 1, side, 0, 8); // ohne die Profilnummer am Anfang
        Write(h, 0x28, side);
    }

    static void Write(Hid h, byte at, byte[] d)
    {
        var b = new byte[64];
        b[0] = 4; b[3] = 6; b[4] = (byte)d.Length; b[5] = at; b[7] = 0x55; d.CopyTo(b, 8);
        int sum = 0; for (int i = 3; i < b.Length; i++) sum += (sbyte)b[i]; // mit Vorzeichen, wie in OpenRGB
        b[1] = (byte)sum; b[2] = (byte)(sum >> 8);
        h.Send(b);
        var r = h.Read(1000); if (r == null) throw new IOException("keine Antwort");
        Store.Log("Cherry: Antwort " + BitConverter.ToString(r, 0, 12));
    }
}
