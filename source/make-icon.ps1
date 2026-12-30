# Draws app.ico: a play triangle inside a photo frame corner, each size drawn separately so small ones stay sharp.
param([string]$Out = (Join-Path $PSScriptRoot 'app.ico'), [string]$Preview)
Add-Type -AssemblyName System.Drawing
function New-Art([int]$n) {
  $bmp = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
  $s = $n / 256.0; $small = $n -le 32; $r = 112 * $s; $e = $n - $r
  $tile = New-Object Drawing.Drawing2D.GraphicsPath
  $tile.AddArc(0, 0, $r, $r, 180, 90); $tile.AddArc($e, 0, $r, $r, 270, 90); $tile.AddArc($e, $e, $r, $r, 0, 90); $tile.AddArc(0, $e, $r, $r, 90, 90); $tile.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(36, 40, 46))), $tile); $g.SetClip($tile)
  $sun = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(242, 169, 59)); $hill = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(53, 191, 169)); $hill2 = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(33, 130, 118))
  $P = { param($a) ,([Drawing.PointF[]]@(for ($i = 0; $i -lt $a.Count; $i += 2) { New-Object Drawing.PointF ([float]($a[$i] * $s)), ([float]($a[$i + 1] * $s)) })) }
  $g.FillPolygon($hill2, (& $P @(96, 256, 196, 140, 296, 256))); $g.FillPolygon($hill, (& $P @(-40, 256, 66, 158, 172, 256)))
  $c = $(if ($small) { 96 } else { 84 }) * $s; $g.FillEllipse($sun, [float](128 * $s - $c), [float](112 * $s - $c), [float](2 * $c), [float](2 * $c))
  $k = $(if ($small) { 1.25 } else { 1.0 }); $x = 134; $y = 112
  $dark = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(36, 40, 46)); $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(36, 40, 46)), (12 * $s); $pen.LineJoin = 'Round'
  $tri = & $P @(($x - 28 * $k), ($y - 38 * $k), ($x + 38 * $k), $y, ($x - 28 * $k), ($y + 38 * $k)); $g.FillPolygon($dark, $tri); $g.DrawPolygon($pen, $tri)
  $g.Dispose(); return $bmp
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256; $png = @{}
foreach ($n in $sizes) { $b = New-Art $n; $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $png[$n] = $m.ToArray(); $b.Dispose() }
$f = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $f; $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $at = 6 + 16 * $sizes.Count
foreach ($n in $sizes) { $w.Write([byte]($n % 256)); $w.Write([byte]($n % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$png[$n].Length); $w.Write([uint32]$at); $at += $png[$n].Length }
foreach ($n in $sizes) { $w.Write([byte[]]$png[$n]) }
[IO.File]::WriteAllBytes($Out, $f.ToArray())
if ($Preview) { $sheet = New-Object Drawing.Bitmap 560, 280; $g = [Drawing.Graphics]::FromImage($sheet); $g.Clear([Drawing.Color]::White); $x = 10; foreach ($n in 256, 64, 48, 32, 24, 16) { $i = New-Art $n; $g.DrawImage($i, $x, 12, $n, $n); $x += $n + 16 }; $sheet.Save($Preview); $g.Dispose() }
