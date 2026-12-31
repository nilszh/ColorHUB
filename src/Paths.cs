using System;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Threading;
using Microsoft.Win32;

// Orte und Namen, die Programm und Setup gemeinsam nutzen.
// --test=ORDNER legt alles in einen eigenen Ordner, damit Tests die echte Installation nicht berühren.
static class Paths
{
    public const string Version = "0.8.2", RamSince = "0.6.0"; // ab dieser Version ist der Hilfsprozess für den Arbeitsspeicher unverändert
    public static string Test = "", Name = "ColorHUB", App, Data, StartMenu, Desktop;
    public static int Port = 8775;
    public static readonly string Exe = Assembly.GetExecutingAssembly().Location;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    static string In(Environment.SpecialFolder f, string rest) { return Path.Combine(Environment.GetFolderPath(f), rest); }

    public static void Init(string[] args)
    {
        foreach (var a in args) if (a.StartsWith("--test=")) { Test = Path.GetFullPath(a.Substring(7)); Name = "ColorHUB Test"; Port = 8776; }
        bool t = Test != "";
        App = t ? Path.Combine(Test, "programm") : In(Environment.SpecialFolder.LocalApplicationData, @"Programs\ColorHUB");
        Data = t ? Test : In(Environment.SpecialFolder.ApplicationData, "ColorHUB");
        StartMenu = t ? Path.Combine(Test, "start") : Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        Desktop = t ? Path.Combine(Test, "desktop") : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    public static string TestArg { get { return Test == "" ? "" : " \"--test=" + Test + "\""; } }
    public static string UninstallKey { get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name; } }

    // Der Hilfsprozess für den Arbeitsspeicher liegt dort, wo nur Admins schreiben dürfen.
    public static string RamHome { get { return In(Environment.SpecialFolder.ProgramFiles, "ColorHUB"); } }
    public static bool RamInstalled { get { return File.Exists(Path.Combine(RamHome, "openrgb", "OpenRGB.json")); } }

    // Der Dienst-Eintrag allein reicht nicht: Er bleibt stehen, wenn PawnIO deinstalliert wird.
    public static bool Driver { get { if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PawnIO", "uninstall.exe"))) return false; using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) return k != null; } }
    // Die Kopie des Hilfsprozesses aktualisiert sich nicht von selbst. Alt genug für eine neue Einrichtung ist sie nur vor RamSince.
    public static bool RamCurrent { get { try { return Driver && RamInstalled && new Version(System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(RamHome, "ColorHUB.exe")).FileVersion) >= new Version(RamSince); } catch { return false; } } }

    public static bool Autostart { get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return Test == "" && k != null && k.GetValue("ColorHUB") != null; } }
    public static void SetAutostart(bool on, string exe)
    {
        if (Test != "") return;
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (on) k.SetValue("ColorHUB", "\"" + exe + "\" --hidden"); else k.DeleteValue("ColorHUB", false);
    }

    public static string ShowSignal { get { return @"Local\ColorHUB" + Port; } }
    public static string QuitSignal { get { return @"Local\ColorHUBEnde" + Port; } }
    static bool Running { get { EventWaitHandle h; if (!EventWaitHandle.TryOpenExisting(ShowSignal, EventWaitHandleRights.Synchronize, out h)) return false; h.Dispose(); return true; } }

    // Bittet ein laufendes ColorHUB, sich sauber zu beenden, damit die Lüfter ein sicheres Tempo behalten. Nie gewaltsam.
    public static bool Quit()
    {
        if (!Running) return true;
        EventWaitHandle q;
        if (!EventWaitHandle.TryOpenExisting(QuitSignal, EventWaitHandleRights.Modify, out q)) return false; // bis 0.6.0
        using (q) q.Set();
        for (int i = 0; i < 200; i++) { if (!Running) return true; Thread.Sleep(100); }
        return false;
    }
}
