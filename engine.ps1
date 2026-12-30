# Holt OpenRGB 1.1 (GPL-2.0, https://openrgb.org) in den Ordner "engine" und prüft die Datei.
$ErrorActionPreference = 'Stop'
$url = 'https://codeberg.org/OpenRGB/OpenRGB/releases/download/release_1.1/OpenRGB_1.1_Windows_64_8e16de2.zip'
$sum = '63291726c6fc84eb479ef2ee752e97e1187f6ce9c49fd27eee40ded588a8172a'
$tmp = Join-Path $env:TEMP ('colorhub-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null
try {
  [Net.ServicePointManager]::SecurityProtocol = 'Tls12'; $ProgressPreference = 'SilentlyContinue'
  Invoke-WebRequest $url -OutFile "$tmp\o.zip" -UseBasicParsing
  if ((Get-FileHash "$tmp\o.zip" -Algorithm SHA256).Hash -ne $sum) { throw 'Die Prüfsumme von OpenRGB stimmt nicht.' }
  Expand-Archive "$tmp\o.zip" "$tmp\x"
  New-Item -ItemType Directory -Force "$PSScriptRoot\engine" | Out-Null
  Copy-Item "$tmp\x\OpenRGB Windows 64-bit\*" "$PSScriptRoot\engine" -Recurse -Force
} finally { Remove-Item $tmp -Recurse -Force }
