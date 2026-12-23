<#
.SYNOPSIS
    Draws src/NetSwitch.App/NetSwitch.ico (16-256 px). Run again only to change the design.
    Two opposite arrows = "switch" between network settings.
#>
Add-Type -AssemblyName System.Drawing
$target = Join-Path $PSScriptRoot '..\..\src\NetSwitch.App\NetSwitch.ico'

function New-IconImage([int]$size) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size / 64, $size / 64)   # draw on a 64 x 64 grid

    # Rounded blue square
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(2, 2, 24, 24, 180, 90); $path.AddArc(38, 2, 24, 24, 270, 90)
    $path.AddArc(38, 38, 24, 24, 0, 90); $path.AddArc(2, 38, 24, 24, 90, 90)
    $path.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0, 95, 184))), $path)

    # Arrow right (top) and arrow left (bottom)
    foreach ($points in @((12,19, 34,19, 34,10, 53,24, 34,38, 34,29, 12,29), (52,35, 30,35, 30,26, 11,40, 30,54, 30,45, 52,45))) {
        $polygon = for ($n = 0; $n -lt $points.Count; $n += 2) { New-Object System.Drawing.PointF $points[$n], $points[$n + 1] }
        $color = if ($points[0] -eq 12) { [System.Drawing.Color]::White } else { [System.Drawing.Color]::FromArgb(120, 220, 160) }
        $g.FillPolygon((New-Object System.Drawing.SolidBrush $color), [System.Drawing.PointF[]]$polygon)
    }
    $g.Dispose()
    return $bitmap
}

# 256 px as PNG; smaller sizes as classic bitmap, which every program can read.
function Get-ImageBytes([System.Drawing.Bitmap]$bitmap) {
    $stream = New-Object System.IO.MemoryStream
    if ($bitmap.Width -ge 256) {
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    }
    $size = $bitmap.Width
    $w = New-Object System.IO.BinaryWriter $stream
    $w.Write([int]40); $w.Write([int]$size); $w.Write([int]($size * 2)); $w.Write([int16]1); $w.Write([int16]32)
    1..6 | ForEach-Object { $w.Write([int]0) }
    for ($y = $size - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $size; $x++) { $w.Write([int]$bitmap.GetPixel($x, $y).ToArgb()) } }
    $maskRow = [int][math]::Ceiling($size / 32) * 4
    $w.Write((New-Object byte[] ($maskRow * $size)))
    $w.Flush()
    return ,$stream.ToArray()
}

$sizes = 16, 20, 24, 32, 48, 64, 256
$images = foreach ($size in $sizes) { ,(Get-ImageBytes (New-IconImage $size)) }

$file = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $file
$writer.Write([int16]0); $writer.Write([int16]1); $writer.Write([int16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($n = 0; $n -lt $sizes.Count; $n++) {
    $writer.Write([byte]($sizes[$n] % 256)); $writer.Write([byte]($sizes[$n] % 256))   # 0 means 256
    $writer.Write([int16]0); $writer.Write([int16]1); $writer.Write([int16]32)
    $writer.Write([int]$images[$n].Length); $writer.Write([int]$offset)
    $offset += $images[$n].Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image) }
$writer.Flush()
[System.IO.File]::WriteAllBytes($target, $file.ToArray())
Write-Output "Written: $target ($($file.Length) bytes)"
