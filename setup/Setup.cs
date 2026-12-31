using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("ColorHUB Setup")]
[assembly: AssemblyProduct("ColorHUB")]
[assembly: AssemblyVersion(Paths.Version + ".0")]

// Installiert ColorHUB für den angemeldeten Benutzer, ohne Adminrechte. Nur das Licht am Arbeitsspeicher braucht sie einmal.
// OpenRGB und der Installer des Treibers PawnIO stecken mit im Setup.
static class Setup
{
    [STAThread]
    static int Main(string[] args)
    {
        Paths.Init(args);
        if (Array.IndexOf(args, "--update") >= 0) return Update();
        if (Array.IndexOf(args, "--silent") >= 0)
        {
            try { Install(false, Paths.Autostart); return 0; }
            catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "colorhub-setup.log"), e.ToString()); return 1; }
        }
        Application.EnableVisualStyles();
        Application.Run(new SetupForm());
        return 0;
    }

    // Von ColorHUB gestartet, nachdem der Nutzer dem Update zugestimmt hat. Danach läuft ColorHUB in jedem Fall wieder.
    static int Update()
    {
        int code = 0;
        try
        {
            Install(File.Exists(Path.Combine(Paths.Desktop, Paths.Name + ".lnk")), Paths.Autostart);
            if (Paths.RamInstalled && !Paths.RamCurrent) RamSetup();
        }
        catch (Exception e)
        {
            code = 1;
            MessageBox.Show("Das Update hat nicht geklappt, deine bisherige Version bleibt.\n" + e.Message, "ColorHUB Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        try { Start(); } catch { }
        return code;
    }

    public static bool Installed { get { return File.Exists(Path.Combine(Paths.App, "ColorHUB.exe")); } }

    // Erst vollständig daneben entpacken, dann tauschen: Bricht etwas ab, bleibt die alte Version heil.
    public static void Install(bool desktop, bool autostart)
    {
        string part = Paths.App + ".neu", old = Paths.App + ".alt", exe = Path.Combine(Paths.App, "ColorHUB.exe");
        Remove(part); if (Directory.Exists(Paths.App)) Remove(old); else if (Directory.Exists(old)) Move(old, Paths.App);
        Directory.CreateDirectory(Path.GetDirectoryName(Paths.App));
        try
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paket.zip")) using (var z = new ZipArchive(s)) z.ExtractToDirectory(part);
            if (!Paths.Quit()) throw new Exception("ColorHUB läuft noch. Beende es über das Symbol neben der Uhr und versuche es noch einmal.");
            if (Directory.Exists(Paths.App)) Move(Paths.App, old);
            try { Move(part, Paths.App); } catch { if (Directory.Exists(old)) Move(old, Paths.App); throw; }
        }
        catch { try { Remove(part); } catch { } throw; }
        try { Remove(old); } catch { } // sonst beim nächsten Mal

        Directory.CreateDirectory(Paths.Data);
        Link(Paths.StartMenu, exe); if (desktop) Link(Paths.Desktop, exe);
        Paths.SetAutostart(autostart, exe);
        long size = 0; foreach (var f in new DirectoryInfo(Paths.App).GetFiles("*", SearchOption.AllDirectories)) size += f.Length;
        using (var k = Registry.CurrentUser.CreateSubKey(Paths.UninstallKey))
        {
            k.SetValue("DisplayName", Paths.Name); k.SetValue("DisplayVersion", Paths.Version); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", Paths.App);
            k.SetValue("UninstallString", "\"" + exe + "\" --uninstall" + Paths.TestArg);
            k.SetValue("EstimatedSize", (int)(size / 1024)); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // Windows soll das neue Symbol gleich zeigen
    }

    static void Remove(string dir) { if (Directory.Exists(dir)) Retry(() => Directory.Delete(dir, true)); }
    static void Move(string from, string to) { Retry(() => Directory.Move(from, to)); }
    // Ein eben beendetes Programm oder der Virenscanner gibt Dateien manchmal erst kurz danach frei.
    static void Retry(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (Exception e) { if (i == 40 || !(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(250); } }

    [DllImport("shell32")] static extern void SHChangeNotify(int what, int flags, IntPtr a, IntPtr b);

    static void Link(string folder, string exe)
    {
        Directory.CreateDirectory(folder);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic l = shell.CreateShortcut(Path.Combine(folder, Paths.Name + ".lnk"));
        l.TargetPath = exe; l.Arguments = Paths.TestArg.Trim(); l.WorkingDirectory = Paths.App; l.Description = "Licht und Lüfter im PC steuern";
        l.Save();
    }

    // Steckt laut Windows Corsair-Arbeitsspeicher im PC? Geht ohne Adminrechte.
    public static bool CorsairRam()
    {
        try { using (var s = new ManagementObjectSearcher("SELECT Manufacturer FROM Win32_PhysicalMemory")) foreach (var m in s.Get()) if (("" + m["Manufacturer"]).IndexOf("Corsair", StringComparison.OrdinalIgnoreCase) >= 0) return true; }
        catch { }
        return false;
    }

    // Installiert bei Bedarf PawnIO und richtet den Hilfsprozess ein. Gibt "" zurück, wenn es geklappt hat.
    public static string RamSetup()
    {
        if (Paths.Test != "") return "Im Testbetrieb wird nichts eingerichtet.";
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Paths.App, "ColorHUB.exe"), "--ram-setup \"--data=" + Paths.Data + "\"") { UseShellExecute = true, Verb = "runas" }))
            {
                if (!p.WaitForExit(180000)) return "Das dauert ungewöhnlich lange.";
                return p.ExitCode == 0 ? "" : "Das hat nicht geklappt. Details stehen im Protokoll colorhub.log.";
            }
        }
        catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? "Du hast die Abfrage von Windows abgelehnt." : e.Message; }
    }

    public static void Start() { Process.Start(new ProcessStartInfo(Path.Combine(Paths.App, "ColorHUB.exe"), Paths.TestArg.Trim()) { WorkingDirectory = Paths.App }); }
}

