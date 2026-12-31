# ColorHUB

Steuert die Farben der Geräte und das Tempo der Lüfter im PC an einer Stelle. Version 0.8.0 für Windows 11.

- Geht: NZXT RGB & Fan Controller (am Gerät geprüft am 30-12-2026, sechs Kanäle). NZXT CAM muss dafür beendet sein, es hält
  den Controller allein fest und regelt sonst auch das Tempo der Lüfter.
- ASUS Mainboard (drei ARGB-Anschlüsse): wird gefunden, aber am Test-PC leuchtet dort nichts, vermutlich ist nichts angeschlossen.
- Cherry MX 3.1: eigene Anbindung, Farben von Nils am Gerät bestätigt (30-12-2026).
- USB-Geräte von Razer, Logitech, Corsair, Cherry, SteelSeries, HyperX und Roccat, die OpenRGB kennt, erscheinen von selbst.
  Mit echten Geräten noch nicht getestet, weil keins angeschlossen ist.
- Corsair-Arbeitsspeicher (Dominator Titanium DDR5, vier Module zu je 12 LEDs): am Gerät geprüft, Farben von Nils bestätigt (30-12-2026).
  Braucht den Treiber PawnIO und einmal "Einrichten" unter "Geräte" (am 30-12-2026 auf dem PC von Nils geklappt, PawnIO war schon da).
- Lian Li HydroShift II LCD-S: bleibt bei L-Connect 3, ColorHUB fasst sie nicht an (Entscheidung von Nils, 30-12-2026).

## Installieren

[`ColorHUB-Setup.exe`](https://github.com/nilszh/ColorHUB/releases/latest) installiert für das eigene Benutzerkonto nach `%LOCALAPPDATA%\Programs\ColorHUB`, ohne Adminrechte. OpenRGB und der
PawnIO-Installer sind enthalten. Nur für den Corsair-Arbeitsspeicher fragt Windows einmal nach Adminrechten, dabei kommt PawnIO dazu,
falls es fehlt. Dasselbe Setup aktualisiert auch, Profile und Einstellungen bleiben. Entfernen über "Installierte Apps", PawnIO bleibt
dabei installiert. Das Setup ist nicht signiert, Windows warnt deshalb beim ersten Start.

Beim Öffnen sucht ColorHUB im neuesten Release nach einem Update und installiert es nach einem Ja. Über den Pfeil neben der Version
geht es auch zurück auf eine ältere Version.

## Bauen

1. `engine.ps1` holt OpenRGB 1.1 und den PawnIO-Installer 2.2.0 in den Ordner `engine` und prüft die Prüfsummen.
2. `build.cmd` baut `fertig\ColorHUB.exe` und `fertig\ColorHUB-Setup.exe` mit dem Compiler aus Windows (C# 5). Die Version steht in `src/Paths.cs`.

Test ohne die echten Einstellungen: `fertig\ColorHUB.exe --test=ORDNER` (Port 8776 statt 8775). Beide nutzen dasselbe OpenRGB
auf Port 6790, deshalb nie gleichzeitig laufen lassen. Setup im Test: `ColorHUB-Setup.exe --silent --test=ORDNER` legt alles in diesen Ordner.

3. `release.ps1 -Notes 'Neu eins','Neu zwei'` baut und veröffentlicht den Release zur Version aus `src/Paths.cs`.

Updates im Test: `--test=ORDNER --feed=file:///ORDNER/` mit `version.json`, `ColorHUB-Setup.exe` und für ältere Versionen `releases.json`.

## Aufbau

- `setup/Setup.cs` ist das Setup, `src/Uninstall.cs` entfernt wieder, `src/Paths.cs` enthält Version, Orte und das Zeichen zum Beenden.
- `src/Updates.cs` sucht Updates auf GitHub, prüft die SHA256-Summe und startet das Setup mit `--update`.
- `src/Light.cs` startet OpenRGB unsichtbar und setzt die Farben. Dort steht auch, welche Geräte OpenRGB ansprechen darf.
  Alle anderen Namen aus `setup/detectors.txt` sind gesperrt. Bei einer neuen OpenRGB-Version muss diese Liste neu erstellt
  werden, denn unbekannte Namen sind in OpenRGB sonst eingeschaltet.
- `src/Rgb.cs` spricht das Netzwerkprotokoll von OpenRGB (Version 3).
- `src/Fans.cs` regelt das Tempo der Lüfter: nach der Temperatur der Grafikkarte (NVML aus dem NVIDIA-Treiber) und der Last des
  Prozessors. Nie unter 30 %, ohne Temperatur 80 %, bei stehendem Lüfter 100 %, nach dem Beenden 60 %. Ein zweiter Prozess
  (`--guard`) stellt nach einem Absturz 70 % ein.
- `src/Nzxt.cs` spricht den NZXT-Controller an. Zwischen zwei Befehlen muss eine Pause liegen, sonst verschluckt er sie.
- `src/Ram.cs` steuert den Arbeitsspeicher. PawnIO lässt nur Admins zu, deshalb läuft dafür ein zweites OpenRGB (Port 6791) in einem
  Hilfsprozess (`--ram`) mit Adminrechten. "Einrichten" installiert bei Bedarf PawnIO, legt den Hilfsprozess geschützt unter
  `C:\Program Files\ColorHUB` ab und trägt die Aufgabe "ColorHUB RAM" ein. Er endet mit ColorHUB. Nach einer Änderung an `Ram.cs`
  oder einer neuen OpenRGB-Version neu einrichten, die Kopie aktualisiert sich nicht von selbst. Das Setup macht das, sobald `RamSince`
  in `src/Paths.cs` höher ist als die Version der Kopie, oder wenn PawnIO fehlt.
- `src/Hid.cs` öffnet USB-Geräte (für NZXT und Cherry).
- `src/Cherry.cs` steuert die Cherry-Tastatur. Sie wird nur bei Änderungen beschrieben, weil sie die Einstellung vermutlich speichert.
- `src/Programs.cs` erkennt andere Steuerprogramme (feste Liste), beendet sie und schaltet ihren Autostart aus und wieder ein. Für
  Dienste und Aufgaben startet ColorHUB sich kurz mit Adminrechten (`--programs=`), Windows fragt dann nach. Was vorher an war,
  steht in `programme.json`. Vorausgewählt ist nur, was ColorHUB ganz ersetzt (NZXT CAM).
- `src/Store.cs` speichert Profile und Einstellungen in `%APPDATA%\ColorHUB`.
- `src/Server.cs` liefert die Oberfläche `web/app.html`, nur an diesen PC.
- `src/Window.cs` zeigt sie im eigenen Fenster (WebView2, übernommen aus AirDeck).

OpenRGB steht unter GPL-2.0 (https://openrgb.org) und läuft als eigenes Programm. Lizenztexte und
Quellenangaben liegen in `setup/lizenzen` und kommen mit dem Setup mit. Der offizielle PawnIO-Installer darf laut Entwickler unverändert mitgeliefert werden
(https://github.com/Rem0o/FanControl.Releases/issues/3877), der Treiber selbst steht unter GPL-2.0 mit Ausnahme.

## Geplant

- Lian Li HydroShift II LCD-S: vorerst nicht. Das Setzen der Ringfarbe kann das Modell aufhängen (lian-li-linux #267). Eine nur
  simuliert getestete Pumpensteuerung steht in Commit d1b6025, sie lief nie an der echten Pumpe.
