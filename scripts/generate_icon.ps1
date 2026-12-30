$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'assets'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
$icoPath = Join-Path $outDir 'app.ico'
$previewPng = Join-Path $outDir 'app_icon_preview.png'

function New-AppIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.06
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($s - $pad * 2), ($s - $pad * 2))
    $rad = $s * 0.24

    # Rounded squircle path (clean Google App icon silhouette)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $rad * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    # Smooth subtle Google Blue gradient (#2684FC -> #1A73E8)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 42, 133, 245),
        [System.Drawing.Color]::FromArgb(255, 24, 108, 224),
        45.0)
    $g.FillPath($bgBrush, $path)

    # Crisp white clock ring
    $cx = $s * 0.50
    $cy = $s * 0.50
    $ringR = $s * 0.30
    $strokeW = [math]::Max(1.6, $s * 0.075)

    $whitePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $strokeW)
    $whitePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $whitePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $whitePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    # Open ring arc (leaves clean gap at top-right for checkmark accent, like Google Tasks + Clock)
    $ringRect = New-Object System.Drawing.RectangleF(($cx - $ringR), ($cy - $ringR), ($ringR * 2), ($ringR * 2))
    $g.DrawArc($whitePen, $ringRect, -18, 308)

    # Clock hands inside ring
    $g.DrawLine($whitePen, $cx, $cy, $cx, ($cy - $ringR * 0.54))
    $g.DrawLine($whitePen, $cx, $cy, ($cx + $ringR * 0.48), ($cy + $ringR * 0.24))

    # Crisp accent check-dot at top-right gap (subtle light sky-white)
    $dotR = [math]::Max(1.8, $s * 0.075)
    $dotX = $cx + $ringR * 0.72
    $dotY = $cy - $ringR * 0.72
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 210, 231, 255))
    $g.FillEllipse($dotBrush, ($dotX - $dotR), ($dotY - $dotR), ($dotR * 2), ($dotR * 2))

    $dotBrush.Dispose()
    $whitePen.Dispose()
    $bgBrush.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

# Build multi-resolution PNG-encoded ICO (16, 24, 32, 48, 64, 128, 256)
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngBlobs = @()
foreach ($sz in $sizes) {
    $bmp = New-AppIconBitmap $sz
    if ($sz -eq 256) {
        $bmp.Save($previewPng, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBlobs += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR header
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $blob = $pngBlobs[$i]
        $bDim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($bDim)
        $bw.Write($bDim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$blob.Length)
        $bw.Write([uint32]$offset)
        $offset += $blob.Length
    }
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $bw.Write($pngBlobs[$i])
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Output ("Generated {0} ({1:N1} KB)" -f $icoPath, ((Get-Item $icoPath).Length / 1KB))
