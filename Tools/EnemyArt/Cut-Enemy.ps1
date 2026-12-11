# Run with PowerShell on Windows. Source rectangles use top-left pixel coordinates.
# Keep output dimensions in sync with the pivots in the sprite importers.
param([string]$Sheet = "$PSScriptRoot/PossessedGuard.png",
      [string]$Layout = "$PSScriptRoot/PossessedGuard.csv",
      [string]$Destination = "$PSScriptRoot/../../Assets/_Game/Art/Characters/Enemies/PossessedGuard")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$atlas = [Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $Sheet).Path)
try {
    if (![Drawing.Image]::IsAlphaPixelFormat($atlas.PixelFormat)) { throw 'Expected an RGBA atlas.' }
    [IO.Directory]::CreateDirectory($Destination) | Out-Null
    foreach ($part in Import-Csv -LiteralPath $Layout) {
        $rect = [Drawing.Rectangle]::new($part.left, $part.top, $part.width, $part.height)
        if ($rect.Right -gt $atlas.Width -or $rect.Bottom -gt $atlas.Height) { throw $part.name }
        $piece = [Drawing.Bitmap]::new([int]$part.outWidth, [int]$part.outHeight)
        $graphics = [Drawing.Graphics]::FromImage($piece)
        try {
            $graphics.InterpolationMode = 'HighQualityBicubic'
            $graphics.PixelOffsetMode = 'Half'
            $graphics.DrawImage($atlas, [Drawing.Rectangle]::new(0,0,$piece.Width,$piece.Height),
                                $rect, [Drawing.GraphicsUnit]::Pixel)
            # Optional output-pixel mask for overlapping crop rectangles and faint atlas noise.
            foreach ($mask in ($part.clearRect -split ';')) {
                if (!$mask) { continue }
                $r = [int[]]($mask -split ' ')
                $graphics.CompositingMode = 'SourceCopy'
                $graphics.FillRectangle([Drawing.Brushes]::Transparent, $r[0], $r[1], $r[2], $r[3])
            }
            if ($part.alphaFloor) {
                $graphics.Flush()
                for ($y = 0; $y -lt $piece.Height; $y++) {
                    for ($x = 0; $x -lt $piece.Width; $x++) {
                        if ($piece.GetPixel($x,$y).A -lt [int]$part.alphaFloor) {
                            $piece.SetPixel($x,$y,[Drawing.Color]::Transparent)
                        }
                    }
                }
            }
            $piece.Save((Join-Path $Destination ($part.name + '.png')), [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $graphics.Dispose()
            $piece.Dispose()
        }
    }
} finally { $atlas.Dispose() }
