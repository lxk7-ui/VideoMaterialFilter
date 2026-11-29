param([string]$Out = (Join-Path $PSScriptRoot "Bxe.ico"), [string]$PreviewDir = "")
# Draws the Bxe icon at the usual Windows sizes and packs the PNGs into one .ico file.
# Same drawing as the title-bar logo (Theme.LogoBadge / Theme.LogoB, a 30-unit box): a chamfered badge
# with an angular "B" cut out. 32 px and up: dark badge, neon outline and corner bars, glowing B;
# below that a solid neon badge with a dark B, which stays readable at 16 px.
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$sizes = 256, 128, 64, 48, 40, 32, 24, 20, 16
$cyan = [System.Drawing.Color]::FromArgb(255, 34, 211, 238)
$blue = [System.Drawing.Color]::FromArgb(255, 59, 130, 246)
$ink = [System.Drawing.Color]::FromArgb(255, 6, 12, 22)

function Pts($k, $ox, $oy, [double[]]$xy) {
    $list = New-Object System.Collections.Generic.List[System.Drawing.PointF]
    for ($i = 0; $i -lt $xy.Length; $i += 2) { $list.Add((New-Object System.Drawing.PointF ($ox + $xy[$i] * $k), ($oy + $xy[$i + 1] * $k))) }
    return , $list.ToArray()
}

$pngs = foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $pad = [math]::Max(0.5, $s * 0.02)
    $k = ($s - 2 * $pad) / 30.0
    $o = $pad
    $badge = Pts $k $o $o @(6, 0, 24, 0, 30, 6, 30, 24, 24, 30, 6, 30, 0, 24, 0, 6)
    $bPath = New-Object System.Drawing.Drawing2D.GraphicsPath ([System.Drawing.Drawing2D.FillMode]::Alternate)
    $bPath.AddPolygon((Pts $k $o $o @(8.5, 7, 18.5, 7, 21.5, 10, 21.5, 13, 20, 15, 21.5, 17, 21.5, 20, 18.5, 23, 8.5, 23)))
    $bPath.AddPolygon((Pts $k $o $o @(12, 10, 12, 13.6, 17.1, 13.6, 18.1, 12.6, 18.1, 11, 17.1, 10)))
    $bPath.AddPolygon((Pts $k $o $o @(12, 16.4, 12, 20, 17.1, 20, 18.1, 19, 18.1, 17.4, 17.1, 16.4)))
    $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
    if ($s -ge 32) {
        $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 20, 34, 58)), $ink, 60.0
        $g.FillPolygon($bg, $badge)
        $pw = [math]::Max(1.0, $s / 40.0)
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(200, 34, 211, 238)), $pw
        $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Miter
        $inset = Pts ($k * (30 - $pw / $k) / 30) ($o + $pw / 2) ($o + $pw / 2) @(6, 0, 24, 0, 30, 6, 30, 24, 24, 30, 6, 30, 0, 24, 0, 6)
        $g.DrawPolygon($pen, $inset)
        # Bright bars along the two cut corners (top-left, bottom-right), like the window frame.
        $bar = New-Object System.Drawing.Pen $cyan, ([math]::Max(1.5, $s / 22.0))
        $g.DrawLine($bar, ($o + 1.4 * $k), ($o + 4.6 * $k), ($o + 4.6 * $k), ($o + 1.4 * $k))
        $g.DrawLine($bar, ($o + 25.4 * $k), ($o + 28.6 * $k), ($o + 28.6 * $k), ($o + 25.4 * $k))
        # Soft glow behind the B, then the B itself in a cyan-to-blue gradient.
        for ($i = 3; $i -ge 1; $i--) {
            $gp = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(28, 34, 211, 238)), ($s / 30.0 * $i * 1.4)
            $gp.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
            $g.DrawPath($gp, $bPath)
        }
        $fg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $cyan, $blue, 90.0
        $g.FillPath($fg, $bPath)
    } else {
        $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $cyan, $blue, 60.0
        $g.FillPolygon($bg, $badge)
        $g.FillPath((New-Object System.Drawing.SolidBrush $ink), $bPath)
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($PreviewDir) { $bmp.Save((Join-Path $PreviewDir ("icon-$s.png")), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
    , $ms.ToArray()
}
$fs = [IO.File]::Create($Out)
$bw = New-Object IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write([byte[]]$p) }
$bw.Close()
Get-Item $Out | Select-Object FullName, Length
