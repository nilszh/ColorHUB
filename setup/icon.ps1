# Zeichnet setup\icon.ico: ein Lüfter in einem Ring aus Rot, Grün und Blau. Dasselbe Bild steht als SVG in web\app.html.
Add-Type -AssemblyName System.Drawing
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out; $sizes = 16,20,24,32,48,64,256; $pics = @()
foreach ($n in $sizes) {
  $b = New-Object Drawing.Bitmap $n,$n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.ScaleTransform($n/48, $n/48)
  $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#1D2024'))),1,1,46,46)
  $a = -78; foreach ($c in '#FF3B3B','#2BD46A','#3B82FF') { $pen = New-Object Drawing.Pen ([Drawing.ColorTranslator]::FromHtml($c)),5; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $g.DrawArc($pen,4,4,40,40,$a,96); $a += 120 }
  $white = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#F4F5F6'))
  $g.TranslateTransform(24,24)
  1..4 | ForEach-Object { $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddBezier(-2,-1,-6,-6,-5,-14,3,-14.5); $p.AddBezier(3,-14.5,9,-14.500,9.500,-9.500,5.500,-8.500); $p.AddBezier(5.500,-8.500,2.500,-7.500,1.500,-4,2.500,-1); $p.CloseFigure(); $g.FillPath($white,$p); $g.RotateTransform(90) }
  $g.FillEllipse($white,-4,-4,8,8); $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#1D2024'))),-1.8,-1.8,3.6,3.6); $g.Dispose()
  $m = New-Object IO.MemoryStream
  if ($n -ge 256) { $b.Save($m,[Drawing.Imaging.ImageFormat]::Png) }
  else {
    # Kleine Bilder unkomprimiert, .NET zeigt sie als PNG nur als Rauschen
    $q = New-Object IO.BinaryWriter $m; $q.Write(40); $q.Write($n); $q.Write(2*$n); $q.Write([int16]1); $q.Write([int16]32); 1..6 | ForEach-Object { $q.Write(0) }
    for ($y = $n-1; $y -ge 0; $y--) { for ($x = 0; $x -lt $n; $x++) { $q.Write($b.GetPixel($x,$y).ToArgb()) } }
    $q.Write((New-Object byte[] ($n * 4 * [int][Math]::Ceiling($n/32))))
  }
  $pics += ,$m.ToArray()
}
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $at = 6 + 16*$sizes.Count
for ($i=0; $i -lt $sizes.Count; $i++) { $s = [byte]($sizes[$i] % 256); $w.Write($s); $w.Write($s); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pics[$i].Length); $w.Write([uint32]$at); $at += $pics[$i].Length }
foreach ($x in $pics) { $w.Write($x) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'icon.ico'), $out.ToArray())