class SetupForm : Form
{
    readonly Label title = new Label(), text = new Label(), hint = new Label();
    readonly CheckBox desk = new CheckBox(), auto = new CheckBox(), ram = new CheckBox();
    readonly Button go = new Button();
    bool done, busy;

    public SetupForm()
    {
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "ColorHUB Setup"; Icon = Icon.ExtractAssociatedIcon(Paths.Exe);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 17, 19); ForeColor = Color.FromArgb(244, 245, 246); Font = new Font("Segoe UI", 10.5f);
        bool update = Setup.Installed, current = Paths.RamCurrent, show = Paths.RamInstalled || Setup.CorsairRam();
        title.Font = new Font("Segoe UI Semibold", 18f); title.Location = new Point(24, 20); title.Size = new Size(430, 40);
        title.Text = update ? "ColorHUB aktualisieren" : "ColorHUB installieren";
        text.Location = new Point(26, 68); text.Size = new Size(430, 66);
        text.Text = update ? "Version " + Paths.Version + " wird installiert. Deine Profile und Einstellungen bleiben." : "Licht und Lüfter in deinem PC mit einer App steuern. Installiert wird nur für dein Benutzerkonto.";
        desk.Text = "Symbol auf dem Desktop"; desk.Checked = !update || File.Exists(Path.Combine(Paths.Desktop, Paths.Name + ".lnk")); desk.Location = new Point(28, 138); desk.Size = new Size(420, 28);
        auto.Text = "Mit Windows starten"; auto.Checked = !update || Paths.Autostart; auto.Location = new Point(28, 170); auto.Size = new Size(420, 28);
        ram.Text = current ? "Corsair-Arbeitsspeicher neu einrichten" : "Corsair-Arbeitsspeicher einrichten"; ram.Checked = show && !current; ram.Visible = show; ram.Location = new Point(28, 202); ram.Size = new Size(420, 28);
        hint.Text = "Dafür braucht es den Treiber PawnIO, er ist hier dabei. Windows fragt einmal nach deiner Erlaubnis."; hint.Visible = show;
        hint.Font = new Font("Segoe UI", 9f); hint.ForeColor = Color.FromArgb(166, 172, 180); hint.Location = new Point(43, 230); hint.Size = new Size(404, 40);
        int y = show ? 290 : 222;
        go.Text = update ? "Aktualisieren" : "Installieren"; go.Location = new Point(296, y); go.Size = new Size(160, 42); go.FlatStyle = FlatStyle.Flat; go.FlatAppearance.BorderSize = 0;
        go.BackColor = Color.FromArgb(242, 193, 78); go.ForeColor = Color.FromArgb(23, 25, 28); go.Font = new Font("Segoe UI Semibold", 11f);
        go.Click += delegate { Click1(); };
        ClientSize = new Size(480, y + 62); AcceptButton = go;
        Controls.AddRange(new Control[] { title, text, desk, auto, ram, hint, go });
        FormClosing += delegate(object s, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
    }

    async void Click1()
    {
        if (done) { Setup.Start(); Close(); return; }
        bool d = desk.Checked, a = auto.Checked, r = ram.Visible && ram.Checked; string label = go.Text;
        busy = true; go.Enabled = desk.Enabled = auto.Enabled = ram.Enabled = false; go.Text = "Einen Moment …"; UseWaitCursor = true;
        try
        {
            await Task.Run(() => Setup.Install(d, a));
            string fail = r ? await Task.Run(() => Setup.RamSetup()) : "";
            Finish(r, fail);
        }
        catch (Exception e) { go.Text = label; desk.Enabled = auto.Enabled = ram.Enabled = true; MessageBox.Show(this, "Die Installation hat nicht geklappt:\n" + e.Message, "ColorHUB Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        busy = false; go.Enabled = true; UseWaitCursor = false;
    }

    void Finish(bool ramWanted, string fail)
    {
        done = true; desk.Visible = auto.Visible = ram.Visible = hint.Visible = false;
        title.Text = "Fertig installiert"; go.Text = "Starten"; text.Size = new Size(430, 150);
        text.Text = "Du findest ColorHUB im Startmenü." + (!ramWanted ? "" : fail == "" ? "\n\nDer Arbeitsspeicher ist eingerichtet." : "\n\nDer Arbeitsspeicher ist " + (Paths.RamInstalled ? "noch auf dem alten Stand: " : "noch nicht eingerichtet: ") + fail + " " + (Paths.RamInstalled ? "Starte dafür später dieses Setup noch einmal." : "Du kannst es später in ColorHUB unter „Geräte“ nachholen."));
    }
}
