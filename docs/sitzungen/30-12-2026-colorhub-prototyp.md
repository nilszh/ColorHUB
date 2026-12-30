# ColorHUB: Prototyp für Licht und Lüfter (30-12-2026)

## Thema

Eine einzige Windows-App soll die Farben der PC-Geräte steuern und die Programme der Hersteller ersetzen, im Aussehen wie AirDeck.
Stand am Ende: Version 0.6.0. Licht für NZXT-Lüfter, Corsair-Arbeitsspeicher und Cherry-Tastatur, dazu das Tempo der NZXT-Lüfter.

## Probleme, Ursachen, Lösungen

| Problem | Ursache | Lösung |
|---|---|---|
| NZXT-Lüfter nicht ansprechbar | NZXT CAM hält den Controller allein fest | CAM muss aus sein, ColorHUB regelt dafür auch das Tempo |
| Einzelne Lüfter übernahmen das Tempo nicht | Der Controller verschluckt Befehle ohne Pause | 300 ms Pause zwischen den Befehlen |
| Am Mainboard leuchtet nichts | Vermutlich ist an den Anschlüssen nichts angeschlossen | Bleibt in der App, 0 LEDs eingetragen |
| Cherry MX 3.1 fehlt in OpenRGB | Modell dort nicht eingetragen, Protokoll ist aber gleich | Eigene Anbindung in `src/Cherry.cs` |
| Arbeitsspeicher nicht ansprechbar | Braucht den Treiber PawnIO, und der lässt nur Admins zu | PawnIO 2.2.0 installiert, Hilfsprozess mit Adminrechten nur für den RAM |
| Hilfsprozess könnte Adminrechte weitergeben | OpenRGB lädt Erweiterungen aus seinem Einstellungsordner | Hilfsprozess und Einstellungen liegen unter `C:\Program Files\ColorHUB` |
| Lian-Li-Kühlung | Das Setzen der Ringfarbe kann das Modell aufhängen (lian-li-linux #267) | Bleibt ganz bei L-Connect 3. Eine Pumpensteuerung war gebaut (Commit d1b6025), wurde auf Wunsch von Nils nie an der echten Pumpe getestet und wieder entfernt |

## Dateien

- `src/`: `Light.cs`, `Rgb.cs` (OpenRGB), `Nzxt.cs`, `Fans.cs` (Lüfter), `Cherry.cs`, `Ram.cs`, `Hid.cs`, `Programs.cs` (andere Programme),
  `Store.cs`, `Server.cs`, `Program.cs`, `Window.cs`
- `web/app.html` (Oberfläche), `setup/`, `engine.ps1`, `build.cmd`, `README.md`

## Tests

- Von Nils am Gerät bestätigt: Licht an NZXT-Lüftern, Arbeitsspeicher und Tastatur.
- Lüftertempo am Gerät: Regelung, Verhalten nach Absturz (70 %), nach dem Beenden (60 %), ohne Temperatur (80 %).
- RAM-Einrichtung auf dem PC von Nils: Aufgabe, Hilfsprozess und Schreibrechte des Ordners geprüft.
- Programme beenden und wieder einschalten: nur mit einem Ersatzprogramm ohne Adminrechte.
- Oberfläche bei 1280 und 375 Pixel Breite im internen Browser.
- Nicht getestet: Autostart, Ruhezustand, Licht aus bei gesperrtem PC, Alarm bei stehendem Lüfter, Beenden echter Programme,
  PawnIO-Installation über "Einrichten", USB-Geräte anderer Marken.

## Schritte für Nils

1. ColorHUB über das Symbol neben der Uhr beenden und `fertig\ColorHUB.exe` selbst neu starten.
2. Unter "Einstellungen" "Mit Windows starten" einschalten, Farben prüfen.
3. NZXT CAM auslassen, L-Connect 3 laufen lassen.

## Offen

- Kein GitHub-Repo, alles liegt nur auf diesem PC.
- Installer für einen richtigen Release, der PawnIO mitbringt (der Entwickler erlaubt das für den unveränderten Installer).

## Commits

f388915, 4b18e82, 517771b, fbe0d3e, 578430d, 8a9b380, 1bb4de3, b67fbc0, d1b6025, 1012cc1, 161814c und die Bestätigung der Tastatur in der README
