# Development-only fallback art. Run with Windows PowerShell (System.Drawing is part of .NET Framework).
# This does not produce production Chiikawa artwork. Do not run over supplied final sprites.
param([string]$OutputRoot = (Join-Path $PSScriptRoot '..\assets'), [switch]$Force)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$states = @('Idle','Walk','Run','Jump','Fall','Land','Sit','Sleep','React','Dragged')
$outline = [System.Drawing.Color]::FromArgb(255,78,58,44)
function Ellipse($g,$fill,$pen,[float]$x,[float]$y,[float]$w,[float]$h) {
    $brush = New-Object System.Drawing.SolidBrush($fill)
    $g.FillEllipse($brush,$x,$y,$w,$h)
    if ($pen) { $g.DrawEllipse($pen,$x,$y,$w,$h) }
    $brush.Dispose()
}
foreach ($name in @('usagi','momonga')) {
    $dir = Join-Path $OutputRoot $name
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $sheetPath = Join-Path $dir 'sprites.png'
    if ((Test-Path $sheetPath) -and !$Force) { throw "Refusing to replace $sheetPath without -Force." }
    $sheet = New-Object System.Drawing.Bitmap(512,1280,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($sheet)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = 'AntiAlias'
    $pen = New-Object System.Drawing.Pen($outline,2.6)
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $fill = if ($name -eq 'usagi') { [System.Drawing.Color]::FromArgb(255,255,232,144) } else { [System.Drawing.Color]::FromArgb(255,251,250,246) }
    $pink = [System.Drawing.Color]::FromArgb(255,246,161,153)
    $tail = [System.Drawing.Color]::FromArgb(255,175,196,210)
    for ($row=0;$row -lt 10;$row++) {
        $state = $states[$row]
        for ($frame=0;$frame -lt 4;$frame++) {
            $saved = $g.Save(); $g.TranslateTransform($frame*128,$row*128)
            $bob = if ($state -in @('Walk','Run','React')) { @(0,-2,0,1)[$frame] } else { @(0,0,-1,0)[$frame] }
            $sleep = $state -eq 'Sleep'; $sit = $state -in @('Sit','Sleep','Land')
            if ($name -eq 'momonga') {
                Ellipse $g $tail $pen 77 (67+$bob) 43 42
                Ellipse $g $fill $null 83 (73+$bob) 28 26
                Ellipse $g $fill $pen 22 (35+$bob) 27 26
                Ellipse $g $fill $pen 77 (35+$bob) 27 26
                Ellipse $g $pink $null 29 (42+$bob) 12 11
                Ellipse $g $pink $null 84 (42+$bob) 12 11
            } else {
                $ear = if ($state -eq 'Dragged') { 8 } elseif ($sleep) { 19 } else { 0 }
                Ellipse $g $fill $pen 37 (12+$bob+$ear) 20 (54-$ear)
                Ellipse $g $fill $pen 68 (9+$bob+$ear) 20 (57-$ear)
                Ellipse $g $pink $null 44 (21+$bob+$ear) 6 (29-$ear/2)
                Ellipse $g $pink $null 75 (18+$bob+$ear) 6 (32-$ear/2)
                Ellipse $g $fill $pen 91 88 15 16
            }
            $footShift = if ($state -in @('Walk','Run')) { @(-3,1,3,1)[$frame] } else { 0 }
            Ellipse $g $fill $pen (42-$footShift) 107 19 12
            Ellipse $g $fill $pen (68+$footShift) 107 19 12
            $bodyTop = if ($sit) { 65 } else { 51 }
            Ellipse $g $fill $pen 29 ($bodyTop+$bob) 69 (61-($bodyTop-51))
            if ($state -in @('Fall','Jump','React','Dragged')) {
                Ellipse $g $fill $pen 16 (66+$bob) 23 14
                Ellipse $g $fill $pen 89 (66+$bob) 23 14
            } else {
                Ellipse $g $fill $pen 29 (85+$bob) 15 20
                Ellipse $g $fill $pen 84 (85+$bob) 15 20
            }
            $faceY = if ($sit) { 77+$bob } else { 70+$bob }
            if ($sleep -or ($state -eq 'Idle' -and $frame -eq 3)) {
                $g.DrawArc($pen,43,$faceY,10,6,0,160)
                $g.DrawArc($pen,74,$faceY,10,6,0,160)
            } else {
                $eyeSize = if ($name -eq 'momonga') { 8 } else { 5 }
                Ellipse $g $outline $null 46 $faceY $eyeSize ($eyeSize+1)
                Ellipse $g $outline $null 76 $faceY $eyeSize ($eyeSize+1)
                if ($name -eq 'momonga') {
                    Ellipse $g ([System.Drawing.Color]::White) $null 48 ($faceY+1) 3 3
                    Ellipse $g ([System.Drawing.Color]::White) $null 78 ($faceY+1) 3 3
                }
            }
            Ellipse $g $pink $null 36 ($faceY+10) 13 7
            Ellipse $g $pink $null 83 ($faceY+10) 13 7
            Ellipse $g $outline $null 62 ($faceY+9) 4 3
            $g.DrawArc($pen,56,($faceY+11),8,7,0,160)
            $g.DrawArc($pen,64,($faceY+11),8,7,20,160)
            if ($state -in @('React','Run') -and $frame % 2 -eq 0) { Ellipse $g $pink $pen 60 ($faceY+17) 9 8 }
            $g.Restore($saved)
        }
    }
    $sheet.Save($sheetPath,[System.Drawing.Imaging.ImageFormat]::Png)
    $animations = [ordered]@{}
    for ($i=0;$i -lt $states.Count;$i++) {
        $animations[$states[$i]] = [ordered]@{ row=$i; startFrame=0; frameCount=4; frameDuration=0.1; loop=($states[$i] -notin @('Jump','Land','React')); offsetX=0; offsetY=0 }
    }
    $manifest = [ordered]@{ sheet='sprites.png'; frameWidth=128; frameHeight=128; anchorX=64; anchorY=120; displayHeight=110; animations=$animations }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $dir 'animations.json') -Encoding UTF8
    if ($name -eq 'usagi') {
        $iconBitmap = New-Object System.Drawing.Bitmap(32,32)
        $ig = [System.Drawing.Graphics]::FromImage($iconBitmap)
        $ig.Clear([System.Drawing.Color]::Transparent)
        $ig.DrawImage($sheet,(New-Object System.Drawing.Rectangle(0,0,32,32)),0,0,128,128,[System.Drawing.GraphicsUnit]::Pixel)
        $icon = [System.Drawing.Icon]::FromHandle($iconBitmap.GetHicon())
        $stream = [System.IO.File]::Create((Join-Path $OutputRoot 'app.ico'))
        $icon.Save($stream); $stream.Dispose(); $icon.Dispose(); $ig.Dispose(); $iconBitmap.Dispose()
    }
    $g.Dispose(); $pen.Dispose(); $sheet.Dispose()
}
Write-Host 'Temporary sprites created. Original-style production artwork is still required.'
