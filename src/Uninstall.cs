using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

// Entfernt, was das Setup angelegt hat. Profile und Einstellungen nur auf Wunsch. PawnIO bleibt, andere Programme können es brauchen.
static class Uninstall
{
    public static int Run(bool silent)
    {
        bool all = false, programs = Programs.AnyOff;
        if (!silent)
        {
            var r = MessageBox.Show("ColorHUB wird entfernt." + (programs ? " Programme, deren Autostart ColorHUB ausgeschaltet hat, werden wieder eingeschaltet." : "")
                + "\n\nSollen auch deine Profile und Einstellungen gelöscht werden?\n\nJa: alles löschen\nNein: Einstellungen behalten", "ColorHUB entfernen", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r == DialogResult.Cancel) return 1;
            all = r == DialogResult.Yes;
        }
        try
        {
            if (!Paths.Quit()) throw new Exception("ColorHUB läuft noch. Beende es über das Symbol neben der Uhr und versuche es noch einmal.");
            if (Paths.Test == "" && Paths.RamInstalled) Ram.Setup(false);
            if (programs) Programs.Restore();
        }
        catch (Exception e)
        {
            Store.Log("Entfernen: " + e.Message);
            if (!silent) MessageBox.Show(e.Message + "\n\nColorHUB ist noch installiert.", "ColorHUB entfernen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
        Paths.SetAutostart(false, "");
        foreach (var d in new[] { Paths.StartMenu, Paths.Desktop }) try { File.Delete(Path.Combine(d, Paths.Name + ".lnk")); } catch (IOException) { }
        Registry.CurrentUser.DeleteSubKey(Paths.UninstallKey, false);
        if (all)
        {
            foreach (var d in new[] { "openrgb", "fenster" }) try { Directory.Delete(Path.Combine(Paths.Data, d), true); } catch { }
            foreach (var f in new[] { "config.json", "config.json.defekt", "programme.json", "colorhub.log" }) try { File.Delete(Path.Combine(Paths.Data, f)); } catch { }
            try { Directory.Delete(Paths.Data); } catch { } // nur, wenn er leer ist
        }
        if (!silent) MessageBox.Show("ColorHUB wurde entfernt." + (Paths.Driver ? "\n\nDer Treiber PawnIO bleibt, weil auch andere Programme ihn nutzen können. Brauchst du ihn nicht mehr, entferne ihn unter „Installierte Apps“." : ""), "ColorHUB");
        // Die laufende EXE kann sich nicht selbst löschen. Der Ordner enthält nur, was das Setup hineingelegt hat.
        if (string.Equals(Path.GetDirectoryName(Paths.Exe), Paths.App, StringComparison.OrdinalIgnoreCase))
            Process.Start(new ProcessStartInfo("cmd.exe", "/c for /l %i in (1,1,10) do @if exist \"" + Paths.App + "\" (ping -n 2 127.0.0.1 >nul & rd /s /q \"" + Paths.App + "\")") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return 0;
    }
}
