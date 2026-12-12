param([string]$Destination = "$PSScriptRoot/../../Assets/_Game/Art/VFX/Enemies")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# All masks are original analytic shapes. RGB stays white so the SpriteRenderer tint
# can supply each enemy's colors. Only alpha varies inside the texture.
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$size = 128
foreach ($name in 'Streak', 'Spark', 'Halo', 'Flame') {
    $texture = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        for ($y = 0; $y -lt $size; $y++) {
            for ($x = 0; $x -lt $size; $x++) {
                $u = (2 * $x + 1) / $size - 1
                $v = (2 * $y + 1) / $size - 1
                $edge = [Math]::Min(1, 8 * (1 - [Math]::Max([Math]::Abs($u), [Math]::Abs($v))))
                $r = [Math]::Sqrt($u * $u + $v * $v)
                switch ($name) {
                    'Streak' {
                        $width = .18 + .40 * (1 - [Math]::Abs($u))
                        $a = [Math]::Exp(-($v / $width) * ($v / $width) * 2) * (1 - [Math]::Abs($u))
                    }
                    'Spark' {
                        $a = [Math]::Exp(-4 * ([Math]::Abs($u) + 2.4 * [Math]::Abs($v))) + .35 * [Math]::Exp(-10 * $r)
                    }
                    'Halo' {
                        $a = .55 * [Math]::Exp(-11 * $r * $r) + .45 * [Math]::Exp(-36 * ($r - .52) * ($r - .52))
                    }
                    'Flame' {
                        $bend = .22 * [Math]::Sin($u * 7) - .11 * $u
                        $width = .13 + .40 * (1 - [Math]::Abs($u))
                        $a = [Math]::Exp(-2.8 * (($v - $bend) / $width) * (($v - $bend) / $width))
                        $a *= (1 - [Math]::Abs($u)) * (.62 + .38 * [Math]::Cos($u * 9 + $v * 12))
                    }
                }
                $opacity = [int][Math]::Min(255, [Math]::Max(0, 255 * $a * $edge))
                $texture.SetPixel($x, $y, [Drawing.Color]::FromArgb($opacity,255,255,255))
            }
        }
        $texture.Save((Join-Path $Destination "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $texture.Dispose()
    }
}
