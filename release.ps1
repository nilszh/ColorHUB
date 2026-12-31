# Baut das Setup und veröffentlicht es als GitHub-Release zur Version aus src/Paths.cs.
# ColorHUB sucht Updates in diesem Release: Setup und version.json müssen deshalb immer daran hängen.
# Der Quelltext von OpenRGB liegt bei, weil dessen Lizenz (GPL-2.0) das bei einer Weitergabe verlangt.
# Aufruf: .\release.ps1 -Notes 'Neu eins','Neu zwei'
param([Parameter(Mandatory = $true)][string[]]$Notes)
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$repo = 'nilszh/ColorHUB'; $srcSum = '8b919ad446de7f0415e2271a1881f94cd4f14e384a3c59acfcb3f540125f0107'; $src = 'fertig\OpenRGB-1.1-Quelltext.tar.gz'
$v = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\src\Paths.cs"), 'Version = "(\d+\.\d+\.\d+)"').Groups[1].Value
if (git status --porcelain) { throw 'Erst alles committen.' }
git fetch -q; if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Erst pushen.' }
if ((gh release list -R $repo --json tagName -q '.[].tagName') -contains "v$v") { throw "v$v gibt es schon." }
& .\build.cmd; if ($LASTEXITCODE) { throw 'Bauen fehlgeschlagen.' }
if (!(Test-Path $src)) { [Net.ServicePointManager]::SecurityProtocol = 'Tls12'; $ProgressPreference = 'SilentlyContinue'; Invoke-WebRequest 'https://codeberg.org/OpenRGB/OpenRGB/archive/release_1.1.tar.gz' -OutFile $src -UseBasicParsing }
if ((Get-FileHash $src).Hash -ne $srcSum) { throw 'Die Prüfsumme des OpenRGB-Quelltexts stimmt nicht.' }
$sha = (Get-FileHash fertig\ColorHUB-Setup.exe).Hash.ToLower(); $utf8 = New-Object Text.UTF8Encoding $false
[IO.File]::WriteAllText("$PSScriptRoot\fertig\version.json", (@{ version = $v; sha256 = $sha; notes = @($Notes) } | ConvertTo-Json), $utf8)
$text = "## Neu`n`n" + (($Notes | ForEach-Object { "- $_" }) -join "`n") + "`n`n## Installieren`n`n``ColorHUB-Setup.exe`` laden und starten. OpenRGB und der Treiber PawnIO sind enthalten. Vorhandene Einstellungen bleiben. Das Setup ist nicht signiert, deshalb kann Windows SmartScreen warnen.`n`n``OpenRGB-1.1-Quelltext.tar.gz`` ist nur der Quelltext des mitgelieferten OpenRGB (GPL-2.0), zum Benutzen brauchst du ihn nicht.`n`nSHA256 Setup: ``$sha```n"
[IO.File]::WriteAllText("$PSScriptRoot\fertig\notes.md", $text, $utf8)
gh release create "v$v" fertig\ColorHUB-Setup.exe fertig\version.json $src -R $repo --target (git rev-parse HEAD) --title "ColorHUB $v" --notes-file fertig\notes.md --latest
if ($LASTEXITCODE) { throw 'Der Release hat nicht geklappt.' }
