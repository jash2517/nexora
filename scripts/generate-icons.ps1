param(
    [string]$OutDir = "$PSScriptRoot\..\installer\assets",
    [string]$WinAssetsDir = "$PSScriptRoot\..\src\windows\Nexora.Desktop\Assets"
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutDir, $WinAssetsDir | Out-Null

Add-Type -AssemblyName System.Drawing

function Draw-NexoraRibbonN([System.Drawing.Graphics]$g, [float]$size, [float]$scaleFactor, [float]$offsetY = 0) {
    $cx = $size / 2.0
    $cy = $size / 2.0 + $offsetY
    $s = $size * $scaleFactor

    # Exact tilted ribbon N proportions matching Nexora brand mark
    $p1 = New-Object System.Drawing.PointF(([float]($cx - 0.34 * $s)), ([float]($cy + 0.26 * $s)))
    $p2 = New-Object System.Drawing.PointF(([float]($cx - 0.17 * $s)), ([float]($cy - 0.25 * $s)))
    $p3 = New-Object System.Drawing.PointF(([float]($cx + 0.16 * $s)), ([float]($cy + 0.24 * $s)))
    $p4 = New-Object System.Drawing.PointF(([float]($cx + 0.35 * $s)), ([float]($cy - 0.25 * $s)))

    $stroke = [float][Math]::Max(2.2, $s * 0.155)

    # Soft subtle purple glow behind the N
    if ($size -ge 32) {
        $glowPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(42, 168, 85, 247), [float]($stroke * 1.18))
        $glowPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $glowPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $glowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $pts = [System.Drawing.PointF[]]@($p1, $p2, $p3, $p4)
        $g.DrawLines($glowPen, $pts)
        $glowPen.Dispose()
    }

    # Main deep violet gradient legs
    $legBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(([float]($cx - 0.55 * $s)), ([float]($cy - 0.55 * $s)))),
        (New-Object System.Drawing.PointF(([float]($cx + 0.55 * $s)), ([float]($cy + 0.55 * $s)))),
        [System.Drawing.Color]::FromArgb(255, 139, 92, 246),
        [System.Drawing.Color]::FromArgb(255, 109, 40, 217)
    )
    $legBrush.WrapMode = [System.Drawing.Drawing2D.WrapMode]::TileFlipXY
    $legPen = New-Object System.Drawing.Pen($legBrush, $stroke)
    $legPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $legPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($legPen, $p1, $p2)
    $g.DrawLine($legPen, $p3, $p4)

    # Extended gradient endpoints past round caps so zero cap seam appears
    $dx = $p3.X - $p2.X; $dy = $p3.Y - $p2.Y
    $diagLen = [Math]::Sqrt($dx * $dx + $dy * $dy)
    $ux = $dx / $diagLen; $uy = $dy / $diagLen
    $gp1 = New-Object System.Drawing.PointF(([float]($p2.X - $ux * $stroke)), ([float]($p2.Y - $uy * $stroke)))
    $gp2 = New-Object System.Drawing.PointF(([float]($p3.X + $ux * $stroke)), ([float]($p3.Y + $uy * $stroke)))

    $diagBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $gp1, $gp2,
        [System.Drawing.Color]::FromArgb(255, 192, 132, 252),
        [System.Drawing.Color]::FromArgb(255, 147, 51, 234)
    )
    $diagBrush.WrapMode = [System.Drawing.Drawing2D.WrapMode]::TileFlipXY
    $diagPen = New-Object System.Drawing.Pen($diagBrush, $stroke)
    $diagPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $diagPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($diagPen, $p2, $p3)

    # Subtle glossy sheen highlight along upper diagonal fold
    if ($size -ge 24) {
        $sheenPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(95, 250, 245, 255), [float]($stroke * 0.22))
        $sheenPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $sheenPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $h1 = New-Object System.Drawing.PointF(([float]($p2.X + 0.05 * $s)), ([float]($p2.Y + 0.06 * $s)))
        $h2 = New-Object System.Drawing.PointF(([float]($p3.X - 0.05 * $s)), ([float]($p3.Y - 0.06 * $s)))
        $g.DrawLine($sheenPen, $h1, $h2)
        $sheenPen.Dispose()
    }

    $diagPen.Dispose(); $diagBrush.Dispose()
    $legPen.Dispose(); $legBrush.Dispose()
}

function New-NexoraLogoBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    Draw-NexoraRibbonN $g ([float]$size) 1.05 0
    $g.Dispose()
    return $bmp
}

function New-NexoraAppIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    [float]$pad = $size * 0.055
    [float]$w = $size - $pad * 2.0
    [float]$rad = $size * 0.22
    $tilePath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tilePath.AddArc($pad, $pad, [float]($rad * 2), [float]($rad * 2), 180, 90)
    $tilePath.AddArc([float]($pad + $w - $rad * 2), $pad, [float]($rad * 2), [float]($rad * 2), 270, 90)
    $tilePath.AddArc([float]($pad + $w - $rad * 2), [float]($pad + $w - $rad * 2), [float]($rad * 2), [float]($rad * 2), 0, 90)
    $tilePath.AddArc($pad, [float]($pad + $w - $rad * 2), [float]($rad * 2), [float]($rad * 2), 90, 90)
    $tilePath.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF([float]$size, [float]$size)),
        [System.Drawing.Color]::FromArgb(255, 19, 14, 30),
        [System.Drawing.Color]::FromArgb(255, 6, 5, 10)
    )
    $g.FillPath($bgBrush, $tilePath)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(135, 168, 85, 247), [float][Math]::Max(1.0, $size * 0.015))
    $g.DrawPath($borderPen, $tilePath)

    Draw-NexoraRibbonN $g ([float]$size) 0.72 0

    $borderPen.Dispose(); $bgBrush.Dispose(); $tilePath.Dispose()
    $g.Dispose()
    return $bmp
}

$logo512 = New-NexoraLogoBitmap 512
$logo512.Save((Join-Path $OutDir "nexora-logo.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$logo512.Save((Join-Path $WinAssetsDir "nexora-logo.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$logo512.Dispose()

$icon512 = New-NexoraAppIconBitmap 512
$icon512.Save((Join-Path $OutDir "nexora-icon.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$icon512.Save((Join-Path $WinAssetsDir "nexora-icon.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$icon512.Dispose()

$sizes = @(16, 32, 48, 256)
$pngBlobs = New-Object System.Collections.Generic.List[byte[]]
foreach ($s in $sizes) {
    $bmp = New-NexoraAppIconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBlobs.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$icoPath = Join-Path $OutDir "nexora.ico"
$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { [byte]0 } else { [byte]$sizes[$i] }
    $blob = $pngBlobs[$i]
    $bw.Write($dim); $bw.Write($dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$blob.Length); $bw.Write([uint32]$offset)
    $offset += $blob.Length
}
foreach ($blob in $pngBlobs) { $bw.Write($blob) }
$bw.Dispose(); $fs.Dispose()

Write-Host "Generated crisp vector-quality nexora-logo.png, nexora-icon.png, and nexora.ico"
