# Pack supplied Momonga movement or action art with a consistent RGBA scale and foot anchor.
param([string]$AssetDirectory = (Join-Path $PSScriptRoot '..\assets\momonga'), [switch]$ActionsOnly, [switch]$DizzyOnly, [switch]$WallOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'SpriteAtlasPacker.cs') -ReferencedAssemblies System.Drawing
$manifestPath = Join-Path $AssetDirectory 'animations.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.frameWidth -ne 128 -or $manifest.frameHeight -ne 128) { throw 'Expected the 128px Momonga atlas format.' }
if ($WallOnly) {
    foreach ($action in @(
        @{ Source='wall-bonk.png'; Output='momonga_wall_bonk.png'; Columns=3; Rows=2; Count=6; Impact=$true },
        @{ Source='wall-fall.png'; Output='wall-fall.clip.png'; Columns=4; Rows=1; Count=4; Impact=$false },
        @{ Source='back-land.png'; Output='back-land.clip.png'; Columns=4; Rows=1; Count=4; Impact=$false },
        # The poses are unevenly spaced. Split at the transparent gutters.
        @{ Source='get-up.png'; Output='get-up.clip.png'; Columns=5; Rows=1; Count=5; Impact=$false; Edges=[int[]]@(0,444,897,1321,1732,2172) }
    )) {
        $strip = New-Object System.Drawing.Bitmap ($action.Count * 128),128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $source = Join-Path (Join-Path $AssetDirectory 'source') $action.Source
            # Keep the broad tail inside its cell while bringing the face to the fixed collision boundary.
            [PetAtlasPacker]::Pack($strip, $source, $action.Columns, $action.Rows, 0, [int[]](0..($action.Count - 1)), 90, $action.Impact, $action.Edges)
            $strip.Save((Join-Path $AssetDirectory $action.Output), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $strip.Dispose() }
    }
    [ordered]@{ animations=[ordered]@{
        wall_fall=[ordered]@{ sheet='wall-fall.clip.png'; frameCount=4; frameDuration=.1; loop=$false }
        wall_back_land=[ordered]@{ sheet='back-land.clip.png'; frameCount=4; frameDuration=.1; loop=$false }
        wall_get_up=[ordered]@{ sheet='get-up.clip.png'; frameCount=5; frameDuration=.1; loop=$false }
    }} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $AssetDirectory 'wall.animation.json') -Encoding UTF8
    return
}
if ($DizzyOnly) {
    foreach ($action in @(
        @{ Source='dizzy.png'; Output='momonga_dizzy.png'; Columns=3; Rows=2; Count=6 },
        @{ Source='dizzy-alt.png'; Output='dizzy-alt.clip.png'; Columns=3; Rows=2; Count=6 },
        @{ Source='dizzy-recovery.png'; Output='momonga_dizzy_recovery.png'; Columns=4; Rows=1; Count=4 }
    )) {
        $strip = New-Object System.Drawing.Bitmap ($action.Count * 128),128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $source = Join-Path (Join-Path $AssetDirectory 'source') $action.Source
            [PetAtlasPacker]::Pack($strip, $source, $action.Columns, $action.Rows, 0, [int[]](0..($action.Count - 1)), 114)
            $strip.Save((Join-Path $AssetDirectory $action.Output), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $strip.Dispose() }
    }
    [ordered]@{ animations=[ordered]@{
        DizzyAlternate=[ordered]@{ sheet='dizzy-alt.clip.png'; frameCount=6; frameDuration=.1; loop=$true }
    }} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $AssetDirectory 'dizzy.animation.json') -Encoding UTF8
    return
}
$manifest.animations.PSObject.Properties.Remove('WindowDrop')
if ($ActionsOnly) {
    foreach ($action in @(
        @{ Source='drop.png'; Output='momonga_dropdown.png'; Columns=3; Rows=1; Count=3 },
        @{ Source='grab.png'; Output='momonga_grabbed.png'; Columns=3; Rows=2; Count=6 },
        @{ Source='release.png'; Output='momonga_release.png'; Columns=3; Rows=1; Count=3 }
    )) {
        $strip = New-Object System.Drawing.Bitmap ($action.Count * 128),128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $source = Join-Path (Join-Path $AssetDirectory 'source') $action.Source
            [PetAtlasPacker]::Pack($strip, $source, $action.Columns, $action.Rows, 0, [int[]](0..($action.Count - 1)), 114)
            $strip.Save((Join-Path $AssetDirectory $action.Output), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $strip.Dispose() }
    }
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
    return
}
$definitions = @(
    @{ Id='Idle'; File='idle.png'; Columns=4; Rows=1; Count=4; Duration=.125; Loop=$true },
    @{ Id='Walk'; File='walk.png'; Columns=3; Rows=2; Count=6; Duration=.1; Loop=$true },
    @{ Id='Run'; File='run.png'; Columns=4; Rows=2; Count=8; Duration=1.0/12; Loop=$true },
    @{ Id='Jump'; File='jump.png'; Columns=4; Rows=1; Count=4; Duration=.1; Loop=$false },
    @{ Id='Fall'; File='fall.png'; Columns=4; Rows=1; Count=4; Duration=.1; Loop=$false },
    @{ Id='Land'; File='land.png'; Columns=3; Rows=1; Count=3; Duration=1.0/12; Loop=$false },
    @{ Id='Sit'; File='sit.png'; Columns=4; Rows=1; Count=4; Duration=.1; Loop=$true },
    @{ Id='Sleep'; File='sleep.png'; Columns=4; Rows=1; Count=4; Duration=.125; Loop=$true },
    @{ Id='React'; File='react.png'; Columns=4; Rows=1; Count=4; Duration=.1; Loop=$false }
)
$atlas = New-Object System.Drawing.Bitmap 1024,($definitions.Count * 128),([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    for ($row = 0; $row -lt $definitions.Count; $row++) {
        $def = $definitions[$row]
        $source = Join-Path (Join-Path $AssetDirectory 'source') $def.File
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing source sprite: $source" }
        [PetAtlasPacker]::Pack($atlas, $source, $def.Columns, $def.Rows, $row, [int[]](0..($def.Count - 1)), 114)
        $clip = [pscustomobject]@{
            sheet='movement.clip.png'; row=$row; startFrame=0; frameCount=$def.Count
            frameDuration=$def.Duration; loop=$def.Loop; offsetX=0; offsetY=0
        }
        $manifest.animations | Add-Member -NotePropertyName $def.Id -NotePropertyValue $clip -Force
    }
    $atlas.Save((Join-Path $AssetDirectory 'movement.clip.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
} finally { $atlas.Dispose() }
