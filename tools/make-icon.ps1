# Draws the Doudi Launcher public icon: a plain smiley face, drawn here by hand.
# No outside picture is used, so the icon belongs to nobody else.
# The private build does not use this file; it uses Assets\DoudiIcon.private.ico.
# Run from the Launcher folder:  powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1

Add-Type -AssemblyName System.Drawing

$size = 1024
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

$black = [System.Drawing.Color]::Black
$white = [System.Drawing.Color]::White
$yellow = [System.Drawing.Color]::FromArgb(255, 204, 51)

$whiteBrush = New-Object System.Drawing.SolidBrush $white
$blackBrush = New-Object System.Drawing.SolidBrush $black
$yellowBrush = New-Object System.Drawing.SolidBrush $yellow
$g.FillRectangle($whiteBrush, 0, 0, $size, $size)

# One thick pen for the face outline and the smile.
$line = New-Object System.Drawing.Pen $black, 38
$line.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$line.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$line.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

# Face: a yellow circle with one black outline.
$face = New-Object System.Drawing.Rectangle 92, 92, 840, 840
$g.FillEllipse($yellowBrush, $face)
$g.DrawEllipse($line, $face)

# Eyes: two black ovals.
$g.FillEllipse($blackBrush, 350, 350, 76, 104)
$g.FillEllipse($blackBrush, 598, 350, 76, 104)

# Smile: one black arc across the lower half of the face.
$smile = New-Object System.Drawing.Rectangle 262, 330, 500, 470
$g.DrawArc($line, $smile, 20, 140)

$g.Dispose()

# 512 px PNG for the icon in the window.
$png = New-Object System.Drawing.Bitmap 512, 512
$gp = [System.Drawing.Graphics]::FromImage($png)
$gp.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$gp.DrawImage($bmp, 0, 0, 512, 512)
$gp.Dispose()

$pngPath = Join-Path $PSScriptRoot "..\src\Assets\DoudiIcon.png"
$pngStream = New-Object System.IO.MemoryStream
$png.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
[System.IO.File]::WriteAllBytes($pngPath, $pngStream.ToArray())
$pngStream.Dispose()
$png.Dispose()

# 256 px ICO with a PNG inside.
$ico = New-Object System.Drawing.Bitmap 256, 256
$gi = [System.Drawing.Graphics]::FromImage($ico)
$gi.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$gi.DrawImage($bmp, 0, 0, 256, 256)
$gi.Dispose()

$stream = New-Object System.IO.MemoryStream
$ico.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
$data = $stream.ToArray()
$stream.Dispose()
$ico.Dispose()
$bmp.Dispose()

$icoPath = Join-Path $PSScriptRoot "..\src\Assets\DoudiIcon.ico"
$bytes = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $bytes

$writer.Write([UInt16]0)      # reserved
$writer.Write([UInt16]1)      # icon
$writer.Write([UInt16]1)      # one picture
$writer.Write([Byte]0)        # width 256
$writer.Write([Byte]0)        # height 256
$writer.Write([Byte]0)        # colours
$writer.Write([Byte]0)        # reserved
$writer.Write([UInt16]1)      # planes
$writer.Write([UInt16]32)     # bits
$writer.Write([UInt32]$data.Length)
$writer.Write([UInt32]22)     # offset
$writer.Write($data)

$writer.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $bytes.ToArray())
$writer.Close()

# A 256 px preview, so the picture can be looked at.
$preview = Join-Path $PSScriptRoot "..\icon-preview.png"
[System.IO.File]::WriteAllBytes($preview, $data)

# A 32 px copy, to see how it reads in the taskbar.
$small = New-Object System.Drawing.Bitmap 32, 32
$gs = [System.Drawing.Graphics]::FromImage($small)
$gs.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$gs.DrawImage([System.Drawing.Image]::FromFile($pngPath), 0, 0, 32, 32)
$gs.Dispose()
$small.Save((Join-Path $PSScriptRoot "..\icon-preview-small.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$small.Dispose()

Write-Output ("icon written: " + $icoPath)
Write-Output ("preview: " + $preview)
