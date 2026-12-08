$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = $PSScriptRoot
$pngs = [System.Collections.Generic.List[byte[]]]::new()
foreach ($size in @(16, 32, 48, 256)) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $graphics.Clear([System.Drawing.Color]::Transparent)
            $scale = $size / 256.0
            $graphics.ScaleTransform($scale, $scale)
            $bg = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 23, 32, 51))
            $teal = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 53, 199, 181), 18)
            $gold = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 244, 201, 93))
            try {
                $rounded = [System.Drawing.Drawing2D.GraphicsPath]::new()
                $rounded.AddArc(8, 8, 108, 108, 180, 90); $rounded.AddArc(140, 8, 108, 108, 270, 90)
                $rounded.AddArc(140, 140, 108, 108, 0, 90); $rounded.AddArc(8, 140, 108, 108, 90, 90)
                $rounded.CloseFigure(); $graphics.FillPath($bg, $rounded); $rounded.Dispose()
                $graphics.DrawEllipse($teal, 41, 41, 174, 174)
                $triangle = [System.Drawing.Drawing2D.GraphicsPath]::new()
                $triangle.AddPolygon([System.Drawing.Point[]]@([System.Drawing.Point]::new(95, 83), [System.Drawing.Point]::new(174, 128), [System.Drawing.Point]::new(95, 173)))
                $graphics.FillPath($gold, $triangle)
                $triangle.Dispose()
            } finally { $bg.Dispose(); $teal.Dispose(); $gold.Dispose() }
        } finally { $graphics.Dispose() }
        $stream = [System.IO.MemoryStream]::new()
        try { $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png); $pngs.Add($stream.ToArray()) } finally { $stream.Dispose() }
    } finally { $bitmap.Dispose() }
}
$output = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($output)
try {
    $writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$pngs.Count)
    $offset = 6 + 16 * $pngs.Count
    for ($i = 0; $i -lt $pngs.Count; $i++) {
        $size = @(16, 32, 48, 256)[$i]
        $writer.Write([byte]$(if ($size -eq 256) { 0 } else { $size })); $writer.Write([byte]$(if ($size -eq 256) { 0 } else { $size }))
        $writer.Write([byte]0); $writer.Write([byte]0); $writer.Write([UInt16]1); $writer.Write([UInt16]32)
        $writer.Write([UInt32]$pngs[$i].Length); $writer.Write([UInt32]$offset); $offset += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $writer.Write($png) }
    [System.IO.File]::WriteAllBytes((Join-Path $root 'icoon.ico'), $output.ToArray())
} finally { $writer.Dispose(); $output.Dispose() }
