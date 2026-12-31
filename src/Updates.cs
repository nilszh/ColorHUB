using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

// Sucht im neuesten GitHub-Release nach einer neuen Version, wie bei AirDeck. Geladen und installiert wird nur nach einem Ja im Fenster.
static class Updates
{
    // version.json: { "version": "0.8.0", "sha256": "…", "notes": ["…"] } hängt am Release, siehe release.ps1.
    class Info { public string version = "", sha256 = "", date = ""; public string[] notes = { }; }

    const string Home = "https://github.com/nilszh/ColorHUB/", List = "https://api.github.com/repos/nilszh/ColorHUB/releases?per_page=100", Setup = "ColorHUB-Setup.exe", Prefix = "ColorHUB-Update-";
    const int MaxBytes = 80 * 1024 * 1024;
    static string feed = Home + "releases/latest/download/";
    static readonly object gate = new object();
    static string state = "";  // "" = Ruhe, search, load, check, start
    static string tell = "";   // Meldung, die das Fenster noch zeigen soll: found, none, error
    static string error = "", later = ""; // "Später" gilt bis zum nächsten Start
    static bool loud;          // Der Nutzer hat selbst gesucht und bekommt immer eine Antwort
    static int percent;
    static Info newest; static List<Info> older = new List<Info>();

