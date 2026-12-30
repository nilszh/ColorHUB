# Zeichnet setup\icon.ico, passend zum Logo in der Oberfläche.
Add-Type -AssemblyName System.Drawing
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out; $sizes = 16,24,32,48,64,256; $pics = @()
foreach ($n in $sizes) {
  $b = New-Object Drawing.Bitmap $n,$n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($n/48, $n/48)
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddArc(0,0,22,22,180,90); $p.AddArc(25,0,22,22,270,90); $p.AddArc(25,25,22,22,0,90); $p.AddArc(0,25,22,22,90,90); $p.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#1D2024'))), $p)
  $a = -80; foreach ($c in '#F2C14E','#1E8A4C','#2F62C9','#7350BD') { $pen = New-Object Drawing.Pen ([Drawing.ColorTranslator]::FromHtml($c)),6; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $g.DrawArc($pen,8,8,32,32,$a,52); $a += 90 }
  $g.FillEllipse([Drawing.Brushes]::White,18,18,12,12); $g.Dispose()
  $m = New-Object IO.MemoryStream; $b.Save($m,[Drawing.Imaging.ImageFormat]::Png); $pics += ,$m.ToArray()
}
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $at = 6 + 16*$sizes.Count
for ($i=0; $i -lt $sizes.Count; $i++) { $s = [byte]($sizes[$i] % 256); $w.Write($s); $w.Write($s); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pics[$i].Length); $w.Write([uint32]$at); $at += $pics[$i].Length }
foreach ($x in $pics) { $w.Write($x) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'icon.ico'), $out.ToArray())
