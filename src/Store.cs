using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Look { public string c = "#FFFFFF"; public int br = 80; public string fx = "fest"; }
class Profile { public string t = "Profil"; public Dictionary<string, Look> d = new Dictionary<string, Look>(); }
class FanSet { public bool on = true; public string preset = "mittel"; }
class PumpSet { public bool on = false; } // aus, bis der Nutzer sie einschaltet
class Settings
{
    public int prof; public bool on = true, all, locked;
    public List<string> asked = new List<string>(); // Programme, nach denen nicht mehr gefragt wird
    public FanSet fan = new FanSet();
    public PumpSet pump = new PumpSet();
    public List<Profile> profs = new List<Profile>();
    public Dictionary<string, int> sizes = new Dictionary<string, int>(); // Zahl der LEDs je Anschluss, "board/Name"
}

// Einstellungen und Protokoll im Datenordner.
static class Store
{
    public static readonly string[] Ids = { "board", "fans", "keys", "ram" };
    public static string Dir;
    static readonly object gate = new object();
    static Settings now;
    public static Settings Now { get { lock (gate) return now; } }
    static string File_ { get { return Path.Combine(Dir, "config.json"); } }

    public static void Load()
    {
        Directory.CreateDirectory(Dir);
        Settings s = null;
        try { if (File.Exists(File_)) s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(File_, Encoding.UTF8)); }
        catch (Exception e)
        {
            Log("Einstellungen sind nicht lesbar: " + e.Message);
            try { File.Copy(File_, File_ + ".defekt", true); } catch { }
        }
        if (s == null || s.profs == null || s.profs.Count == 0)
            s = new Settings { profs = { Make("Alltag", "#2F6BFF", "#00D5E0", 80, "fest"), Make("Gaming", "#FF2D2D", "#8A4DFF", 100, "atmen"), Make("Nacht", "#FFB000", "#FFB000", 30, "fest") } };
        lock (gate) now = Clean(s);
    }

    static Profile Make(string t, string a, string b, int br, string fx)
    {
        return new Profile { t = t, d = { { "board", new Look { c = a, br = br, fx = fx } }, { "fans", new Look { c = b, br = br, fx = fx } } } };
    }

    // Nimmt nur gültige Werte an, egal was die Oberfläche oder eine von Hand geänderte Datei liefert.
    static Settings Clean(Settings s)
    {
        s.profs = (s.profs ?? new List<Profile>()).Where(p => p != null).Take(20).ToList();
        if (s.profs.Count == 0) throw new Exception("Mindestens ein Profil muss bleiben.");
        foreach (var p in s.profs)
        {
            p.t = (p.t ?? "").Trim(); if (p.t == "") p.t = "Profil"; if (p.t.Length > 24) p.t = p.t.Substring(0, 24);
            var d = new Dictionary<string, Look>();
            // Weitere Geräte aus OpenRGB heißen "x-name". Neue Geräte bekommen zuerst die Farbe des Mainboards.
            var ids = Ids.Concat((p.d ?? d).Keys.Where(k => Regex.IsMatch(k, "^x-[a-z0-9-]{1,60}$")).Take(40)).ToList();
            foreach (var id in ids)
            {
                Look l; if (p.d == null || !p.d.TryGetValue(id, out l) || l == null) l = d.ContainsKey("board") ? new Look { c = d["board"].c, br = d["board"].br, fx = d["board"].fx } : new Look();
                if (!Regex.IsMatch(l.c ?? "", "^#[0-9a-fA-F]{6}$")) l.c = "#FFFFFF";
                l.br = Math.Max(0, Math.Min(100, l.br));
                if (l.fx != "atmen" && l.fx != "verlauf") l.fx = "fest";
                d[id] = l;
            }
            p.d = d;
        }
        s.asked = (s.asked ?? new List<string>()).Where(x => x != null && x.Length < 40).Distinct().Take(40).ToList();
        if (s.fan == null) s.fan = new FanSet();
        if (s.pump == null) s.pump = new PumpSet();
        if (s.fan.preset != "leise" && s.fan.preset != "kuehl") s.fan.preset = "mittel";
        s.prof = Math.Max(0, Math.Min(s.profs.Count - 1, s.prof));
        s.sizes = (s.sizes ?? new Dictionary<string, int>()).Take(64).ToDictionary(x => x.Key, x => Math.Max(0, Math.Min(1000, x.Value)));
        return s;
    }

    public static void Save(Settings s)
    {
        s = Clean(s);
        lock (gate)
        {
            string f = File_, t = f + ".neu";
            File.WriteAllText(t, new JavaScriptSerializer().Serialize(s), new UTF8Encoding(false));
            if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f);
            now = s;
        }
    }

    public static void Log(string t)
    {
        try
        {
            lock (gate)
            {
                string f = Path.Combine(Dir, "colorhub.log");
                if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss") + " " + t + "\r\n");
            }
        }
        catch { }
    }
}
