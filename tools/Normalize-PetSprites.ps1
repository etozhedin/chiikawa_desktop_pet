# Repack the supplied drawings, then match head scale across the built-in animations.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'

function Import-Sheets([string]$Script, [string]$Mode = '') {
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot $Script))
    if ($Mode) { $arguments += $Mode }
    & powershell.exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "Failed to repack $Script $Mode" }
}

Import-Sheets 'Import-UsagiSprites.ps1'
foreach ($mode in '-ActionsOnly','-GrabAlternateOnly','-GrabShakeOnly','-GrabAlternateShakeOnly','-WallBonkOnly','-MotionOnly') {
    Import-Sheets 'Import-UsagiSprites.ps1' $mode
}
Import-Sheets 'Import-MomongaSprites.ps1'
foreach ($mode in '-ActionsOnly','-DizzyOnly','-WallOnly') {
    Import-Sheets 'Import-MomongaSprites.ps1' $mode
}
Import-Sheets 'Import-MomongaClimb.ps1'

Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'SpriteAtlasPacker.cs') -ReferencedAssemblies System.Drawing

$assetRoot = Join-Path $PSScriptRoot '..\assets'
$measurements = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'PetHeadMeasurements.json') -Raw | ConvertFrom-Json
$frameSize = 128
$attributes = [Drawing.Imaging.ImageAttributes]::new()
$attributes.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)

function Save-CornerAlias([Drawing.Bitmap]$Atlas, [int]$Start, [int]$Count, [string]$Path) {
    $rectangle = [Drawing.Rectangle]::new($Start * $frameSize, 0, $Count * $frameSize, $frameSize)
    $strip = $Atlas.Clone($rectangle, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try { $strip.Save($Path, [Drawing.Imaging.ImageFormat]::Png) }
    finally { $strip.Dispose() }
}

try {
    foreach ($character in $measurements.PSObject.Properties) {
        $directory = Join-Path $assetRoot $character.Name
        $climb = Get-Content -LiteralPath (Join-Path $directory 'climb.animation.json') -Raw | ConvertFrom-Json
        $corner = if ($character.Name -eq 'momonga') {
            Get-Content -LiteralPath (Join-Path $directory 'corner.animation.json') -Raw | ConvertFrom-Json
        }
        $frames = 0
        $limited = 0
        foreach ($sheet in $character.Value.PSObject.Properties) {
            $path = Join-Path $directory $sheet.Name
            $source = [Drawing.Bitmap]::new($path)
            $output = [Drawing.Bitmap]::new($source.Width, $source.Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $graphics = [Drawing.Graphics]::FromImage($output)
                try {
                    $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
                    $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                    $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                    for ($row = 0; $row -lt $sheet.Value.Count; $row++) {
                        $targets, $widths = $sheet.Value[$row]
                        for ($frame = 0; $frame -lt $widths.Count; $frame++) {
                            $cell = [Drawing.Rectangle]::new($frame * $frameSize, $row * $frameSize, $frameSize, $frameSize)
                            $bounds = [PetAtlasPacker]::Bounds($source, $cell)
                            $targetWidth = if ($targets -is [array]) { $targets[$frame] } else { $targets }
                            $requested = $targetWidth / $widths[$frame]
                            # Use the actual attachment point as the scaling origin on wall/ledge poses.
                            $x = 64; $y = 120
                            switch ($sheet.Name) {
                                'usagi_climb.png' { $x = $climb.animations.Climb.climbGripX }
                                'momonga_climb.png' {
                                    $point = $climb.animations.Climb.contactAnchors[$frame]
                                    $x = $point.x; $y = $point.y
                                }
                                'climb.clip.png' {
                                    if ($frame -lt 3) {
                                        $anchors = @($corner.animations.HangOnLedge.contactAnchors) + @($corner.animations.PullUp.contactAnchors)
                                        $x = $anchors[$frame].x; $y = $anchors[$frame].y
                                    }
                                }
                                { $_ -like '*_wall_bonk.png' } { $x = 94 }
                            }
                            $x += $cell.Left; $y += $cell.Top
                            $scale = $requested
                            # Leave the outline inside its cell without changing the contact position.
                            if ($bounds.Left -lt $x) { $scale = [Math]::Min($scale, ($x - $cell.Left) / ($x - $bounds.Left)) }
                            if ($bounds.Right -gt $x) { $scale = [Math]::Min($scale, ($cell.Right - $x) / ($bounds.Right - $x)) }
                            if ($bounds.Top -lt $y) { $scale = [Math]::Min($scale, ($y - $cell.Top) / ($y - $bounds.Top)) }
                            if ($bounds.Bottom -gt $y) { $scale = [Math]::Min($scale, ($cell.Bottom - $y) / ($bounds.Bottom - $y)) }
                            if ($scale -lt $requested - .01) {
                                $limited++
                                Write-Verbose ("${path} row $row frame ${frame}: measured head scales to " + [Math]::Round($widths[$frame] * $scale, 1) + " of $targetWidth px")
                            }
                            $destination = [Drawing.Rectangle]::FromLTRB(
                                [int][Math]::Round($x + ($bounds.Left - $x) * $scale),
                                [int][Math]::Round($y + ($bounds.Top - $y) * $scale),
                                [int][Math]::Round($x + ($bounds.Right - $x) * $scale),
                                [int][Math]::Round($y + ($bounds.Bottom - $y) * $scale))
                            $graphics.DrawImage($source, $destination, $bounds.X, $bounds.Y, $bounds.Width, $bounds.Height,
                                [Drawing.GraphicsUnit]::Pixel, $attributes)
                            $frames++
                        }
                    }
                } finally { $graphics.Dispose(); $source.Dispose() }
                $output.Save($path, [Drawing.Imaging.ImageFormat]::Png)
                if ($character.Name -eq 'momonga' -and $sheet.Name -eq 'climb.clip.png') {
                    # Legacy IDs are still callable by interaction packs and should use the finished poses too.
                    Save-CornerAlias $output 0 1 (Join-Path $directory 'momonga_hang.png')
                    Save-CornerAlias $output 1 3 (Join-Path $directory 'momonga_pullup.png')
                }
            } finally { $output.Dispose() }
        }
        Write-Host ("{0}: {1} frames matched by head scale, {2} limited by cell bounds." -f $character.Name,$frames,$limited)
    }

    # The legacy Dragged row remains in the base atlas for packs that request it directly.
    $momongaDirectory = Join-Path $assetRoot 'momonga'
    $basePath = Join-Path $momongaDirectory 'sprites.png'
    $original = [Drawing.Bitmap]::new($basePath)
    try { $base = [Drawing.Bitmap]::new($original) }
    finally { $original.Dispose() }
    $grab = [Drawing.Bitmap]::new((Join-Path $momongaDirectory 'momonga_grabbed.png'))
    try {
        $graphics = [Drawing.Graphics]::FromImage($base)
        try {
            $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            $region = [Drawing.Rectangle]::new(0, 0, 4 * $frameSize, $frameSize)
            $destination = [Drawing.Rectangle]::new(0, 9 * $frameSize, $region.Width, $region.Height)
            $graphics.DrawImage($grab, $destination, $region, [Drawing.GraphicsUnit]::Pixel)
        } finally { $graphics.Dispose() }
        $base.Save($basePath, [Drawing.Imaging.ImageFormat]::Png)
    } finally { $base.Dispose(); $grab.Dispose() }
} finally { $attributes.Dispose() }

Import-Sheets 'Build-SpritePreview.ps1'
