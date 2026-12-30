using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("ColorHUB")]
[assembly: AssemblyProduct("ColorHUB")]
[assembly: AssemblyVersion("0.5.0.0")]

static class Program
{
    public const string Version = "0.5.0", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool test; public static bool Test { get { return test; } } static int port = 8775;
    static HubWindow window; static Control ui; static NotifyIcon icon;

    [STAThread]
    static void Main(string[] args)
    {
        string dir = args.Where(a => a.StartsWith("--test=")).Select(a => a.Substring(7)).FirstOrDefault();
        test = dir != null; if (test) port = 8776;
        Store.Dir = test ? Path.GetFullPath(dir) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ColorHUB");
        string watch = args.Where(a => a.StartsWith("--guard=")).Select(a => a.Substring(8)).FirstOrDefault();
        if (watch != null) { Store.Dir = args.Where(a => a.StartsWith("--data=")).Select(a => a.Substring(7)).First(); Fans.Guard(int.Parse(watch)); return; }
        string programs = args.Where(a => a.StartsWith("--programs=")).Select(a => a.Substring(11)).FirstOrDefault();
        if (programs != null) { Store.Dir = args.Where(a => a.StartsWith("--data=")).Select(a => a.Substring(7)).First(); Environment.Exit(Programs.Elevated(programs)); }
        if (args.Contains("--ram")) Environment.Exit(Ram.Helper());
        if (args.Contains("--ram-setup") || args.Contains("--ram-remove")) { Store.Dir = args.Where(a => a.StartsWith("--data=")).Select(a => a.Substring(7)).First(); Environment.Exit(Ram.Install(args.Contains("--ram-setup"))); }
        if (test) Programs.AddTest();
        bool first;
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ColorHUB" + port, out first))
        {
            if (!first) { show.Set(); return; } // läuft schon, nur das Fenster zeigen
            Application.EnableVisualStyles();
            Server web;
            try { Store.Load(); web = new Server(port); web.Start(); }
            catch (Exception e) { MessageBox.Show("ColorHUB kann nicht starten: " + e.Message, "ColorHUB", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            Store.Log("ColorHUB " + Version + " gestartet");
            ui = new Control(); ui.CreateControl(); var h = ui.Handle;
            Light.Start(); Fans.Start(); Cherry.Start(); Ram.Start(); Lian.Start();
            SystemEvents.SessionEnding += delegate { Fans.Stop(); };
            SystemEvents.SessionSwitch += delegate(object s, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionLock) Light.SessionLocked = true; if (e.Reason == SessionSwitchReason.SessionUnlock) Light.SessionLocked = false; };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Öffnen", null, delegate { Open(); });
            menu.Items.Add("Licht an/aus", null, delegate { try { var s = Store.Now; Store.Save(new Settings { prof = s.prof, on = !s.on, all = s.all, locked = s.locked, fan = s.fan, pump = s.pump, asked = s.asked, profs = s.profs, sizes = s.sizes }); } catch (Exception e) { Store.Log(e.Message); } });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Beenden", null, delegate { Application.Exit(); });
            using (var tray = new NotifyIcon { Icon = Symbol(SystemInformation.SmallIconSize), Text = "ColorHUB", ContextMenuStrip = menu, Visible = true })
            {
                icon = tray; tray.BalloonTipClicked += delegate { Open(); };
                tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };
                var wait = ThreadPool.RegisterWaitForSingleObject(show, delegate { ui.BeginInvoke((Action)Open); }, null, -1, false);
                if (!args.Contains("--hidden")) Open();
                Application.Run();
                icon = null; wait.Unregister(null);
            }
            Lian.Stop(); Fans.Stop(); Cherry.Stop(); Ram.Stop(); Light.Stop(); web.Stop();
        }
    }

    public static Icon Symbol(Size s) { return new Icon(typeof(Program).Assembly.GetManifestResourceStream("icon.ico"), s); }

    // Meldung von Windows, damit ein Alarm auch bei geschlossenem Fenster auffällt
    public static void Warn(string text)
    {
        try { ui.BeginInvoke((Action)delegate { if (icon != null) icon.ShowBalloonTip(30000, "ColorHUB", text, ToolTipIcon.Warning); }); } catch (Exception e) { Store.Log("Meldung: " + e.Message); }
    }

    static void Open()
    {
        if (window == null || window.IsDisposed) window = new HubWindow("http://localhost:" + port + "/");
        window.Show(); if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    public static bool Autostart() { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return !test && k != null && k.GetValue("ColorHUB") != null; }
    public static void SetAutostart(bool on)
    {
        if (test) throw new Exception("Im Testbetrieb gibt es keinen Autostart.");
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (on) k.SetValue("ColorHUB", "\"" + Application.ExecutablePath + "\" --hidden"); else k.DeleteValue("ColorHUB", false);
    }
}
