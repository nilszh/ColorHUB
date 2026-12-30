using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Regelt das Tempo der Lüfter am NZXT-Controller nach der Temperatur der Grafikkarte und der Last des Prozessors.
static class Fans
{
    // Ohne Temperatur, bei stehendem Lüfter und nach dem Beenden: lieber zu schnell als zu langsam.
    const int NoTemp = 80, Alarm = 100, Leave = 60, Crash = 70, Pause = 300;
    // Übernommen aus NZXT CAM: Temperatur, Tempo in Prozent
    static readonly int[,] Points = { { 35, 30 }, { 40, 35 }, { 45, 42 }, { 50, 50 }, { 55, 57 }, { 60, 63 }, { 65, 69 }, { 70, 74 }, { 75, 78 }, { 80, 84 }, { 85, 90 }, { 90, 100 } };

    static readonly object gate = new object();
    static string state = "start", text = ""; static int? temp; static int load, target;
    static int[] rpm = new int[0], duty = new int[0]; static bool[] used = new bool[0];
    static volatile bool stop; static Thread thread; static Process guard;

    public static void Start() { stop = false; thread = new Thread(Loop) { IsBackground = true, Name = "Lüfter" }; thread.Start(); }
    public static void Stop() { stop = true; if (thread != null) thread.Join(6000); }
    public static object State() { lock (gate) return new { state, text, temp, load, target, rpm, duty, used }; }

    static void Say(string s, string t)
    {
        lock (gate) { if (s == state && t == text) return; state = s; text = t; if (s != "ok" && s != "alarm") { rpm = duty = new int[0]; used = new bool[0]; } }
        if (s == "alarm") Program.Warn(t);
        Store.Log("Lüfter: " + s + (t == "" ? "" : ", " + t));
    }

    public static int Curve(string preset, double t)
    {
        t += preset == "leise" ? -7 : preset == "kuehl" ? 10 : 0;
        int n = Points.GetLength(0);
        if (t <= Points[0, 0]) return Points[0, 1];
        for (int i = 1; i < n; i++)
            if (t <= Points[i, 0]) return (int)Math.Ceiling(Points[i - 1, 1] + (t - Points[i - 1, 0]) * (Points[i, 1] - Points[i - 1, 1]) / (Points[i, 0] - Points[i - 1, 0]));
        return 100;
    }

    // Die Temperatur des Prozessors gibt es nicht ohne Treiber. Seine anhaltende Last hebt deshalb das Mindesttempo.
    public static int Floor(double load) { return load <= 30 ? 30 : (int)(30 + (Math.Min(100, load) - 30) * 45 / 70); }

    static void Loop()
    {
        while (!stop)
        {
            try
            {
                if (!Store.Now.fan.on) Say("aus", "");
                else using (var n = new Nzxt()) Run(n);
            }
            catch (Exception e) { Say(e.Message == "belegt" ? "belegt" : "fehler", e.Message == "belegt" ? "" : e.Message); }
            for (int i = 0; i < 20 && !stop; i++) Thread.Sleep(100);
        }
    }

