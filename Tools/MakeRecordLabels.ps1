# Draws a custom centre label for each grabbable record onto a copy of Vinyl_Record_Color.png,
# replacing the two green circles (one per side of the disc). Output: Assets/Environment/Hallway/TexturesExtra/Records/
# Usage:  powershell -ExecutionPolicy Bypass -File Tools\MakeRecordLabels.ps1 [-NoMirror]
#   The disc's UVs show the label mirrored from outside, so the art is drawn mirrored to read correctly.
#   If text ever reads backwards in Unity, re-run with -NoMirror.
#   -Test makes the labels for the story test records instead (Assets/Story/Test/Labels).
param([switch]$NoMirror, [switch]$Test)
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$src  = Join-Path $root 'Assets\Environment\Hallway\Hallway.fbm\Vinyl_Record_Color.png'
$out  = Join-Path $root $(if ($Test) { 'Assets\Story\Test\Labels' } else { 'Assets\Environment\Hallway\TexturesExtra\Records' })
New-Item -ItemType Directory -Force $out | Out-Null

# green label circles in the 1024 texture (measured from the texture): centre in pixels (y down), radius
$sides = @(
    @{ Name = 'SIDE A'; X = 297.5; Y = 726.5; R = 119.5 },
    @{ Name = 'SIDE B'; X = 722.5; Y = 300.0; R = 119.5 }
)

function C([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }

$records = @(
    @{ File = 'FlickerSurge'; Title = 'FLICKER SURGE'; Bg = '#E8A33D'; Bg2 = '#B5621B'; Ink = '#2A1606'; Motif = 'bolt' },
    @{ File = 'CallTheCar';   Title = 'CALL THE CAR';  Bg = '#2F5FB3'; Bg2 = '#14284F'; Ink = '#EAF1FF'; Motif = 'headlights' },
    @{ File = 'TheReveal';    Title = 'THE REVEAL';    Bg = '#E9E4D4'; Bg2 = '#A9A28C'; Ink = '#16130E'; Motif = 'figure' },
    @{ File = 'BloodMoon';    Title = 'BLOOD MOON';    Bg = '#3A0A0E'; Bg2 = '#140306'; Ink = '#F3C9C0'; Motif = 'moon' }
)
if ($Test) {
    $records = @(
        @{ File = 'PhoneCall'; Title = 'THE PHONE CALL'; Bg = '#2F5FB3'; Bg2 = '#14284F'; Ink = '#EAF1FF'; Motif = 'figure' },
        @{ File = 'Accident';  Title = 'THE ACCIDENT';   Bg = '#E8A33D'; Bg2 = '#B5621B'; Ink = '#2A1606'; Motif = 'headlights' },
        @{ File = 'Argument';  Title = 'THE ARGUMENT';   Bg = '#3A0A0E'; Bg2 = '#140306'; Ink = '#F3C9C0'; Motif = 'bolt' },
        @{ File = 'Static';    Title = 'STATIC';         Bg = '#E9E4D4'; Bg2 = '#A9A28C'; Ink = '#16130E'; Motif = 'moon' }
    )
}

function Draw-Motif($g, [string]$motif, $ink, $accent) {
    # drawn in a local frame: label centre at (0,0), label radius 100
    $pen = New-Object System.Drawing.Pen($ink, 3)
    $brush = New-Object System.Drawing.SolidBrush($ink)
    switch ($motif) {
        'bolt' {
            $pts = [System.Drawing.PointF[]]@(
                (New-Object System.Drawing.PointF(8, -46)), (New-Object System.Drawing.PointF(-22, 6)),
                (New-Object System.Drawing.PointF(-2, 6)),  (New-Object System.Drawing.PointF(-12, 46)),
                (New-Object System.Drawing.PointF(24, -10)), (New-Object System.Drawing.PointF(4, -10)),
                (New-Object System.Drawing.PointF(16, -46)))
            $g.FillPolygon($brush, $pts)
        }
        'headlights' {
            $beam = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(90, $ink))
            foreach ($x in @(-26, 26)) {
                $l = $x - 30; $r = $x + 30; $e = $x - 11
                $g.FillPolygon($beam, [System.Drawing.PointF[]]@(
                    [System.Drawing.PointF]::new($x, -6), [System.Drawing.PointF]::new($l, 44),
                    [System.Drawing.PointF]::new($r, 44)))
                $g.FillEllipse($brush, $e, -17, 22, 22)
            }
            $g.DrawLine($pen, -52, -30, 52, -30)
        }
        'figure' {
            $g.FillEllipse($brush, -11, -46, 22, 24)                                # head
            $body = New-Object System.Drawing.Drawing2D.GraphicsPath
            $body.AddBezier(-12, -22, -34, -10, -30, 30, -24, 46)
            $body.AddLine(-24, 46, 24, 46)
            $body.AddBezier(24, 46, 30, 30, 34, -10, 12, -22)
            $body.CloseFigure()
            $g.FillPath($brush, $body)
        }
        'moon' {
            $glow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(60, $accent))
            $g.FillEllipse($glow, -44, -44, 88, 88)
            $g.FillEllipse((New-Object System.Drawing.SolidBrush($accent)), -34, -34, 68, 68)
            $shade = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 0, 0, 0))
            $g.FillEllipse($shade, -10, -22, 16, 14); $g.FillEllipse($shade, 8, 4, 18, 16); $g.FillEllipse($shade, -20, 10, 12, 10)
        }
    }
}

