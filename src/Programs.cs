using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

// Andere Programme, die dieselben Geräte steuern: erkennen, beenden, Autostart aus- und wieder einschalten.
class Prog
{
    public string Id, Name, Job;
    public bool Ok; // ColorHUB übernimmt die Aufgabe ganz, deshalb vorausgewählt
    public string[] Procs = { }, Run = { }, Services = { }, Tasks = { };
}

static class Programs
{
    static readonly List<Prog> All = new List<Prog> {
        new Prog { Id = "nzxt", Name = "NZXT CAM", Ok = true, Job = "Licht und Lüfter am NZXT-Controller. Das übernimmt ColorHUB.", Procs = new[] { "NZXT CAM" }, Run = new[] { "NZXT.CAM" }, Services = new[] { "CAMService" } },
        new Prog { Id = "lconnect", Name = "L-Connect 3", Job = "Am besten laufen lassen: Es steuert Pumpe, Licht und Display der Lian-Li-Kühlung. Das übernimmt ColorHUB nicht.", Procs = new[] { "L-Connect 3" }, Services = new[] { "LConnectServiceWatcher", "LConnectService" }, Tasks = new[] { @"\LianLi\L-Connect 3" } },
        new Prog { Id = "armoury", Name = "Armoury Crate und AURA", Job = "Licht an Mainboard und Arbeitsspeicher, Leistungsprofile und Updates. Das kann ColorHUB nur zum Teil.", Procs = new[] { "ArmouryCrate", "ArmouryCrate.UserSessionHelper", "ArmourySocketServer", "ArmourySwAgent" }, Services = new[] { "ArmouryCrateService", "LightingService", "Aura Wallpaper Service" }, Tasks = new[] { @"\ASUS\ArmourySocketServer" } },
        new Prog { Id = "corsair", Name = "Corsair iCUE und Gerätedienst", Job = "Licht am Corsair-Arbeitsspeicher. Das übernimmt ColorHUB, sobald der Arbeitsspeicher eingerichtet ist.", Procs = new[] { "iCUE" }, Run = new[] { "Corsair iCUE5 Software" }, Services = new[] { "CorsairService", "CorsairDeviceControlService" } },
        new Prog { Id = "logitech", Name = "Logitech G HUB", Job = "Tasten und Empfindlichkeit der Maus, Klang des Headsets. Das kann ColorHUB nicht.", Procs = new[] { "lghub", "lghub_agent", "lghub_system_tray" }, Run = new[] { "LGHUB" }, Services = new[] { "LGHUBUpdaterService" } },
        new Prog { Id = "cherry", Name = "CHERRY Utility", Job = "Tastenbelegung und Licht der Tastatur. ColorHUB übernimmt nur das Licht.", Procs = new[] { "CHERRY Utility", "CherryUtility" }, Run = new[] { "CHERRY Utility" } },
        new Prog { Id = "razer", Name = "Razer Synapse", Job = "Tasten, Empfindlichkeit und Licht. ColorHUB übernimmt nur das Licht.", Procs = new[] { "Razer Synapse 3", "Razer Synapse Service Process", "RazerAppEngine", "Razer Central" }, Run = new[] { "Synapse3", "RazerAppEngine" }, Services = new[] { "Razer Synapse Service", "RzActionSvc" } },
        new Prog { Id = "steelseries", Name = "SteelSeries GG", Job = "Tasten, Klang und Licht. ColorHUB übernimmt nur das Licht.", Procs = new[] { "SteelSeriesGG", "SteelSeriesGGClient", "SteelSeriesEngine" }, Run = new[] { "SteelSeriesGG" } },
        new Prog { Id = "signalrgb", Name = "SignalRGB", Job = "Licht vieler Geräte. ColorHUB kennt vielleicht nicht alle davon.", Procs = new[] { "SignalRgb", "SignalRgbLauncher" }, Run = new[] { "SignalRgb" } } };

