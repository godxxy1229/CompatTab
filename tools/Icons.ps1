$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
foreach ($size in 16,32,48,128) {
    $bitmap = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform(($size/128.0),($size/128.0))
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(4,4,48,48,180,90)
    $shape.AddArc(76,4,48,48,270,90)
    $shape.AddArc(76,76,48,48,0,90)
    $shape.AddArc(4,76,48,48,90,90)
    $shape.CloseFigure()
    $navy = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(15,54,80))
    $mint = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(88,228,199))
    $g.FillPath($navy,$shape)
    $arc = [Drawing.Pen]::new([Drawing.Color]::White,17)
    $g.DrawArc($arc,28,29,70,70,42,276)
    $arc.Dispose()
    $g.FillRectangle($mint,61,55,55,15)
    $g.FillRectangle($mint,81,65,15,41)
    $bitmap.Save((Join-Path $PSScriptRoot "..\extension\icon$size.png"),[Drawing.Imaging.ImageFormat]::Png)
    foreach($item in $mint,$navy,$shape,$g,$bitmap) { $item.Dispose() }
}
