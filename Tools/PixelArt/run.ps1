param([string]$OutDir, [string]$Preview)
Add-Type -AssemblyName System.Drawing
Add-Type -Path "$PSScriptRoot\PixelArt.cs" -ReferencedAssemblies System.Drawing
New-Item -ItemType Directory -Force $OutDir | Out-Null
$all = [Art]::All()
foreach ($c in $all) { $c.Save($OutDir) }

$SW = 1400; $SH = 1200
$sheet = New-Object System.Drawing.Bitmap $SW, $SH
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
for ($y = 0; $y -lt $SH; $y += 16) { for ($x = 0; $x -lt $SW; $x += 16) {
  $col = if ((($x + $y) / 16) % 2) { [System.Drawing.Color]::FromArgb(70, 70, 80) } else { [System.Drawing.Color]::FromArgb(90, 90, 100) }
  $g.FillRectangle((New-Object System.Drawing.SolidBrush $col), $x, $y, 16, 16) } }
$x = 10; $y = 10; $rowH = 0
foreach ($c in $all) {
  $s = if ($c.W -ge 200) { 2 } else { 4 }
  $w = $c.W * $s; $h = $c.H * $s
  if ($x + $w -gt $SW) { $x = 10; $y += $rowH + 14; $rowH = 0 }
  $bmp = $c.ToBitmap(1)
  $g.DrawImage($bmp, (New-Object System.Drawing.Rectangle $x, $y, $w, $h))
  $x += $w + 14; if ($h -gt $rowH) { $rowH = $h }
}
$sheet.Save($Preview, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $($all.Count) images"
