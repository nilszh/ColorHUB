# ColorHUB

Steuert die Farben der Geräte und das Tempo der Lüfter im PC an einer Stelle. Prototyp 0.3.0 für Windows.

- Geht: NZXT RGB & Fan Controller (am Gerät geprüft am 30-12-2026, sechs Kanäle). NZXT CAM muss dafür beendet sein, es hält
  den Controller allein fest und regelt sonst auch das Tempo der Lüfter.
- ASUS Mainboard (drei ARGB-Anschlüsse): wird gefunden, aber am Test-PC leuchtet dort nichts, vermutlich ist nichts angeschlossen.
- Cherry MX 3.1: eigene Anbindung. Die Tastatur antwortet auf die Befehle, ob sie die Farbe richtig zeigt, muss Nils noch bestätigen.
- USB-Geräte von Razer, Logitech, Corsair, Cherry, SteelSeries, HyperX und Roccat, die OpenRGB kennt, erscheinen von selbst.
  Mit echten Geräten noch nicht getestet, weil keins angeschlossen ist.
- Folgt: Corsair-Arbeitsspeicher (braucht den Treiber PawnIO), Lian-Li-Wasserkühlung (Pumpe, Lüfter, Licht).

## Bauen

1. `engine.ps1` holt OpenRGB 1.1 in den Ordner `engine` und prüft die Prüfsumme.
2. `build.cmd` baut `fertig\ColorHUB.exe` mit dem Compiler aus Windows (C# 5).

Test ohne die echten Einstellungen: `fertig\ColorHUB.exe --test=ORDNER` (Port 8776 statt 8775). Beide nutzen dasselbe OpenRGB
auf Port 6790, deshalb nie gleichzeitig laufen lassen.

## Aufbau

- `src/Light.cs` startet OpenRGB unsichtbar und setzt die Farben. Dort steht auch, welche Geräte OpenRGB ansprechen darf.
  Alle anderen Namen aus `setup/detectors.txt` sind gesperrt. Bei einer neuen OpenRGB-Version muss diese Liste neu erstellt
  werden, denn unbekannte Namen sind in OpenRGB sonst eingeschaltet.
- `src/Rgb.cs` spricht das Netzwerkprotokoll von OpenRGB (Version 3).
- `src/Fans.cs` regelt das Tempo der Lüfter: nach der Temperatur der Grafikkarte (NVML aus dem NVIDIA-Treiber) und der Last des
  Prozessors. Nie unter 30 %, ohne Temperatur 80 %, bei stehendem Lüfter 100 %, nach dem Beenden 60 %. Ein zweiter Prozess
  (`--guard`) stellt nach einem Absturz 70 % ein.
- `src/Nzxt.cs` spricht den NZXT-Controller an. Zwischen zwei Befehlen muss eine Pause liegen, sonst verschluckt er sie.
- `src/Hid.cs` öffnet USB-Geräte (für NZXT und Cherry).
- `src/Cherry.cs` steuert die Cherry-Tastatur. Sie wird nur bei Änderungen beschrieben, weil sie die Einstellung vermutlich speichert.
- `src/Programs.cs` erkennt andere Steuerprogramme (feste Liste), beendet sie und schaltet ihren Autostart aus und wieder ein. Für
  Dienste und Aufgaben startet ColorHUB sich kurz mit Adminrechten (`--programs=`), Windows fragt dann nach. Was vorher an war,
  steht in `programme.json`. Vorausgewählt ist nur, was ColorHUB ganz ersetzt (NZXT CAM).
- `src/Store.cs` speichert Profile und Einstellungen in `%APPDATA%\ColorHUB`.
- `src/Server.cs` liefert die Oberfläche `web/app.html`, nur an diesen PC.
- `src/Window.cs` zeigt sie im eigenen Fenster (WebView2, übernommen aus AirDeck).

OpenRGB steht unter GPL-2.0 (https://openrgb.org) und läuft als eigenes Programm. Bei einer Weitergabe gehören Lizenztext und
Quellenangabe dazu.

## Geplant

- Corsair-Arbeitsspeicher: PawnIO nur nach Zustimmung von Nils installieren, dann den Detektor "Corsair DRAM" erlauben.
- Lian Li HydroShift II LCD-S: Das direkte Setzen der Ringfarbe kann das Modell aufhängen (lian-li-linux #267). L-Connect 3 muss dafür
  beendet sein. Nur nach Zustimmung testen. Solange ColorHUB die Pumpe nicht regelt, L-Connect nicht beenden.
