param([string]$Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Color($a, $hex) { [Drawing.Color]::FromArgb($a, [Drawing.ColorTranslator]::FromHtml($hex)) }

function RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    $p
}

function Gradient($rect, $top, $bottom) {
    New-Object Drawing.Drawing2D.LinearGradientBrush($rect, $top, $bottom, [single]90)
}

# Everything is drawn on a 256 grid and scaled to the wanted size.
function Draw([int]$size) {
    $bmp = New-Object Drawing.Bitmap($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($size / 256, $size / 256)
    $small = $size -le 32

    # dark glass tile
    $tile = RoundRect 8 8 240 240 56
    $all = New-Object Drawing.RectangleF(8, 8, 240, 240)
    $g.FillPath((Gradient $all (Color 255 '#2C313D') (Color 255 '#0C0E13')), $tile)

    # warm light from below
    $g.SetClip($tile)
    $halo = New-Object Drawing.Drawing2D.GraphicsPath
    $halo.AddEllipse(8, 110, 240, 220)
    $pg = New-Object Drawing.Drawing2D.PathGradientBrush($halo)
    $pg.CenterColor = Color 150 '#FF7A00'
    $pg.SurroundColors = [Drawing.Color[]]@((Color 0 '#FF7A00'))
    $g.FillPath($pg, $halo)
    $g.ResetClip()
    $g.DrawPath((New-Object Drawing.Pen((Color 90 '#FFFFFF'), 4)), $tile)

    # restore arrow: an open ring with a head
    $width = if ($small) { 30 } else { 24 }
    $ring = New-Object Drawing.RectangleF(56, 56, 144, 144)
    if (-not $small) {
        foreach ($spread in 26, 16, 8) {
            $glow = New-Object Drawing.Pen((Color 28 '#FF7A00'), ($width + $spread))
            $glow.StartCap = 'Round'; $glow.EndCap = 'Round'
            $g.DrawArc($glow, $ring, -35, 290)
        }
    }
    $orange = Gradient (New-Object Drawing.RectangleF(0, 0, 256, 256)) (Color 255 '#FFB04A') (Color 255 '#F05F00')
    $pen = New-Object Drawing.Pen($orange, $width)
    $pen.StartCap = 'Round'
    $g.DrawArc($pen, $ring, -35, 290)

    # head at the end of the arc (angle 255), pointing clockwise
    $a = 255 * [Math]::PI / 180
    $cx = 128 + 72 * [Math]::Cos($a); $cy = 128 + 72 * [Math]::Sin($a)
    $tx = - [Math]::Sin($a); $ty = [Math]::Cos($a)
    $nx = [Math]::Cos($a); $ny = [Math]::Sin($a)
    $head = [Drawing.PointF[]]@(
        (New-Object Drawing.PointF(($cx + 44 * $tx), ($cy + 44 * $ty))),
        (New-Object Drawing.PointF(($cx + 30 * $nx - 4 * $tx), ($cy + 30 * $ny - 4 * $ty))),
        (New-Object Drawing.PointF(($cx - 30 * $nx - 4 * $tx), ($cy - 30 * $ny - 4 * $ty))))
    $g.FillPolygon($orange, $head)

    # silver screen in the middle, like the GlassBar family
    $screen = RoundRect 94 100 68 56 13
    $g.FillPath((Gradient (New-Object Drawing.RectangleF(94, 99, 68, 58)) (Color 255 '#F4F5F8') (Color 255 '#8D94A3')), $screen)
    if (-not $small) {
        $g.FillPath((New-Object Drawing.SolidBrush((Color 255 '#1A1E27'))), (RoundRect 101 107 54 30 6))
        $g.FillPath($orange, (RoundRect 108 143 40 7 3.5))
    }
    $g.Dispose()
    $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) {
    $bmp = Draw $s
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}

# .ico container holding PNG images
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = [byte]($sizes[$i] % 256)
    $w.Write($dim); $w.Write($dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'RestAura.ico'), $out.ToArray())

if ($Preview) {
    $sheet = New-Object Drawing.Bitmap(520, 280)
    $g = [Drawing.Graphics]::FromImage($sheet)
    $g.Clear((Color 255 '#05060A'))
    $x = 12
    foreach ($s in 256, 64, 48, 32, 16) { $b = Draw $s; $g.DrawImage($b, $x, [int]((280 - $s) / 2), $s, $s); $x += $s + 16; $b.Dispose() }
    $g.Dispose()
    $sheet.Save($Preview, [Drawing.Imaging.ImageFormat]::Png)
}
"icon written"
