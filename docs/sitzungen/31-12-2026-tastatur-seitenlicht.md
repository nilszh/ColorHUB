# ColorHUB: Seitenlicht der Cherry MX 3.1 (31-12-2026)

## Problem

Die Tasten leuchteten in der gewählten Farbe, die Leisten links und rechts nicht.

## Ursache

Die Leisten sind in der Tastatur ein eigener Bereich. ColorHUB hat nur den Bereich der Tasten beschrieben, die Leisten standen auf „Welle, bunt“.

## Lösung

ColorHUB schreibt dieselben Werte (Effekt, Helligkeit, Farbe) jetzt auch in den Bereich der Leisten, ab Adresse 0x28 im ersten Profil der Tastatur.

## Dateien

`src/Cherry.cs`, `src/Paths.cs` (Version 0.8.2), `docs/entwicklung.md`

## Tests

- Weiß an den Leisten von Nils am Gerät bestätigt.
- „Fest“, „Atmen“, „Verlauf“ und „Licht aus“ mit dem Code aus 0.8.2 an die Tastatur gesendet und zurückgelesen: Tasten und Leisten stimmen, der Rest ist unverändert.
- Nicht mit dem Auge geprüft: „Atmen“, „Verlauf“ und „Licht aus“ an den Leisten.

## Schritte für Nils

Nach dem Release von 0.8.2 das Update in ColorHUB installieren.
