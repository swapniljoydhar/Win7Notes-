<#
.SYNOPSIS
    Regenerates src\Win7Note\Assets\Win7Note.ico (multi-size PNG ICO:
    256/128/64/48/32/24/20/16) from the cream sticky-note design.
    Run from anywhere; the output path is relative to this script.
#>
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$outPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\src\Win7Note\Assets\Win7Note.ico"))
$sizes = @(256, 128, 64, 48, 32, 24, 20, 16)

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $s = $size / 256.0
    $cream = [System.Drawing.Color]::FromArgb(255, 246, 188)
    $brown = [System.Drawing.Color]::FromArgb(146, 94, 0)
    $fold  = [System.Drawing.Color]::FromArgb(227, 207, 143)

    $rect = New-Object System.Drawing.RectangleF (14*$s), (12*$s), (228*$s), (232*$s)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 20*$s
    $path.AddArc($rect.X, $rect.Y, 2*$r, 2*$r, 180, 90)
    $path.AddArc($rect.Right - 2*$r, $rect.Y, 2*$r, 2*$r, 270, 90)
    $path.AddArc($rect.Right - 2*$r, $rect.Bottom - 2*$r, 2*$r, 2*$r, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - 2*$r, 2*$r, 2*$r, 90, 90)
    $path.CloseFigure()

    $g.FillPath((New-Object System.Drawing.SolidBrush $cream), $path)
    # Folded bottom-right corner shading.
    $corner = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (198*$s) (244*$s)),
        (New-Object System.Drawing.PointF (242*$s) (200*$s)),
        (New-Object System.Drawing.PointF (242*$s) (244*$s)))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush $fold), $corner)
    $pen = New-Object System.Drawing.Pen $brown, (7*$s)
    $g.DrawPath($pen, $path)
    $g.DrawLine($pen, (New-Object System.Drawing.PointF (198*$s) (244*$s)), (New-Object System.Drawing.PointF (242*$s) (200*$s)))
    # Text lines.
    $linePen = New-Object System.Drawing.Pen $brown, (13*$s)
    $linePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $linePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    foreach ($spec in @(@(44, 71, 212), @(44, 115, 184), @(44, 159, 150))) {
        $g.DrawLine($linePen,
            (New-Object System.Drawing.PointF ($spec[0]*$s) ($spec[1]*$s)),
            (New-Object System.Drawing.PointF ($spec[2]*$s) ($spec[1]*$s)))
    }
    $g.Dispose()
    return $bmp
}

$images = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $stream = New-Object IO.MemoryStream
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += $stream.ToArray()
    $bmp.Dispose(); $stream.Dispose()
}

$dir = Split-Path $outPath -Parent
if (-not (Test-Path $dir)) { New-Item -Path $dir -ItemType Directory -Force | Out-Null }
$out = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $out
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$images.Count)
$offset = 6 + 16 * $images.Count
for ($i = 0; $i -lt $images.Count; $i++) {
    $size = $sizes[$i]
    $writer.Write([Byte](if ($size -eq 256) { 0 } else { $size }))
    $writer.Write([Byte](if ($size -eq 256) { 0 } else { $size }))
    $writer.Write([Byte]0); $writer.Write([Byte]0)
    $writer.Write([UInt16]1); $writer.Write([UInt16]32)
    $writer.Write([UInt32]$images[$i].Length); $writer.Write([UInt32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
$writer.Flush()
[IO.File]::WriteAllBytes($outPath, $out.ToArray())
$writer.Dispose(); $out.Dispose()
Write-Host "Icon written to $outPath"
