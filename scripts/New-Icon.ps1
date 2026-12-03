$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$projectRoot = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $projectRoot 'src\RestWell.App\Assets'
New-Item -ItemType Directory -Path $assets -Force | Out-Null
$images = @()
foreach ($size in @(16, 24, 32, 48, 64, 128, 256)) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 256.0, $size / 256.0)
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $background = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml('#277562'))
    $leaf = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml('#E6EDCD'))
    $vein = New-Object System.Drawing.Pen([System.Drawing.ColorTranslator]::FromHtml('#277562'), 7)
    $vein.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $vein.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.FillEllipse($background, 4, 4, 248, 248)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddBezier(85, 194, 33, 121, 88, 57, 199, 57)
    $path.AddBezier(199, 57, 205, 151, 166, 203, 85, 194)
    $graphics.FillPath($leaf, $path)
    $graphics.DrawBezier($vein, 76, 208, 95, 161, 125, 118, 174, 83)
    $memory = New-Object System.IO.MemoryStream
    $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += ,@{ Size = $size; Bytes = $memory.ToArray() }
    $memory.Dispose(); $path.Dispose(); $vein.Dispose(); $leaf.Dispose(); $background.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
$file = [System.IO.File]::Create((Join-Path $assets 'RestWell.ico'))
$writer = New-Object System.IO.BinaryWriter($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($entry in $images) {
        $dimension = $entry.Size % 256
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$entry.Bytes.Length); $writer.Write([uint32]$offset)
        $offset += $entry.Bytes.Length
    }
    foreach ($entry in $images) { $writer.Write([byte[]]$entry.Bytes) }
}
finally { $writer.Dispose(); $file.Dispose() }
