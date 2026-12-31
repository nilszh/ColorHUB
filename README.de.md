<div align="center">

<img src="bilder/logo.svg" width="112" height="112" alt="">

# ColorHUB

[English](README.md) | **Deutsch**

[![Build](https://github.com/nilszh/ColorHUB/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/nilszh/ColorHUB/actions/workflows/build.yml)
[![Release](https://raw.githubusercontent.com/nilszh/ColorHUB/badges/release.svg)](https://github.com/nilszh/ColorHUB/releases/latest)
[![Downloads](https://raw.githubusercontent.com/nilszh/ColorHUB/badges/downloads.svg)](https://github.com/nilszh/ColorHUB/releases)
[![Lizenz: alle Rechte vorbehalten](https://img.shields.io/badge/license-all%20rights%20reserved-64748b)](LICENSE)
[![Windows 11](https://img.shields.io/badge/Windows-11-0078d4)](#starten)
[![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-512bd4)](src)

[**Download**](https://github.com/nilszh/ColorHUB/releases/latest/download/ColorHUB-Setup.exe) · [Alle Versionen](https://github.com/nilszh/ColorHUB/releases) · [Fehler melden oder Idee vorschlagen](https://github.com/nilszh/ColorHUB/issues/new)

Steuert das Licht und die Lüfter in deinem Windows-PC an einer Stelle, statt mit einem Programm je Marke. Kostenlos und ohne Konto. Das Programm ist auf Deutsch.

</div>

---

![ColorHUB: eine Zeichnung des PCs mit Lüftern, Arbeitsspeicher und Tastatur, rechts die Farbe des gewählten Geräts](bilder/farben.jpg)

## Starten

1. [`ColorHUB-Setup.exe`](https://github.com/nilszh/ColorHUB/releases/latest/download/ColorHUB-Setup.exe) laden und starten. Es installiert ColorHUB für dein Benutzerkonto und braucht keine Administratorrechte. OpenRGB und der Treiber PawnIO sind enthalten.
2. Für das Licht am Corsair-Arbeitsspeicher lass das Häkchen bei **Corsair-Arbeitsspeicher einrichten** an. Windows fragt dann einmal nach Administratorrechten, und das Setup installiert PawnIO, falls es fehlt.
3. Beende NZXT CAM, wenn du einen NZXT-Controller hast. Nur ein Programm kann ihn gleichzeitig benutzen. ColorHUB bietet dir beim Start an, CAM zu beenden und seinen Autostart auszuschalten.
4. Klick im Bild auf ein Gerät und wähl seine Farbe.

Das Setup ist nicht signiert, deshalb kann Windows SmartScreen beim ersten Start warnen.

Schließt du das Fenster, läuft ColorHUB neben der Uhr weiter. Beenden kannst du es dort mit einem Rechtsklick auf das Symbol.

**Aktualisieren:** Gibt es beim Öffnen eine neue Version, fragt ColorHUB, ob es sie installieren soll. Selbst suchen: unten links auf den runden Knopf neben der Versionsnummer klicken. Mit **Ältere Version …** im Menü daneben kommst du auch zurück, bis 0.8.0. Die Einstellungen bleiben.

**Entfernen:** Windows-Einstellungen, Apps, ColorHUB. PawnIO bleibt, weil auch andere Programme es nutzen können. Du kannst es in derselben Liste entfernen.

## Unterstützte Geräte

ColorHUB ist für einen bestimmten PC entstanden, das Bild und die Geräteliste zeigen diesen PC.

| Gerät | Stand |
|---|---|
| NZXT RGB & Fan Controller | Licht und Lüftertempo, getestet |
| Corsair Dominator Titanium DDR5 | Licht, getestet |
| Cherry MX 3.1 | Licht, getestet |
| ASUS-Mainboard mit ARGB-Anschlüssen | Wird erkannt, mit angeschlossenen LEDs nicht getestet |
| USB-Geräte von Razer, Logitech, Corsair, Cherry, SteelSeries, HyperX und Roccat | Wenn OpenRGB sie kennt, nicht getestet |
| Lian Li HydroShift II LCD-S | Wird nicht gesteuert, bleibt bei L-Connect 3 |

## Funktionen

- **Farben:** Farbe, Helligkeit und Effekt für jedes Gerät oder für alle gleich. Als Effekt gibt es „Fest“, „Atmen“ und „Verlauf“.
- **Profile:** bis zu 20, zum Beispiel für Alltag, Gaming und Nacht.
- **Lüfter:** Das Tempo richtet sich nach der Temperatur der Grafikkarte und der Last des Prozessors, wahlweise „Leise“, „Ausgewogen“ oder „Kühl“. Die Temperatur gibt es nur bei NVIDIA.
- **Andere Programme:** ColorHUB findet Programme, die dieselben Geräte steuern, zum Beispiel NZXT CAM. Auf Wunsch beendet es sie, schaltet ihren Autostart aus und später wieder ein.
- **Licht aus:** mit einem Klick oder automatisch, solange der PC gesperrt ist.
- **Mit Windows starten:** ColorHUB startet dann im Hintergrund und setzt dein letztes Profil.

![ColorHUB: die Seite für die Lüfter mit Regelung, Verhalten und dem aktuellen Tempo jedes Lüfters](bilder/luefter.jpg)

![ColorHUB: die Liste der Geräte und ob sie verbunden sind](bilder/geraete.jpg)

## Sicherheit

- **Lüfter bleiben nie absichtlich stehen:** mindestens 30 %, ohne Temperatur 80 %. Steht ein Lüfter still, laufen alle mit 100 %, und ColorHUB warnt dich. Nach dem Beenden bleiben sie bei 60 %, nach einem Absturz bei 70 %.
- Die Oberfläche von ColorHUB ist nur von diesem PC aus erreichbar.
- ColorHUB läuft ohne Administratorrechte. Nur ein kleiner Hilfsprozess für den Arbeitsspeicher hat sie. Er liegt unter `C:\Program Files\ColorHUB`, wo nur Administratoren Dateien ändern dürfen, und läuft nur zusammen mit ColorHUB.
- ColorHUB erlaubt OpenRGB nur den Zugriff auf die oben genannten Gerätearten.
- Für Updates und ältere Versionen fragt ColorHUB bei GitHub nach und vergleicht vor dem Installieren die Prüfsumme. Sonst sendet es nichts.

## Dateien

Profile, Einstellungen und Fehlermeldungen liegen in `%APPDATA%\ColorHUB`.

## Bauen

Der Compiler ist in Windows 11 schon enthalten. Der erste Befehl lädt OpenRGB und PawnIO und prüft beide Dateien:

```powershell
.\engine.ps1
.\build.cmd
```

Das baut Programm und Setup aus `src`, `web` und `setup` in den Ordner `fertig`. Mehr steht in den [technischen Notizen](docs/entwicklung.md).

## Rechtliches

ColorHUB ist ein privates Projekt und steht in keiner Verbindung zu NZXT, Corsair, Cherry, ASUS, Lian Li oder einem anderen hier genannten Hersteller. Alle Namen und Marken gehören ihren Inhabern.

Alle Rechte vorbehalten, siehe [LICENSE](LICENSE). Du darfst das Programm kostenlos benutzen, aber nicht kopieren, weitergeben oder verkaufen.

Das Setup enthält [OpenRGB](https://openrgb.org) (GPL-2.0), [PawnIO](https://pawnio.eu) (GPL-2.0 mit Ausnahme) und weitere Teile. Sie behalten ihre eigenen Lizenzen, siehe [Hinweise](setup/lizenzen/HINWEISE.txt). Der Quelltext von OpenRGB hängt an jedem Release.
