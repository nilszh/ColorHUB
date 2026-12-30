using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Startet OpenRGB unsichtbar und setzt die Farben.
static class Light
{
    // Nur diese Geräte und die USB-Geräte dieser Marken darf OpenRGB ansprechen. Alles andere aus detectors.txt ist gesperrt,
    // vor allem Grafikkarte und Arbeitsspeicher (der läuft getrennt, siehe Ram.cs).
    static readonly System.Text.RegularExpressions.Regex Brands = new System.Text.RegularExpressions.Regex("^(Razer|Logitech|Corsair|Cherry|SteelSeries|HyperX|Roccat) (?!.*DRAM)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly string[] Allowed = { "ASUS Aura Motherboard", "NZXT RGB & Fan Controller", "NZXT RGB & Fan Controller 2024" };
    public const int Port = 6790;
    static readonly object gate = new object();
    static Dictionary<string, RgbDevice> found = new Dictionary<string, RgbDevice>();
    static string error = ""; static bool ready;
    static volatile bool stop, restart;
    public static volatile bool SessionLocked;
    static Thread thread; static Process proc; static IntPtr job;

    public static void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "Licht" }; thread.Start(); }
    public static void Stop() { stop = true; if (thread != null) thread.Join(4000); Kill(); }
    public static void Rescan() { lock (gate) { ready = false; error = ""; } restart = true; }

    // Fehlt das Gerät, obwohl die Suche fertig ist?
    public static bool Missing(string id) { lock (gate) return ready && !found.ContainsKey(id); }

    static string Id(RgbDevice d) { return d.Name.IndexOf("NZXT", StringComparison.OrdinalIgnoreCase) >= 0 ? "fans" : d.Type == 0 ? "board" : "x-" + System.Text.RegularExpressions.Regex.Replace(d.Name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); }

    public static object State()
    {
        lock (gate)
            return new
            {
                ready, error, keys = Cherry.Found, keysError = Cherry.Error, ram = Ram.State(),
                devices = found.ToDictionary(x => x.Key, x => new { name = x.Value.Name, leds = x.Value.Leds, zones = x.Value.Zones.Select(z => new { name = z.Name, leds = z.Leds, max = z.Max, fix = z.Min == z.Max }) }),
                cam = ready && !found.ContainsKey("fans") && Running("NZXT CAM")
            };
    }

    static bool Running(string name) { var l = Process.GetProcessesByName(name); foreach (var p in l) p.Dispose(); return l.Length > 0; }

    static void Loop()
    {
        while (!stop)
        {
            RgbClient c = null;
            try
            {
                restart = false;
                Launch();
                c = Connect();
                Run(c);
            }
            catch (Exception e)
            {
                Store.Log("Licht: " + e.Message);
                lock (gate) { error = e.Message; ready = false; found = new Dictionary<string, RgbDevice>(); }
            }
            if (c != null) c.Dispose();
            Kill();
            for (int i = 0; i < 30 && !stop && !restart; i++) Thread.Sleep(100);
        }
    }

    static void Launch()
    {
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine", "OpenRGB.exe"), dir = Path.Combine(Store.Dir, "openrgb");
        if (!File.Exists(exe)) throw new Exception("OpenRGB fehlt im Ordner engine.");
        Directory.CreateDirectory(dir);
        // Jedes Mal neu, damit nie ein gesperrtes Gerät frei wird.
        var json = new { Detectors = new { detectors = Names().ToDictionary(n => n, n => Allowed.Contains(n) || Brands.IsMatch(n)) } };
        File.WriteAllText(Path.Combine(dir, "OpenRGB.json"), new JavaScriptSerializer().Serialize(json), new UTF8Encoding(false));
        try { foreach (var f in Directory.GetFiles(Path.Combine(dir, "logs")).OrderByDescending(f => f).Skip(5)) File.Delete(f); } catch { }
        proc = Process.Start(new ProcessStartInfo(exe, "--server --server-host 127.0.0.1 --server-port " + Port + " --noautoconnect --config \"" + dir + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) });
        Tie(proc);
    }

    public static string[] Names()
    {
        using (var s = new StreamReader(typeof(Light).Assembly.GetManifestResourceStream("detectors.txt"), Encoding.UTF8)) return s.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    }

    static RgbClient Connect()
    {
        for (int i = 0; ; i++)
        {
            if (stop) throw new Exception("beendet");
            if (proc.HasExited) throw new Exception("OpenRGB hat sich beendet (Code " + proc.ExitCode + ").");
            try { return new RgbClient(Port); } catch { if (i >= 50) throw; }
            Thread.Sleep(200);
        }
    }

    static void Run(RgbClient c)
    {
        var last = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        Dictionary<string, RgbDevice> devs = null;
        long listed = -99999, sent = 0; int quiet = 0; string sizes = null;
        while (!stop && !restart)
        {
            c.Poll();
            long t = clock.ElapsedMilliseconds;
            // Beim Start meldet OpenRGB die Geräte nach und nach. Danach reicht seltenes Nachsehen.
            string z = string.Join(";", Store.Now.sizes.Select(x => x.Key + x.Value)); if (z != sizes) { sizes = z; listed = -99999; }
            if (c.ListChanged || devs == null || t - listed > (quiet < 6 ? 500 : 10000))
            {
                listed = t; quiet++;
                var l = Get(c);
                if (Resize(c, l)) l = Get(c);
                if (devs == null || Key(l) != Key(devs)) { last.Clear(); foreach (var d in l.Values) c.Direct(d.Index); }
                devs = l;
                lock (gate) { found = l; error = ""; ready = ready || quiet >= 5; }
            }
            var s = Store.Now; bool dark = !s.on || s.locked && SessionLocked, moving = false;
            // Alle 3 Sekunden noch einmal, falls ein anderes Lichtprogramm dazwischenfunkt.
            bool again = t - sent > 3000; if (again) sent = t;
            foreach (var d in devs)
            {
                Look k; if (!s.profs[s.prof].d.TryGetValue(d.Key, out k)) k = s.profs[s.prof].d["board"];
                int rgb = dark ? 0 : Mix(k, t);
                moving |= !dark && k.fx != "fest";
                int was; if (!again && last.TryGetValue(d.Key, out was) && was == rgb) continue;
                last[d.Key] = rgb;
                if (d.Value.Leds > 0) c.Paint(d.Value, rgb);
            }
            Thread.Sleep(moving ? 50 : 60);
        }
    }

    static Dictionary<string, RgbDevice> Get(RgbClient c)
    {
        var l = new Dictionary<string, RgbDevice>();
        foreach (var d in c.List()) { string id = Id(d); if (id.Length > 56) id = id.Substring(0, 56); string n = id; for (int i = 2; l.ContainsKey(n); i++) n = id + "-" + i; l[n] = d; }
        return l;
    }

    static string Key(Dictionary<string, RgbDevice> l) { return string.Join(";", l.Select(x => x.Key + x.Value.Index + ":" + x.Value.Leds)); }

    // Wie viele LEDs an einem Anschluss hängen, kann das Mainboard nicht erkennen. Das trägt der Nutzer ein.
    static bool Resize(RgbClient c, Dictionary<string, RgbDevice> l)
    {
        bool any = false;
        foreach (var d in l)
            for (int i = 0; i < d.Value.Zones.Count; i++)
            {
                var z = d.Value.Zones[i]; int n;
                if (z.Min == z.Max || !Store.Now.sizes.TryGetValue(d.Key + "/" + z.Name, out n)) continue;
                n = Math.Max(z.Min, Math.Min(z.Max, n));
                if (n == z.Leds) continue;
                c.Resize(d.Value.Index, i, n); any = true;
            }
        return any;
    }

    public static int Mix(Look k, long ms)
    {
        int v = Convert.ToInt32(k.c.Substring(1), 16);
        double r = v >> 16, g = v >> 8 & 255, b = v & 255, f = k.br / 100.0;
        if (k.fx == "atmen") f *= .2 + .8 * (.5 + .5 * Math.Cos(ms / 3200.0 * 2 * Math.PI));
        if (k.fx == "verlauf")
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), h = 0;
            if (max > min) h = max == r ? (g - b) / (max - min) : max == g ? 2 + (b - r) / (max - min) : 4 + (r - g) / (max - min);
            h = (h + 6 + ms / 7000.0 * 6) % 6; // volle Farben, damit auch Weiß durch den Farbkreis läuft
            double x = 255 * (1 - Math.Abs(h % 2 - 1)); int p = (int)h;
            r = p == 0 || p == 5 ? 255 : p == 1 || p == 4 ? x : 0; g = p == 1 || p == 2 ? 255 : p == 0 || p == 3 ? x : 0; b = p == 3 || p == 4 ? 255 : p == 2 || p == 5 ? x : 0;
        }
        return (int)Math.Round(r * f) << 16 | (int)Math.Round(g * f) << 8 | (int)Math.Round(b * f);
    }

    static void Kill()
    {
        if (proc == null) return;
        try { if (!proc.HasExited) { proc.Kill(); proc.WaitForExit(3000); } } catch { }
        proc.Dispose(); proc = null;
    }

    // OpenRGB endet immer zusammen mit ColorHUB, auch nach einem Absturz.
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
    [DllImport("kernel32")] static extern bool SetInformationJobObject(IntPtr j, int c, byte[] d, int n);
    [DllImport("kernel32")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
    public static void Tie(Process p)
    {
        if (job == IntPtr.Zero)
        {
            job = CreateJobObject(IntPtr.Zero, null);
            var d = new byte[144]; BitConverter.GetBytes(0x2000).CopyTo(d, 16); // KILL_ON_JOB_CLOSE
            if (!SetInformationJobObject(job, 9, d, d.Length)) Store.Log("Job: Einrichten fehlgeschlagen");
        }
        if (!AssignProcessToJobObject(job, p.Handle)) Store.Log("Job: Zuordnen fehlgeschlagen");
    }
}