    static void Run(Nzxt n)
    {
        n.Prepare();
        Watch();
        int now = 0, still = 0, wrong = 0; bool asked = false; long lower = 0, sent = -99999; var cpu = new CpuLoad();
        var clock = Stopwatch.StartNew();
        try
        {
            while (!stop && Store.Now.fan.on)
            {
                if (n.Age > 5) throw new IOException("Der NZXT-Controller meldet sich nicht mehr.");
                long t = clock.ElapsedMilliseconds;
                int? gpu = Nvml.Temp(); cpu.Sample(); double avg = cpu.Average;
                int want = gpu == null ? NoTemp : Math.Max(Curve(Store.Now.fan.preset, gpu.Value), Floor(avg));
                int[] r = n.Rpm, d = n.Duty; bool[] u = n.Used;
                still = Enumerable.Range(0, Nzxt.Count).Any(i => u[i] && r[i] == 0) ? still + 1 : 0;
                // War der Controller beim Start noch belegt, fehlt er beim Licht. Dann einmal neu suchen.
                if (!asked && Light.Missing("fans")) { asked = true; Light.Rescan(); }
                bool alarm = still > 8; if (alarm) want = Alarm;
                // Schneller sofort, langsamer erst nach 5 Sekunden und in kleinen Schritten, sonst schwankt das Geräusch.
                if (want >= now) { now = want; lower = t; }
                else if (t - lower > 5000) now = Math.Max(want, now - 2);
                bool again = t - sent > 5000, off = false; if (again) sent = t;
                for (int i = 0; i < Nzxt.Count; i++)
                    if (u[i] && (again || d[i] != now)) { off |= d[i] != now; n.Set(i, now); Thread.Sleep(Pause); }
                wrong = off ? wrong + 1 : 0;
                lock (gate) { temp = gpu; load = (int)Math.Round(avg); target = now; rpm = r; duty = d; used = u; }
                if (alarm) Say("alarm", "Mindestens ein Lüfter steht still. Schau bitte nach, ob er frei drehen kann.");
                else if (!u.Any(x => x)) Say("fehler", "Am NZXT-Controller sind keine Lüfter angeschlossen.");
                else if (gpu == null) Say("ok", "Die Temperatur der Grafikkarte fehlt. Die Lüfter laufen deshalb schneller.");
                else Say("ok", "");
                if (wrong == 60) Store.Log("Lüfter: Der Controller übernimmt das Tempo nicht.");
                Thread.Sleep(700);
            }
        }
        finally { Park(n, Leave); }
    }

    static void Park(Nzxt n, int percent)
    {
        try { for (int k = 0; k < 2; k++) for (int i = 0; i < Nzxt.Count; i++) { n.Set(i, percent); Thread.Sleep(Pause); } }
        catch (Exception e) { Store.Log("Lüfter: " + e.Message); }
    }

    // Ein zweiter, winziger Prozess wartet auf das Ende von ColorHUB. Nach einem Absturz stellt er die Lüfter auf ein sicheres Tempo.
    static void Watch()
    {
        if (guard != null && !guard.HasExited) return;
        try { guard = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--guard=" + Process.GetCurrentProcess().Id + " \"--data=" + Store.Dir + "\"") { UseShellExecute = false }); }
        catch (Exception e) { Store.Log("Wächter: " + e.Message); }
    }

    public static void Guard(int pid)
    {
        try
        {
            using (var p = Process.GetProcessById(pid)) { var h = p.Handle; p.WaitForExit(); if (p.ExitCode == 0) return; }
        }
        catch (ArgumentException) { }
        for (int i = 0; i < 5; i++)
        {
            try { using (var n = new Nzxt()) { n.Prepare(); Park(n, Crash); } Store.Log("Wächter: ColorHUB wurde unerwartet beendet, Lüfter auf " + Crash + " %"); return; }
            catch (Exception e) { Store.Log("Wächter: " + e.Message); Thread.Sleep(2000); }
        }
    }

}

// Last des Prozessors, geglättet über etwa 10 Abfragen
class CpuLoad
{
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long idle0, all0; public double Average;
    public CpuLoad() { Now(); }
    public void Sample() { Average += (Now() - Average) * .1; }
    double Now()
    {
        long i, k, u; if (!GetSystemTimes(out i, out k, out u)) return 100;
        long all = k + u, a = all - all0, d = i - idle0; all0 = all; idle0 = i;
        return a <= 0 ? 0 : 100.0 * (a - d) / a;
    }
}

// Temperatur der NVIDIA-Grafikkarte, über die Bibliothek aus dem Grafiktreiber
static class Nvml
{
    [DllImport("nvml")] static extern int nvmlInit_v2();
    [DllImport("nvml")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml")] static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint t);
    static IntPtr dev; static bool told;

    static readonly object gate = new object();
    public static int? Temp() { lock (gate) return Ask(); }
    static int? Ask()
    {
        try
        {
            uint t;
            if (dev == IntPtr.Zero && (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out dev) != 0)) dev = IntPtr.Zero;
            else if (nvmlDeviceGetTemperature(dev, 0, out t) == 0 && t > 0 && t < 120) { told = false; return (int)t; }
            else dev = IntPtr.Zero; // nach einem Treiber-Update neu verbinden
        }
        catch (Exception e) { if (!told) Store.Log("Grafikkarte: " + e.Message); told = true; }
        return null;
    }
}
