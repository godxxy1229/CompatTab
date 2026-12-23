$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Two browser tabs locked together. Each one is the other turned 180 degrees.
# The mark is 16 x 14 units on a 16 unit grid. Every size uses a whole number of
# pixels per unit, so all horizontal and vertical edges land on pixel boundaries.
$cobalt = [Drawing.Color]::FromArgb(35,85,204)   # #2355CC, front tab
$sky = [Drawing.Color]::FromArgb(105,160,255)    # #69A0FF, back tab

# Unit is pixels per grid unit. The 128 px file keeps a 16 px clear margin.
# Seam is the horizontal gap along the slanted shoulder, in grid units. At 16 px
# the wider value keeps one almost clear pixel in every row of the seam.
$sizes = @(
    @{ Size = 16;  Unit = 1; Seam = 1.5 }
    @{ Size = 32;  Unit = 2; Seam = 1.25 }
    @{ Size = 48;  Unit = 3; Seam = 1.25 }
    @{ Size = 128; Unit = 6; Seam = 1.25 }
)

foreach ($entry in $sizes) {
    $half = $entry.Seam / 2
    $front = [Drawing.PointF[]]@(
        [Drawing.PointF]::new(0,6)
        [Drawing.PointF]::new(7 - $half,6)
        [Drawing.PointF]::new(9.5 - $half,11)
        [Drawing.PointF]::new(14,11)
        [Drawing.PointF]::new(14,15)
        [Drawing.PointF]::new(0,15)
    )
    $back = [Drawing.PointF[]]@($front | ForEach-Object { [Drawing.PointF]::new(16 - $_.X,16 - $_.Y) })

    $bitmap = [Drawing.Bitmap]::new($entry.Size,$entry.Size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'Half'
    $margin = ($entry.Size - 16 * $entry.Unit) / 2
    $g.TranslateTransform($margin,$margin)
    $g.ScaleTransform($entry.Unit,$entry.Unit)
    $frontBrush = [Drawing.SolidBrush]::new($cobalt)
    $backBrush = [Drawing.SolidBrush]::new($sky)
    $g.FillPolygon($backBrush,$back)
    $g.FillPolygon($frontBrush,$front)
    $bitmap.Save((Join-Path $PSScriptRoot "..\extension\icon$($entry.Size).png"),[Drawing.Imaging.ImageFormat]::Png)
    foreach ($item in $frontBrush,$backBrush,$g,$bitmap) { $item.Dispose() }
}
