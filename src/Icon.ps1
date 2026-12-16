Add-Type -AssemblyName System.Drawing
$file=[IO.File]::Create((Join-Path $PSScriptRoot 'app.ico'))
$writer=[IO.BinaryWriter]::new($file)
$images=@()
foreach($size in @(16,24,32,48,64,128,256)){
    $bmp=[Drawing.Bitmap]::new($size,$size)
    $graphics=[Drawing.Graphics]::FromImage($bmp)
    $graphics.SmoothingMode='AntiAlias'
    $graphics.ScaleTransform($size/36,$size/36)
    $shape=[Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(0,0,20,20,180,90)
    $shape.AddArc(16,0,20,20,270,90)
    $shape.AddArc(16,16,20,20,0,90)
    $shape.AddArc(0,16,20,20,90,90)
    $shape.CloseFigure()
    $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,120,99))
    $graphics.FillPath($brush,$shape)
    foreach($coords in @('6,20 20,6 19,18','20,18 22,11 28,18','6,23 30,20 25,27 12,28')){
        [Drawing.PointF[]]$points=foreach($segment in $coords.Split(' ')){ $p=$segment.Split(',');[Drawing.PointF]::new([float]$p[0],[float]$p[1])}
        $graphics.FillPolygon([Drawing.Brushes]::White,$points)
    }
    $stream=[IO.MemoryStream]::new()
    $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $images+=@([PSCustomObject]@{Size=$size;Data=$stream.ToArray()})
    $graphics.Dispose();$brush.Dispose();$shape.Dispose();$bmp.Dispose();$stream.Dispose()
}
$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$images.Count)
$offset=6+16*$images.Count
foreach($image in $images){
    $writer.Write([byte]($image.Size%256));$writer.Write([byte]($image.Size%256));$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]32);$writer.Write([int]$image.Data.Length);$writer.Write([int]$offset)
    $offset+=$image.Data.Length
}
foreach($image in $images){$writer.Write([byte[]]$image.Data)}
$writer.Dispose();$file.Dispose()