    static readonly string[] Views = { "", @"WOW6432Node\" };
    const string RunPath = @"Microsoft\Windows\CurrentVersion\Run", Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    static string Backup { get { return Path.Combine(Store.Dir, "programme.json"); } }

    // Nur für Tests: ein harmloses Ersatzprogramm
    public static void AddTest() { All.Add(new Prog { Id = "test", Name = "Testprogramm", Ok = true, Job = "Nur zum Testen.", Procs = new[] { "ColorHubDummy" }, Run = new[] { "ColorHubDummy" } }); }

    public static object List() { return All.Select(Look).Where(x => x != null).ToList(); }

    static object Look(Prog p)
    {
        bool running = p.Procs.Any(Alive), auto = false, there = running;
        foreach (var r in p.Run) Entries(r, (root, approved) => { there = true; auto |= Enabled(root, approved, r); });
        foreach (var s in p.Services) { int m = StartMode(s); there |= m > 0; auto |= m == 2; running |= m > 0 && ServiceRuns(s); }
        foreach (var t in p.Tasks) { bool? on = TaskOn(t); there |= on != null; auto |= on == true; }
        return there ? new { id = p.Id, name = p.Name, job = p.Job, ok = p.Ok, running, auto, off = Saved().ContainsKey(p.Id) } : null;
    }

    static bool Alive(string name) { var l = Process.GetProcessesByName(name); foreach (var p in l) p.Dispose(); return l.Length > 0; }

    // ---- Autostart über die Registrierung. Aus- und Einschalten wie im Task-Manager.
    static void Entries(string name, Action<RegistryKey, string> f)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\" + RunPath)) if (k != null && k.GetValue(name) != null) f(Registry.CurrentUser, "Run");
        foreach (var v in Views) using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\" + v + RunPath)) if (k != null && k.GetValue(name) != null) f(Registry.LocalMachine, v == "" ? "Run" : "Run32");
    }
    static bool Enabled(RegistryKey root, string approved, string name) { using (var k = root.OpenSubKey(Approved + approved)) { var b = k == null ? null : k.GetValue(name) as byte[]; return b == null || b.Length == 0 || b[0] % 2 == 0; } }
    static void Enable(RegistryKey root, string approved, string name, bool on)
    {
        var b = new byte[12]; b[0] = (byte)(on ? 2 : 3); if (!on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
        using (var k = root.CreateSubKey(Approved + approved)) k.SetValue(name, b, RegistryValueKind.Binary);
    }

    // ---- Dienste: 2 automatisch, 3 von Hand, 4 aus, 0 nicht da
    static int StartMode(string s) { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + s)) return k == null ? 0 : Convert.ToInt32(k.GetValue("Start", 0)); }
    static bool ServiceRuns(string s) { try { using (var c = new ServiceController(s)) return c.Status != ServiceControllerStatus.Stopped; } catch { return false; } }
    static void SetStart(string s, bool auto)
    {
        using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), "config \"" + s + "\" start= " + (auto ? "auto" : "demand")) { UseShellExecute = false, CreateNoWindow = true }))
            if (!p.WaitForExit(10000) || p.ExitCode != 0) throw new Exception("Der Dienst " + s + " lässt sich nicht umstellen.");
    }

    // ---- Aufgabenplanung
    static dynamic Task(string path)
    {
        try { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); int i = path.LastIndexOf('\\'); return s.GetFolder(i == 0 ? "\\" : path.Substring(0, i)).GetTask(path.Substring(i + 1)); }
        catch { return null; }
    }
    static bool? TaskOn(string path) { dynamic t = Task(path); if (t == null) return null; return (bool)t.Enabled; }

    // ---- Umschalten
    static Dictionary<string, List<string>> Saved()
    {
        try { if (File.Exists(Backup)) return new JavaScriptSerializer().Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(Backup, Encoding.UTF8)); } catch (Exception e) { Store.Log("Programme: " + e.Message); }
        return new Dictionary<string, List<string>>();
    }

    // Beim Entfernen von ColorHUB: alles wieder einschalten, was es ausgeschaltet hat.
    public static bool AnyOff { get { return Saved().Count > 0; } }
    public static void Restore() { Switch(Saved().Keys.ToArray(), false); }

    static bool NeedsAdmin(Prog p) { bool m = false; foreach (var r in p.Run) Entries(r, (root, a) => m |= root == Registry.LocalMachine); return m || p.Services.Any(s => StartMode(s) > 0) || p.Tasks.Any(t => TaskOn(t) != null); }

    // Von der Oberfläche. Braucht ein Programm Adminrechte, fragt Windows nach.
    public static void Switch(string[] ids, bool off)
    {
        var l = All.Where(p => ids.Contains(p.Id)).ToList(); if (l.Count == 0) throw new Exception("Kein Programm ausgewählt.");
        if (!l.Any(NeedsAdmin)) { Apply(l, off); return; }
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--programs=" + (off ? "off:" : "on:") + string.Join(",", l.Select(x => x.Id)) + " \"--data=" + Store.Dir + "\"") { UseShellExecute = true, Verb = "runas" }))
            {
                if (!p.WaitForExit(120000)) throw new Exception("Das dauert ungewöhnlich lange. Schau später noch einmal nach.");
                if (p.ExitCode != 0) throw new Exception("Nicht alles hat geklappt. Details stehen im Protokoll colorhub.log.");
            }
        }
        catch (Win32Exception e) { throw new Exception(e.NativeErrorCode == 1223 ? "Abgebrochen, es wurde nichts geändert." : e.Message); }
    }

    // Im Prozess mit Adminrechten. Nimmt nur Programme aus der festen Liste oben an.
    public static int Elevated(string arg)
    {
        try { bool off = arg.StartsWith("off:"); var ids = arg.Substring(arg.IndexOf(':') + 1).Split(','); return Apply(All.Where(p => ids.Contains(p.Id)).ToList(), off) ? 0 : 1; }
        catch (Exception e) { Store.Log("Programme: " + e.Message); return 1; }
    }

    static bool Apply(List<Prog> l, bool off)
    {
        bool ok = true; Action<Action> go = a => { try { a(); } catch (Exception e) { ok = false; Store.Log("Programme: " + e.Message); } };
        var saved = Saved();
        foreach (var p in l)
        {
            List<string> was; if (!saved.TryGetValue(p.Id, out was)) was = new List<string>();
            if (off)
            {
                // Merken, was vorher an war, damit "Wieder einschalten" nur das zurückstellt.
                foreach (var s in p.Services) if (StartMode(s) == 2) was.Add("dienst:" + s);
                foreach (var t in p.Tasks) if (TaskOn(t) == true) was.Add("aufgabe:" + t);
                foreach (var r in p.Run) Entries(r, (root, a) => { if (Enabled(root, a, r)) was.Add("start:" + r); });
                saved[p.Id] = was.Distinct().ToList(); Write(saved);
                foreach (var t in p.Tasks) if (TaskOn(t) == true) go(() => Task(t).Enabled = false);
                foreach (var r in p.Run) Entries(r, (root, a) => go(() => Enable(root, a, r, false)));
                foreach (var s in p.Services)
                {
                    if (StartMode(s) == 2) go(() => SetStart(s, false));
                    if (ServiceRuns(s)) go(() => { using (var c = new ServiceController(s)) { c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); } });
                }
                foreach (var n in p.Procs) foreach (var x in Process.GetProcessesByName(n)) { using (x) try { x.Kill(); x.WaitForExit(3000); } catch (Exception e) { if (Alive(n)) { ok = false; Store.Log("Programme: " + n + ": " + e.Message); } } }
            }
            else
            {
                foreach (var t in p.Tasks) if (was.Contains("aufgabe:" + t)) go(() => Task(t).Enabled = true);
                foreach (var r in p.Run) if (was.Contains("start:" + r)) Entries(r, (root, a) => go(() => Enable(root, a, r, true)));
                foreach (var s in p.Services) if (was.Contains("dienst:" + s)) go(() => { SetStart(s, true); if (!ServiceRuns(s)) using (var c = new ServiceController(s)) c.Start(); });
                saved.Remove(p.Id); Write(saved);
            }
            Store.Log("Programme: " + p.Name + (off ? " beendet, Autostart aus" : ", Autostart wieder an") + (ok ? "" : ", aber mit Fehlern"));
        }
        return ok;
    }

    static void Write(Dictionary<string, List<string>> d) { File.WriteAllText(Backup, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false)); }
}
