# Create Win7Note.ico from the app's bitmap drawing code
Add-Type -AssemblyName System.Drawing, System.Windows.Forms

$bitmap = New-Object System.Drawing.Bitmap(32, 32)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.Clear([System.Drawing.Color]::FromArgb(255, 246, 188))

$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(146, 94, 0), 2)
$graphics.DrawRectangle($pen, 2, 2, 27, 27)
$graphics.DrawLine($pen, 8, 10, 24, 10)
$graphics.DrawLine($pen, 8, 16, 24, 16)
$graphics.DrawLine($pen, 8, 22, 19, 22)

# Save as simple ICO
$iconPath = "G:\fs\Win7Note\Win7Note.ico"
$icon = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
$stream = [System.IO.File]::OpenWrite($iconPath)
$icon.Save($stream)
$stream.Close()

$graphics.Dispose()
$bitmap.Dispose()
$pen.Dispose()

"Icon created at G:\fs\Win7Note\Win7Note.ico"