    public static void Init(string[] args)
    {
        // Nur im Testbetrieb darf die Quelle eine andere sein.
        if (Paths.Test != "") feed = args.Where(a => a.StartsWith("--feed=")).Select(a => a.Substring(7)).FirstOrDefault() ?? "";
        try { foreach (var d in Directory.GetDirectories(Path.GetTempPath(), Prefix + "*")) if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddHours(-1)) Directory.Delete(d, true); } catch { }
    }

    static bool Newer(Info i) { return i != null && new Version(i.version) > new Version(Paths.Version); }

    public static object State()
    {
        lock (gate) return new { state, tell, error, percent, fresh = Newer(newest), version = newest == null ? "" : newest.version, notes = newest == null ? new string[0] : newest.notes };
    }

    // Das Fenster hat die Meldung gezeigt.
    public static void Seen() { lock (gate) { if (tell == "found") later = newest.version; tell = ""; } }

    static byte[] Load(string address, int max, bool show)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var q = WebRequest.Create(address); q.Timeout = 15000;
        var h = q as HttpWebRequest; if (h != null) { h.UserAgent = "ColorHUB"; h.ReadWriteTimeout = 15000; }
        using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream())
        {
            var b = new byte[65536]; int n;
            while ((n = s.Read(b, 0, b.Length)) > 0)
            {
                m.Write(b, 0, n); if (m.Length > max) throw new Exception("Die Datei ist zu groß.");
                if (show && r.ContentLength > 0) lock (gate) percent = (int)(m.Length * 100 / r.ContentLength);
            }
            return m.ToArray();
        }
    }

    public static void Search(bool manual)
    {
        lock (gate)
        {
            if (feed == "") { if (manual) { error = "Im Testbetrieb ist die Update-Suche aus."; tell = "error"; } return; }
            if (state != "" && state != "search") return;
            if (manual) loud = true;
            if (state == "search") return;
            state = "search";
        }
        ThreadPool.QueueUserWorkItem(delegate
        {
            Info found = null;
            try
            {
                found = new JavaScriptSerializer().Deserialize<Info>(Encoding.UTF8.GetString(Load(feed + "version.json", 65536, false)));
                found.version = new Version(found.version).ToString(3);
                found.notes = (found.notes ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)).Take(8).Select(x => x.Length > 160 ? x.Substring(0, 160) + "…" : x).ToArray();
            }
            catch (Exception e) { found = null; Store.Log("Update-Suche: " + e.Message); }
            lock (gate)
            {
                if (found != null) newest = found;
                if (found == null) { if (loud) { error = "Die Suche nach Updates hat nicht geklappt. Prüf deine Internetverbindung und versuch es später noch einmal."; tell = "error"; } }
                else if (Newer(found)) { if (loud || later != found.version) tell = "found"; }
                else if (loud) tell = "none";
                loud = false; state = "";
            }
        });
    }

    // Ältere Versionen von GitHub. Ohne Prüfsumme lässt sich eine Version nicht sicher laden und fehlt deshalb.
    // Vor 0.8.0 konnte das Setup noch nicht aus dem Programm heraus wechseln.
    public static object Older()
    {
        var l = new List<Info>();
        if (feed != "") try
        {
            var all = (object[])new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(Encoding.UTF8.GetString(Load(feed.StartsWith(Home) ? List : feed + "releases.json", 8 << 20, false)));
            foreach (Dictionary<string, object> r in all)
            {
                var tag = Regex.Match("" + r["tag_name"], @"\Av(\d{1,4}\.\d{1,4}\.\d{1,4})\z"); if (!tag.Success || (bool)r["draft"] || (bool)r["prerelease"]) continue;
                var v = new Version(tag.Groups[1].Value); if (v >= new Version(Paths.Version) || v < new Version(0, 8, 0)) continue;
                foreach (Dictionary<string, object> x in (object[])r["assets"])
                {
                    object digest; x.TryGetValue("digest", out digest); var sha = Regex.Match("" + digest, @"\Asha256:([0-9a-fA-F]{64})\z");
                    if ("" + x["name"] != Setup || !sha.Success) continue;
                    DateTime t; l.Add(new Info { version = v.ToString(), sha256 = sha.Groups[1].Value, date = DateTime.TryParse("" + r["published_at"], out t) ? t.ToString("dd-MM-yyyy") : "" }); break;
                }
            }
        }
        catch (Exception e) { Store.Log("Ältere Versionen: " + e.Message); throw new Exception("Die Liste der Versionen ließ sich nicht laden. Prüf deine Internetverbindung und versuch es später noch einmal."); }
        l = l.OrderByDescending(i => new Version(i.version)).ToList();
        lock (gate) older = l;
        return new { versions = l.Select(i => new { i.version, i.date }).ToList() };
    }

    // Installiert nur Versionen, die vorher gefunden und im Fenster gezeigt wurden.
    public static void Install(string version)
    {
        string address, sha;
        lock (gate)
        {
            if (state != "") throw new Exception("Das läuft gerade schon.");
            var i = Newer(newest) && newest.version == version ? newest : older.Find(x => x.version == version);
            if (i == null) throw new Exception("Diese Version gibt es nicht.");
            // Das Setup kommt über die genaue Version: "latest" zeigt bei GitHub kurz nach einem Release teils noch auf die alte.
            address = (feed.StartsWith(Home) ? Home + "releases/download/v" + version + "/" : i == newest ? feed : feed + "v" + version + "/") + Setup; sha = i.sha256;
            state = "load"; percent = 0; tell = "";
        }
        ThreadPool.QueueUserWorkItem(delegate { Fetch(address, sha); });
    }

    static void Fetch(string address, string sha)
    {
        string wrong = "";
        try
        {
            var b = Load(address, MaxBytes, true); string have;
            lock (gate) state = "check";
            using (var h = SHA256.Create()) have = BitConverter.ToString(h.ComputeHash(b)).Replace("-", "");
            if (!have.Equals(sha, StringComparison.OrdinalIgnoreCase)) wrong = "Das Update wird gerade erst veröffentlicht oder ist unvollständig. Versuch es in ein paar Minuten noch einmal.";
            else
            {
                string dir = Path.Combine(Path.GetTempPath(), Prefix + Guid.NewGuid().ToString("N")), exe = Path.Combine(dir, Setup);
                Directory.CreateDirectory(dir); File.WriteAllBytes(exe, b);
                lock (gate) state = "start";
                // Das Setup beendet dieses Programm und startet danach die neue Version.
                using (Process.Start(new ProcessStartInfo(exe, "--update" + Paths.TestArg) { UseShellExecute = false, WorkingDirectory = dir })) { }
                Thread.Sleep(60000); // Lebt ColorHUB danach noch, hat das Setup selbst Bescheid gegeben.
            }
        }
        catch (Exception e) { wrong = "Das Update ließ sich nicht laden. Versuch es später noch einmal."; Store.Log("Update: " + e.Message); }
        lock (gate) { state = ""; if (wrong != "") { error = wrong; tell = "error"; Store.Log("Update: " + wrong); } }
    }
}
