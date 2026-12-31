<div align="center">

<img src="bilder/logo.svg" width="112" height="112" alt="">

# ColorHUB

**English** | [Deutsch](README.de.md)

[![Build](https://github.com/nilszh/ColorHUB/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/nilszh/ColorHUB/actions/workflows/build.yml)
[![Release](https://raw.githubusercontent.com/nilszh/ColorHUB/badges/release.svg)](https://github.com/nilszh/ColorHUB/releases/latest)
[![Downloads](https://raw.githubusercontent.com/nilszh/ColorHUB/badges/downloads.svg)](https://github.com/nilszh/ColorHUB/releases)
[![License: all rights reserved](https://img.shields.io/badge/license-all%20rights%20reserved-64748b)](LICENSE)
[![Windows 11](https://img.shields.io/badge/Windows-11-0078d4)](#get-started)
[![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-512bd4)](src)

[**Download**](https://github.com/nilszh/ColorHUB/releases/latest/download/ColorHUB-Setup.exe) · [All versions](https://github.com/nilszh/ColorHUB/releases) · [Report a bug or suggest an idea](https://github.com/nilszh/ColorHUB/issues/new)

Controls the lighting and the fans in your Windows PC in one place instead of one program per brand. Free and without an account. The program itself is in German.

</div>

---

![ColorHUB: a drawing of the PC with fans, memory, and keyboard, the color of the selected device on the right](bilder/farben.jpg)

## Get started

1. Download and start [`ColorHUB-Setup.exe`](https://github.com/nilszh/ColorHUB/releases/latest/download/ColorHUB-Setup.exe). It installs ColorHUB for your user account and needs no administrator rights. OpenRGB and the PawnIO driver are included.
2. For the lighting of Corsair memory, leave **Corsair-Arbeitsspeicher einrichten** checked. Windows then asks for administrator rights once, and the setup installs PawnIO if it is missing.
3. Quit NZXT CAM if you use an NZXT controller. Only one program can use it at a time. When it starts, ColorHUB offers to quit CAM and turn off its autostart.
4. Click a device in the picture and choose its color.

The setup is not signed, so Windows SmartScreen may warn you the first time you start it.

If you close the window, ColorHUB keeps running next to the clock. To quit, right-click its icon there and choose **Beenden**.

**Updating:** when you open ColorHUB and there is a new version, it asks whether to install it. To check yourself, click the round button next to the version number at the bottom left. **Ältere Version …** in the menu there takes you back, down to 0.8.0. Your settings stay.

**Removing:** Windows settings, Apps, ColorHUB. PawnIO stays because other programs may use it. You can remove it in the same list.

## Supported devices

ColorHUB was made for one particular PC, and its picture and device list show that PC.

| Device | Status |
|---|---|
| NZXT RGB & Fan Controller | Lighting and fan speed, tested |
| Corsair Dominator Titanium DDR5 | Lighting, tested |
| Cherry MX 3.1 | Lighting, tested |
| ASUS mainboard with ARGB headers | Detected, not tested with LEDs connected |
| USB devices from Razer, Logitech, Corsair, Cherry, SteelSeries, HyperX, and Roccat | If OpenRGB knows them, not tested |
| Lian Li HydroShift II LCD-S | Not controlled, stays with L-Connect 3 |

## Features

- **Colors:** a color, brightness, and effect for each device, or the same for all. The effects are solid, breathing, and color cycle.
- **Profiles:** up to 20, for example for everyday use, gaming, and night.
- **Fans:** the speed follows the temperature of the graphics card and the load of the processor, with three presets: quiet, balanced, and cool. The temperature is only available with NVIDIA.
- **Other programs:** ColorHUB finds programs that control the same devices, such as NZXT CAM. On request, it quits them, turns off their autostart, and turns it back on later.
- **Light off:** with one click, or automatically while the PC is locked.
- **Start with Windows:** ColorHUB then starts in the background and sets your last profile.

![ColorHUB: the page for the fans with speed control, presets, and the current speed of each fan](bilder/luefter.jpg)

![ColorHUB: the list of devices and whether they are connected](bilder/geraete.jpg)

## Security

- **Fans never stop on purpose:** at least 30%, and 80% if the temperature is missing. If a fan stands still, all run at 100% and ColorHUB warns you. After quitting they stay at 60%, after a crash at 70%.
- The page of ColorHUB can only be reached from this PC.
- ColorHUB runs without administrator rights. Only a small helper for the memory has them. It is in `C:\Program Files\ColorHUB`, where only administrators can change files, and runs only while ColorHUB runs.
- ColorHUB only allows OpenRGB to access the device types listed above.
- To look for updates and older versions, ColorHUB asks GitHub. Before installing, it compares the checksum. It sends nothing else.

## Files

Profiles, settings, and error messages are in `%APPDATA%\ColorHUB`.

## Building

Windows 11 comes with the compiler. The first command downloads OpenRGB and PawnIO and checks both files:

```powershell
.\engine.ps1
.\build.cmd
```

This builds the program and the setup from `src`, `web`, and `setup` into the `fertig` folder. More in the [technical notes](docs/entwicklung.md) (in German).

## Legal

ColorHUB is a private project and is not affiliated with NZXT, Corsair, Cherry, ASUS, Lian Li, or any other manufacturer named here. All names and trademarks belong to their owners.

All rights reserved, see [LICENSE](LICENSE). You may use the program free of charge, but not copy, distribute, or sell it.

The setup contains [OpenRGB](https://openrgb.org) (GPL-2.0), [PawnIO](https://pawnio.eu) (GPL-2.0 with an exception), and other components. They keep their own licenses, see the [notices](setup/lizenzen/HINWEISE.txt). The source code of OpenRGB is attached to each release.
