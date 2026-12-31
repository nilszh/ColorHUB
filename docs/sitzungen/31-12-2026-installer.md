# ColorHUB: Installer mit PawnIO (31-12-2026)

## Thema

ColorHUB soll sich mit einer einzigen Datei installieren lassen, ohne dass jemand OpenRGB oder den Treiber PawnIO gesondert herunterlädt.

## Lösung

- `ColorHUB-Setup.exe` (24,5 MB) enthält ColorHUB, OpenRGB 1.1, den unveränderten PawnIO-Installer 2.2.0 und die Lizenztexte.
- Installiert für das eigene Benutzerkonto, wie bei AirDeck. Adminrechte braucht nur der Arbeitsspeicher. PawnIO kommt dabei mit, falls es fehlt.
- Dasselbe Setup aktualisiert. Es entpackt erst daneben und tauscht dann, bei einem Fehler bleibt die alte Version.
- ColorHUB beendet sich dafür auf ein Zeichen vom Setup selbst, damit die Lüfter ein sicheres Tempo behalten.
- Entfernen über "Installierte Apps". Schaltet Programme wieder ein, deren Autostart ColorHUB ausgeschaltet hat. PawnIO bleibt.

## Dateien

`setup/Setup.cs`, `setup/lizenzen/`, `src/Paths.cs`, `src/Uninstall.cs` (neu), `src/Program.cs`, `src/Ram.cs`, `src/Programs.cs`, `build.cmd`, `README.md`

## Tests

- In einem Testordner bestanden: Neuinstallation, Update bei laufendem Programm, Abbruch bei gesperrter Datei (alte Version bleibt),
  Entfernen bei laufendem Programm, Einstellungen bleiben bei Update und Entfernen, Prüfsumme und Signatur von PawnIO.
- Das Fenster des Setups nur als Bild geprüft, nicht geklickt.
- Nicht getestet: echte Installation mit Windows-Abfrage, Installation von PawnIO auf einem PC ohne PawnIO, Autostart,
  Wiedereinschalten anderer Programme beim Entfernen, Windows 10.

## Schritte für Nils

1. `fertig\ColorHUB-Setup.exe` starten und "Installieren" klicken, bei der Windows-Abfrage zustimmen.
2. In ColorHUB die Farben prüfen.

## Commits

e6b2e2e und dieses Log
