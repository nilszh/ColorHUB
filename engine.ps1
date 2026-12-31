# Holt OpenRGB 1.1 (GPL-2.0, https://openrgb.org) und den Installer des Treibers PawnIO 2.2.0 (https://pawnio.eu) in den
# Ordner "engine" und prüft beide Dateien. Die Prüfsumme von PawnIO steht auch in src/Ram.cs.
$ErrorActionPreference = 'Stop'
$url = 'https://codeberg.org/OpenRGB/OpenRGB/releases/download/release_1.1/OpenRGB_1.1_Windows_64_8e16de2.zip'
$sum = '63291726c6fc84eb479ef2ee752e97e1187f6ce9c49fd27eee40ded588a8172a'
$url2 = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$sum2 = '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032'
# Der Server antwortet manchmal kurz nicht.
function Get-Part($from, $to) { for ($i = 1; ; $i++) { try { Invoke-WebRequest $from -OutFile $to -UseBasicParsing -TimeoutSec 120; return } catch { if ($i -ge 5) { throw }; Start-Sleep (10 * $i) } } }
$tmp = Join-Path $env:TEMP ('colorhub-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null
try {
  [Net.ServicePointManager]::SecurityProtocol = 'Tls12'; $ProgressPreference = 'SilentlyContinue'
  Get-Part $url "$tmp\o.zip"
  if ((Get-FileHash "$tmp\o.zip" -Algorithm SHA256).Hash -ne $sum) { throw 'Die Prüfsumme von OpenRGB stimmt nicht.' }
  Get-Part $url2 "$tmp\p.exe"
  if ((Get-FileHash "$tmp\p.exe" -Algorithm SHA256).Hash -ne $sum2) { throw 'Die Prüfsumme von PawnIO stimmt nicht.' }
  Expand-Archive "$tmp\o.zip" "$tmp\x"
  New-Item -ItemType Directory -Force "$PSScriptRoot\engine" | Out-Null
  Copy-Item "$tmp\x\OpenRGB Windows 64-bit\*" "$PSScriptRoot\engine" -Recurse -Force
  Copy-Item "$tmp\p.exe" "$PSScriptRoot\engine\PawnIO_setup.exe" -Force
} finally { Remove-Item $tmp -Recurse -Force }
