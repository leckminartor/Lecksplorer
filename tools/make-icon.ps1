Add-Type -AssemblyName System.Drawing
$size = 256
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(20, 125, 118))
$g.FillEllipse($bg, 8, 8, $size - 16, $size - 16)
$font = New-Object System.Drawing.Font "Segoe UI Symbol", 120, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$white = [System.Drawing.Brushes]::White
$format = New-Object System.Drawing.StringFormat
$format.Alignment = [System.Drawing.StringAlignment]::Center
$format.LineAlignment = [System.Drawing.StringAlignment]::Center
$g.DrawString("♫", $font, $white, (New-Object System.Drawing.RectangleF 0, 4, $size, $size), $format)
$hIcon = $bmp.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$stream = [System.IO.File]::Create((Join-Path (Get-Location) "src/Lecksplorer.App/app.ico"))
$icon.Save($stream)
$stream.Close()
$g.Dispose()
$bmp.Dispose()
Write-Output "icon written"
