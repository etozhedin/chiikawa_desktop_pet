# Pack the side-climbing cycle separately from the ledge and pull-up poses.
param([string]$AssetDirectory = (Join-Path $PSScriptRoot '..\assets\momonga'), [switch]$SideOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'SpriteAtlasPacker.cs') -ReferencedAssemblies System.Drawing
if (!$SideOnly) {
$sourcePath = Join-Path $AssetDirectory 'source\corner.png'
$source = New-Object System.Drawing.Bitmap $sourcePath
$strip = New-Object System.Drawing.Bitmap 512,128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    if ($source.Width -ne 2172 -or $source.Height -ne 724) { throw 'Expected the supplied four-frame 2172x724 climb sheet.' }
    $bounds = for ($i = 0; $i -lt 4; $i++) {
        [PetAtlasPacker]::Bounds($source, [Drawing.Rectangle]::FromLTRB($i * 543, 0, ($i + 1) * 543, 724))
    }
    $maxWidth = ($bounds | Measure-Object -Property Width -Maximum).Maximum
    $maxHeight = ($bounds | Measure-Object -Property Height -Maximum).Maximum
    $scale = [Math]::Min(114.0 / $maxWidth, 110.0 / $maxHeight)
    # These are the inner corners below the gripping paws in the original source coordinates.
    $sourceContacts = @(@{ X=417; Y=421 }, @{ X=846; Y=411 }, @{ X=1377; Y=411 })
    $contacts = for ($i = 0; $i -lt 3; $i++) {
        $pose = $bounds[$i]
        $x = 64 - [int][Math]::Floor([Math]::Round($pose.Width * $scale) / 2)
        $y = 120 - [int][Math]::Round($pose.Height * $scale)
        [ordered]@{
            x=[Math]::Round($x + ($sourceContacts[$i].X - $pose.Left) * $scale, 3)
            y=[Math]::Round($y + ($sourceContacts[$i].Y - $pose.Top) * $scale, 3)
        }
    }
    # The final standing pose places its foot anchor at the physics engine's inside-corner position.
    $contacts += [ordered]@{ x=64 - 128 * .35; y=120 }
    [PetAtlasPacker]::Pack($strip, $sourcePath, 4, 1, 0, [int[]](0..3), 114)
    $strip.Save((Join-Path $AssetDirectory 'climb.clip.png'), [Drawing.Imaging.ImageFormat]::Png)
    function Clip([int]$Start, [int]$Count, [double]$Duration, [bool]$Loop) {
        [ordered]@{
            sheet='climb.clip.png'; startFrame=$Start; frameCount=$Count; frameDuration=$Duration; loop=$Loop
            contactAnchors=@($contacts[$Start..($Start + $Count - 1)])
        }
    }
    $manifest = [ordered]@{ animations=[ordered]@{
        HangOnLedge=(Clip 0 1 .1 $true)
        PullUp=(Clip 1 3 .2 $false)
    }}
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $AssetDirectory 'corner.animation.json') -Encoding UTF8
} finally { $source.Dispose(); $strip.Dispose() }
}

$sourcePath = Join-Path $AssetDirectory 'source\climb.png'
$source = New-Object System.Drawing.Bitmap $sourcePath
$strip = New-Object System.Drawing.Bitmap 768,128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    if ($source.Width -ne 1536 -or $source.Height -ne 1024) { throw 'Expected the supplied six-frame 1536x1024 side-climbing sheet.' }
    $bounds = for ($i = 0; $i -lt 6; $i++) {
        $column = $i % 3; $row = [int][Math]::Floor($i / 3)
        [PetAtlasPacker]::Bounds($source, [Drawing.Rectangle]::new($column * 512, $row * 512, 512, 512))
    }
    $maxWidth = ($bounds | Measure-Object -Property Width -Maximum).Maximum
    $maxHeight = ($bounds | Measure-Object -Property Height -Maximum).Maximum
    $scale = [Math]::Min(114.0 / $maxWidth, 110.0 / $maxHeight)
    # Keep the existing vertical hand motion, but place the wall at the lower foot.
    # The tail extends below the foot, so a bottom-of-silhouette crop would select the tail instead.
    $sourceHandY = @(232,207,236,764,731,755)
    $footRegions = @(
        [Drawing.Rectangle]::FromLTRB(235,410,300,449),
        [Drawing.Rectangle]::FromLTRB(738,408,810,445),
        [Drawing.Rectangle]::FromLTRB(1258,380,1330,419),
        [Drawing.Rectangle]::FromLTRB(250,900,315,940),
        [Drawing.Rectangle]::FromLTRB(745,907,820,949),
        [Drawing.Rectangle]::FromLTRB(1245,908,1340,949)
    )
    $contacts = for ($i = 0; $i -lt 6; $i++) {
        $pose = $bounds[$i]
        $foot = [PetAtlasPacker]::Bounds($source, $footRegions[$i])
        $x = 64 - [int][Math]::Floor([Math]::Round($pose.Width * $scale) / 2)
        $y = 120 - [int][Math]::Round($pose.Height * $scale)
        [ordered]@{
            # A small overlap absorbs filtering and physical-pixel rounding on either window side.
            x=[Math]::Round($x + ($foot.Right - $pose.Left) * $scale - 1.25, 3)
            y=[Math]::Round($y + ($sourceHandY[$i] - $pose.Top) * $scale, 3)
        }
    }
    [PetAtlasPacker]::Pack($strip, $sourcePath, 3, 2, 0, [int[]](0..5), 114)
    $strip.Save((Join-Path $AssetDirectory 'momonga_climb.png'), [Drawing.Imaging.ImageFormat]::Png)
    $clip = [ordered]@{
        sheet='momonga_climb.png'; frameCount=6; frameDuration=.1; loop=$true
        climbCycleDistance=30; contactAnchors=@($contacts)
    }
    [ordered]@{ animations=[ordered]@{ Climb=$clip; ClimbUp=$clip; ClimbDown=$clip } } |
        ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $AssetDirectory 'climb.animation.json') -Encoding UTF8
} finally { $source.Dispose(); $strip.Dispose() }
