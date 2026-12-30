using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

// Corsair-Arbeitsspeicher. Der Treiber PawnIO lässt nur Programme mit Adminrechten zu. Deshalb läuft dafür ein zweites OpenRGB
// in einem kleinen Hilfsprozess, den eine Aufgabe der Windows-Aufgabenplanung startet. ColorHUB selbst bleibt ohne Adminrechte.
// Hilfsprozess, OpenRGB und dessen Einstellungen liegen unter "Programme", weil dort nur Admins schreiben dürfen.
// Sonst könnte jedes Programm eine Erweiterung in den Einstellungsordner legen und bekäme Adminrechte.
static class Ram
{
    public const int Port = 6791;
    const string TaskName = "ColorHUB RAM", Detector = "Corsair DRAM", DriverSum = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";
    static readonly object gate = new object();
    static List<RgbDevice> found = new List<RgbDevice>(); static string error = "";
    static volatile bool stop; static Thread thread;

    static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ColorHUB"); } }
    static bool Installed { get { return File.Exists(Path.Combine(Home, "openrgb", "OpenRGB.json")); } }
    static bool Driver { get { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) return k != null; } }

    // ---- In ColorHUB
    public static void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "RAM" }; thread.Start(); }
    public static void Stop() { stop = true; if (thread != null) thread.Join(4000); }
    public static object State() { lock (gate) return new { installed = Installed, error, count = found.Count, leds = found.Sum(d => d.Leds), name = found.Count > 0 ? found[0].Name : "" }; }
    static void Set(List<RgbDevice> l, string e) { lock (gate) { found = l; if (e != error && e != "") Store.Log("RAM: " + e); error = e; } }

    static void Loop()
    {
        while (!stop)
        {
            try
            {
                using (var c = Connect()) if (c != null) Run(c);
                if (!Installed) Set(new List<RgbDevice>(), "");
            }
            catch (Exception e) { if (!stop) Set(new List<RgbDevice>(), e.Message); }
            for (int i = 0; i < 30 && !stop; i++) Thread.Sleep(100);
        }
    }

    static RgbClient Connect()
    {
        try { return new RgbClient(Port); } catch { }
        if (!Installed || stop) return null;
        try { dynamic s = Scheduler(); s.GetFolder("\\").GetTask(TaskName).Run(null); }
        catch (Exception e) { throw new Exception("Der Hilfsprozess startet nicht: " + e.Message); }
        for (int i = 0; i < 8 && !stop; i++) { Thread.Sleep(500); try { return new RgbClient(Port); } catch { } }
        throw new Exception("Der Hilfsprozess antwortet nicht.");
    }

    static void Run(RgbClient c)
    {
        var clock = Stopwatch.StartNew(); List<RgbDevice> l = null; long listed = -99999, sent = 0, prev = 0; int last = -1;
        while (!stop)
        {
            c.Poll(); long t = clock.ElapsedMilliseconds;
            // Die Suche dauert ein paar Sekunden. Danach nur noch auf eine gemeldete Änderung neu nachsehen.
            if (c.ListChanged || t - listed > 1000 && t < 15000)
            {
                listed = t; var n = c.List().Where(d => d.Type == 1).ToList();
                if (l == null || n.Count != l.Count) { l = n; last = -1; foreach (var d in l) c.Direct(d.Index); }
                Set(l, l.Count == 0 && t > 10000 ? "Es wurde kein Corsair-Arbeitsspeicher mit Licht gefunden." : "");
            }
            if (t - prev > 5000) { foreach (var d in l) c.Direct(d.Index); last = -1; } // nach dem Ruhezustand
            prev = t;
            var s = Store.Now; Look k = s.profs[s.prof].d["ram"];
            int rgb = !s.on || s.locked && Light.SessionLocked ? 0 : Light.Mix(k, t);
            // Der Bus zum Arbeitsspeicher ist langsam, deshalb seltener als bei den USB-Geräten.
            if (rgb != last || t - sent > 10000) { last = rgb; sent = t; foreach (var d in l) c.Paint(d, rgb); }
            Thread.Sleep(120);
        }
    }

    static dynamic Scheduler() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); return s; }

    // Von der Oberfläche. Windows fragt nach Adminrechten.
    public static void Setup(bool on)
    {
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, (on ? "--ram-setup" : "--ram-remove") + " \"--data=" + Store.Dir + "\"") { UseShellExecute = true, Verb = "runas" }))
            {
                if (!p.WaitForExit(180000)) throw new Exception("Das dauert ungewöhnlich lange. Schau später noch einmal nach.");
                if (p.ExitCode != 0) throw new Exception("Das hat nicht geklappt. Details stehen im Protokoll colorhub.log.");
            }
        }
        catch (Win32Exception e) { throw new Exception(e.NativeErrorCode == 1223 ? "Abgebrochen, es wurde nichts geändert." : e.Message); }
    }

    // ---- Mit Adminrechten
    public static int Install(bool on)
    {
        try
        {
            dynamic s = Scheduler(), root = s.GetFolder("\\");
            try { root.GetTask(TaskName).Stop(0); Thread.Sleep(1500); } catch (Exception) { }
            // Erst die Aufgabe weg, sonst startet ColorHUB sie mittendrin neu. Dann alles frisch, damit nichts Fremdes liegen bleibt.
            try { root.DeleteTask(TaskName, 0); } catch (FileNotFoundException) { }
            if (Directory.Exists(Home)) Directory.Delete(Home, true);
            if (!on)
            {
                Store.Log("RAM: Einrichtung entfernt, der Treiber PawnIO bleibt installiert"); return 0;
            }
            string here = AppDomain.CurrentDomain.BaseDirectory;
            if (!Driver) InstallDriver(Path.Combine(here, "engine", "PawnIO_setup.exe"));
            Copy(Path.Combine(here, "engine"), Path.Combine(Home, "engine"));
            File.Copy(Application.ExecutablePath, Path.Combine(Home, "ColorHUB.exe"));
            WriteConfig(Path.Combine(Home, "openrgb"));
            Register(s, root);
            Store.Log("RAM: eingerichtet"); return 0;
        }
        catch (Exception e) { Store.Log("RAM: " + e.Message); return 1; }
    }

    static void InstallDriver(string setup)
    {
        // Offen halten, damit niemand die Datei zwischen Prüfung und Start austauscht.
        using (var f = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            using (var h = SHA256.Create()) if (!BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Equals(DriverSum, StringComparison.OrdinalIgnoreCase)) throw new Exception("Die Prüfsumme des PawnIO-Installers stimmt nicht.");
            using (var p = Process.Start(new ProcessStartInfo(setup, "-install -silent") { UseShellExecute = false, CreateNoWindow = true }))
                if (!p.WaitForExit(120000) || p.ExitCode != 0 && p.ExitCode != 3010) throw new Exception("PawnIO ließ sich nicht installieren.");
        }
        Store.Log("RAM: Treiber PawnIO installiert");
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) if (Path.GetFileName(f) != "PawnIO_setup.exe") File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }

    static void Register(dynamic s, dynamic root)
    {
        dynamic t = s.NewTask(0);
        t.RegistrationInfo.Description = "Steuert für ColorHUB das Licht am Arbeitsspeicher. Startet nur, wenn ColorHUB läuft.";
        t.Principal.UserId = WindowsIdentity.GetCurrent().Name; t.Principal.LogonType = 3; t.Principal.RunLevel = 1; // angemeldeter Nutzer, höchste Rechte
        t.Settings.ExecutionTimeLimit = "PT0S"; t.Settings.DisallowStartIfOnBatteries = false; t.Settings.StopIfGoingOnBatteries = false; t.Settings.MultipleInstances = 2;
        dynamic a = t.Actions.Create(0); a.Path = Path.Combine(Home, "ColorHUB.exe"); a.Arguments = "--ram"; a.WorkingDirectory = Home;
        root.RegisterTaskDefinition(TaskName, t, 6, null, null, 3, null);
    }

    static void WriteConfig(string dir)
    {
        Directory.CreateDirectory(dir);
        var json = new { Detectors = new { detectors = Light.Names().ToDictionary(n => n, n => n == Detector) } };
        File.WriteAllText(Path.Combine(dir, "OpenRGB.json"), new JavaScriptSerializer().Serialize(json), new UTF8Encoding(false));
    }

    // Der Hilfsprozess. Er läuft nur, solange ColorHUB läuft.
    public static int Helper()
    {
        string here = AppDomain.CurrentDomain.BaseDirectory, dir = Path.Combine(here, "openrgb"), exe = Path.Combine(here, "engine", "OpenRGB.exe");
        WriteConfig(dir);
        try { foreach (var f in Directory.GetFiles(Path.Combine(dir, "logs")).OrderByDescending(f => f).Skip(5)) File.Delete(f); } catch { }
        using (var p = Process.Start(new ProcessStartInfo(exe, "--server --server-host 127.0.0.1 --server-port " + Port + " --noautoconnect --config \"" + dir + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) }))
        {
            Light.Tie(p);
            while (!p.WaitForExit(2000)) if (!Alive(8775) && !Alive(8776)) { p.Kill(); p.WaitForExit(3000); return 0; }
            return 1;
        }
    }

    static bool Alive(int port) { EventWaitHandle h; if (!EventWaitHandle.TryOpenExisting(@"Local\ColorHUB" + port, System.Security.AccessControl.EventWaitHandleRights.Synchronize, out h)) return false; h.Dispose(); return true; }
}
