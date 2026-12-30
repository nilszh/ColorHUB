# ColorHUB

Steuert die Farben der Geräte und das Tempo der Lüfter im PC an einer Stelle. Prototyp 0.2.0 für Windows.

- Geht: NZXT RGB & Fan Controller (am Gerät geprüft am 30-12-2026, sechs Kanäle). NZXT CAM muss dafür beendet sein, es hält
  den Controller allein fest und regelt sonst auch das Tempo der Lüfter.
- ASUS Mainboard (drei ARGB-Anschlüsse): wird gefunden, aber am Test-PC leuchtet dort nichts, vermutlich ist nichts angeschlossen.
- Folgt: Arbeitsspeicher (braucht den Treiber PawnIO), Cherry-Tastatur, Lian Li.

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
- `src/Store.cs` speichert Profile und Einstellungen in `%APPDATA%\ColorHUB`.
- `src/Server.cs` liefert die Oberfläche `web/app.html`, nur an diesen PC.
- `src/Window.cs` zeigt sie im eigenen Fenster (WebView2, übernommen aus AirDeck).

OpenRGB steht unter GPL-2.0 (https://openrgb.org) und läuft als eigenes Programm. Bei einer Weitergabe gehören Lizenztext und
Quellenangabe dazu.

## Geplant

- Andere Lichtprogramme erkennen (Idee von Nils, 30-12-2026): Beim Start prüfen, ob Programme wie NZXT CAM installiert sind, und
  fragen, ob ColorHUB deren Autostart abschalten und sie beenden soll. Nur nach Zustimmung, je Programm einzeln und wieder umkehrbar.
  Zu klären: L-Connect 3 steuert die Lian-Li-Wasserkühlung, Armoury Crate evtl. Lüfter. Bei solchen Programmen warnen und sie nicht
  vorauswählen, solange ColorHUB ihre Aufgabe nicht übernimmt.
