$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Write-MultiSizeIco {
    param(
        [System.Drawing.Bitmap[]]$Bitmaps,
        [string]$OutputPath
    )
    # ICO format: header + directory entries + PNG-encoded image data
    $count = $Bitmaps.Length
    $headerSize = 6  # ICONDIR
    $dirEntrySize = 16  # ICONDIRENTRY
    $offset = $headerSize + ($count * $dirEntrySize)

    # Encode each bitmap to PNG in memory
    $pngDataList = @()
    foreach ($bmp in $Bitmaps) {
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngDataList += ,($ms.ToArray())
        $ms.Dispose()
    }

    $fs = [System.IO.File]::Create($OutputPath)
    $bw = New-Object System.IO.BinaryWriter($fs)

    # ICONDIR header
    $bw.Write([UInt16]0)          # Reserved
    $bw.Write([UInt16]1)          # Type: ICO
    $bw.Write([UInt16]$count)     # Number of images

    for ($i = 0; $i -lt $count; $i++) {
        $bmp = $Bitmaps[$i]
        $w = if ($bmp.Width -ge 256) { 0 } else { $bmp.Width }
        $h = if ($bmp.Height -ge 256) { 0 } else { $bmp.Height }
        $dataLen = $pngDataList[$i].Length

        $bw.Write([Byte]$w)       # Width (0 = 256)
        $bw.Write([Byte]$h)       # Height (0 = 256)
        $bw.Write([Byte]0)        # Color count (0 = >= 256)
        $bw.Write([Byte]0)        # Reserved
        $bw.Write([UInt16]1)      # Color planes
        $bw.Write([UInt16]32)     # Bits per pixel
        $bw.Write([UInt32]$dataLen)
        $bw.Write([UInt32]$offset)
        $offset += $dataLen
    }

    foreach ($png in $pngDataList) {
        $bw.Write($png)
    }

    $bw.Flush()
    $bw.Dispose()
}
$dir=Join-Path $PSScriptRoot Assets
New-Item -ItemType Directory -Force $dir | Out-Null
foreach($kind in 'app','terminal'){
 $images=foreach($n in 16,32,48,256){
  $bmp=[Drawing.Bitmap]::new($n,$n)
  $g=[Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode='AntiAlias'
  $g.ScaleTransform($n/64,$n/64)
  $bg=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#12151A'))
  $g.FillEllipse($bg,1,1,62,62)
  if($kind -eq 'app'){
   $g.FillPolygon([Drawing.Brushes]::DodgerBlue,[Drawing.Point[]]@([Drawing.Point]::new(8,44),[Drawing.Point]::new(27,15),[Drawing.Point]::new(37,30),[Drawing.Point]::new(43,22),[Drawing.Point]::new(57,44)))
   $g.DrawLines([Drawing.Pens]::White,[Drawing.Point[]]@([Drawing.Point]::new(14,44),[Drawing.Point]::new(28,24),[Drawing.Point]::new(41,44)))
   $g.FillRectangle([Drawing.Brushes]::White,24,39,15,5)
  }else{
   $pen=[Drawing.Pen]::new([Drawing.Color]::MediumSpringGreen,5)
   $g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(15,19),[Drawing.Point]::new(29,32),[Drawing.Point]::new(15,45)))
   $g.DrawLine($pen,32,44,49,44)
   $pen.Dispose()
  }
  $bg.Dispose()
  $g.Dispose()
  $bmp
 }
 Write-MultiSizeIco $images (Join-Path $dir "$kind.ico")
 foreach($img in $images){$img.Dispose()}
}