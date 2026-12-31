# ColorHUB: Update-Funktion und erster Release (31-12-2026)

## Thema

Update-Funktion wie bei AirDeck, danach Repo öffentlich und erster Release mit `ColorHUB-Setup.exe`.

## Lösung

- Unten links steht wie bei AirDeck die Version mit Status, rundem Update-Knopf und Menü (Update, Suche, ältere Version).
- ColorHUB liest `version.json` am neuesten Release, lädt das Setup erst nach einem Ja und vergleicht die SHA256-Summe.
- Das Setup kennt `--update`: ColorHUB beenden, Dateien tauschen, neu starten. Klappt es nicht, bleibt die alte Version.
- Der Hilfsprozess für den Arbeitsspeicher wird nur neu eingerichtet, wenn er sich geändert hat oder PawnIO fehlt.
- README auf Englisch und Deutsch, LICENSE, Schilder und Build-Prüfung wie bei AirDeck. Technisches steht in `docs/entwicklung.md`.
- `release.ps1` baut und veröffentlicht. Der Quelltext von OpenRGB 1.1 hängt am Release, weil die GPL-2.0 das verlangt.

## Fehler in 0.8.0, behoben in 0.8.1

Nach der Deinstallation von PawnIO bleiben der Dienst-Eintrag und das Treiberpaket in Windows stehen. ColorHUB 0.8.0 erkannte den Treiber
nur am Dienst-Eintrag und hätte ihn deshalb nicht neu installiert. Ab 0.8.1 muss auch der Programmordner von PawnIO da sein.

## Dateien

`src/Updates.cs`, `release.ps1` (neu), `setup/Setup.cs`, `setup/lizenzen/HINWEISE.txt`, `src/Paths.cs`, `src/Program.cs`, `src/Ram.cs`,
`src/Server.cs`, `src/Uninstall.cs`, `web/app.html`, `README.md`

## Tests

- Mit einer Scheinversion im Testordner bestanden: Update, falsche Prüfsumme wird abgelehnt, Wechsel auf eine ältere Version.
- Oberfläche bei 1280 und 375 Pixel Breite.
- Vor dem Veröffentlichen Verlauf und Programme auf private Daten durchsucht, nichts gefunden.
- Update vom echten GitHub-Release: Testversion 0.7.9 im Testordner auf 0.8.0.
- Installation von 0.8.1 durch Nils am 31-12-2026 um 02:27:33: PawnIO neu installiert, Treiber und Hilfsprozess laufen, vier
  Speichermodule (48 LEDs), Mainboard, Tastatur und Lüfter verbunden, Autostart an.
- Update der echten Installation von 0.8.1 auf 0.8.2 über den Knopf in ColorHUB, von Nils bestätigt.
- Start zusammen mit Windows klappt (31-12-2026 13:00:16, Neustart um 12:59:27). NZXT CAM startet dort auch noch mit und belegt dann den
  NZXT-Controller. ColorHUB weist darauf hin, CAM muss einmal in ColorHUB beendet werden.

- PawnIO am 31-12-2026 auf dem PC von Nils deinstalliert. Der Arbeitsspeicher lässt sich erst nach dem neuen Setup wieder steuern.
- Die Build-Prüfung auf GitHub scheiterte zuletzt nur am Download von OpenRGB, Codeberg antwortete mit Fehler 500.

## Schritte für Nils

Keine, die Installation ist erledigt.

## Offen

Nichts. Codeberg liefert OpenRGB wieder, die Build-Prüfung auf GitHub ist grün.
