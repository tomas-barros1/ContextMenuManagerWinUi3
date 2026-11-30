param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\ContextMenuManager\Assets\ContextMenuManager.ico')
)

Add-Type -AssemblyName System.Drawing

function Fill-RoundedRectangle {
    param($Graphics, [string]$Color, [single]$X, [single]$Y, [single]$Width, [single]$Height, [single]$Radius)
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = $Radius * 2
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    $brush = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($Color))
    $Graphics.FillPath($brush, $path)
    $brush.Dispose()
    $path.Dispose()
}

function New-IconPng {
    param([int]$Size)
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.ScaleTransform($Size / 256.0, $Size / 256.0)

    Fill-RoundedRectangle $graphics '#1b3451' 8 8 240 240 56
    Fill-RoundedRectangle $graphics '#f5f8fc' 50 35 156 186 17
    Fill-RoundedRectangle $graphics '#263b55' 50 35 156 58 17
    $headerFill = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 38, 59, 85))
    $graphics.FillRectangle($headerFill, 50, 59, 156, 18)
    $headerFill.Dispose()

    foreach ($dot in @(@(70, 56, '#76d8c0'), @(84, 56, '#9eb0c4'), @(98, 56, '#9eb0c4'))) {
        $brush = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($dot[2]))
        $graphics.FillEllipse($brush, [single]$dot[0] - 4, [single]$dot[1] - 4, 8, 8)
        $brush.Dispose()
    }

    Fill-RoundedRectangle $graphics '#6f8298' 67 91 118 7 3.5
    Fill-RoundedRectangle $graphics '#16b98f' 62 109 132 38 9
    $checkPen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 5)
    $checkPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $graphics.DrawLines($checkPen, [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new(74, 128),
        [System.Drawing.PointF]::new(81, 135),
        [System.Drawing.PointF]::new(94, 120)))
    $checkPen.Dispose()
    Fill-RoundedRectangle $graphics '#ffffff' 102 125 75 7 3.5
    Fill-RoundedRectangle $graphics '#6f8298' 67 162 104 7 3.5
    Fill-RoundedRectangle $graphics '#6f8298' 67 187 82 7 3.5

    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $png = $stream.ToArray()
    $stream.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    return ,$png
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = foreach ($size in $sizes) {
    [pscustomobject]@{ Size = $size; Png = (New-IconPng $size) }
}

$directory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Force -Path $directory | Out-Null
$file = [System.IO.File]::Create([System.IO.Path]::GetFullPath($OutputPath))
$writer = [System.IO.BinaryWriter]::new($file)
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $dimension = if ($image.Size -eq 256) { [byte]0 } else { [byte]$image.Size }
    $writer.Write($dimension)
    $writer.Write($dimension)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$image.Png.Length)
    $writer.Write([UInt32]$offset)
    $offset += $image.Png.Length
}
foreach ($image in $images) { $writer.Write($image.Png) }
$writer.Dispose()
$file.Dispose()