function Draw-ArcText($g, [string]$text, $font, $brush, [float]$radius, [float]$centreDeg, [bool]$top) {
    # characters laid along a circle around (0,0); top = reads left to right over the top
    $widths = foreach ($ch in $text.ToCharArray()) {
        if ($ch -eq ' ') { $font.Size * 0.45 }                  # typographic measuring gives spaces no width
        else { $g.MeasureString([string]$ch, $font, 1000, [System.Drawing.StringFormat]::GenericTypographic).Width + 1.5 }
    }
    $total = ($widths | Measure-Object -Sum).Sum
    $span = $total / $radius * 180 / [Math]::PI
    $a = if ($top) { $centreDeg - $span / 2 } else { $centreDeg + $span / 2 }
    $i = 0
    foreach ($ch in $text.ToCharArray()) {
        $step = $widths[$i] / $radius * 180 / [Math]::PI
        $mid = if ($top) { $a + $step / 2 } else { $a - $step / 2 }
        $st = $g.Save()
        $g.RotateTransform($(if ($top) { $mid + 90 } else { $mid - 90 }))
        $y = if ($top) { -$radius } else { $radius - $font.Size }
        $g.DrawString([string]$ch, $font, $brush, -$widths[$i] / 2, $(if ($top) { $y - $font.Size / 2 } else { $y - $font.Size / 2 }), [System.Drawing.StringFormat]::GenericTypographic)
        $g.Restore($st)
        $a = if ($top) { $a + $step } else { $a - $step }
        $i++
    }
}

foreach ($rec in $records) {
    $bmp = New-Object System.Drawing.Bitmap($src)
    $canvas = New-Object System.Drawing.Bitmap($bmp.Width, $bmp.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($canvas)
    $g.DrawImage($bmp, 0, 0, $bmp.Width, $bmp.Height)
    $bmp.Dispose()
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'

    $ink = C $rec.Ink; $bg = C $rec.Bg; $bg2 = C $rec.Bg2
    $accent = if ($rec.Motif -eq 'moon') { C '#C8261E' } else { $ink }
    foreach ($s in $sides) {
        $st = $g.Save()
        $g.TranslateTransform($s.X, $s.Y)
        $k = ($s.R + 2.5) / 100.0                     # local radius 100 -> label radius (+ a little to cover the green edge)
        $g.ScaleTransform($(if ($NoMirror) { $k } else { -$k }), $k)

        # label disc: radial gradient + fine rings
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddEllipse(-100, -100, 200, 200)
        $grad = New-Object System.Drawing.Drawing2D.PathGradientBrush($path)
        $grad.CenterColor = $bg; $grad.SurroundColors = [System.Drawing.Color[]]@($bg2); $grad.FocusScales = New-Object System.Drawing.PointF(0.55, 0.55)
        $g.FillEllipse($grad, -100, -100, 200, 200)
        $ring = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(110, $ink), 1.2)
        $g.DrawEllipse($ring, -93, -93, 186, 186)
        $g.DrawEllipse($ring, -60, -60, 120, 120)

        Draw-Motif $g $rec.Motif $ink $accent

        $inkBrush = New-Object System.Drawing.SolidBrush($ink)
        $titleFont = New-Object System.Drawing.Font('Georgia', 15, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $smallFont = New-Object System.Drawing.Font('Arial', 9, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        Draw-ArcText $g $rec.Title $titleFont $inkBrush 76 -90 $true
        Draw-ArcText $g ("VXR RECORDS  -  " + $s.Name + "  -  33 RPM") $smallFont $inkBrush 80 90 $false

        # spindle hole
        $g.FillEllipse((New-Object System.Drawing.SolidBrush((C '#0B0B0B'))), -5, -5, 10, 10)
        $g.Restore($st)
    }
    $g.Dispose()
    $file = Join-Path $out ("Record_" + $rec.File + "_Color.png")
    $canvas.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $canvas.Dispose()
    Write-Output "wrote $file"
}
