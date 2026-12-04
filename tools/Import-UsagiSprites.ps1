# Deterministic texture packing only: preserves supplied RGBA artwork, crops transparent
# padding, applies one uniform scale per clip and aligns every frame to a common foot anchor.
param([string]$AssetDirectory = (Join-Path $PSScriptRoot '..\assets\usagi'), [switch]$ActionsOnly, [switch]$ClimbV2Only,
    [switch]$GrabAlternateOnly, [switch]$WallBonkOnly, [switch]$MotionOnly, [switch]$ClimbOnly,
    [switch]$GrabShakeOnly, [switch]$GrabAlternateShakeOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'SpriteAtlasPacker.cs') -ReferencedAssemblies System.Drawing
$sourceDirectory = Join-Path $AssetDirectory 'source'
function Source([string]$name) {
    $path = Join-Path $sourceDirectory $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing source sprite: $path" }
    return (Get-Item -LiteralPath $path).FullName
}
if ($MotionOnly) {
    foreach ($action in @(
        @{ Source='window-drop.png'; Output='window-drop.clip.png'; Frames=4; ColumnEdges=$null },
        @{ Source='tumble.png'; Output='tumble.clip.png'; Frames=4; ColumnEdges=[int[]]@(0,501,1013,1563,2172) },
        @{ Source='get-up.png'; Output='get-up.clip.png'; Frames=5; ColumnEdges=$null }
    )) {
        $count = $action.Frames
        $strip = New-Object System.Drawing.Bitmap ($count * 128),128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            [PetAtlasPacker]::Pack($strip, (Source $action.Source), $count, 1, 0, [int[]](0..($count - 1)), 104, $false, $action.ColumnEdges)
            $strip.Save((Join-Path $AssetDirectory $action.Output), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $strip.Dispose() }
    }
    return
}
if ($WallBonkOnly) {
    $strip = New-Object System.Drawing.Bitmap 768,128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        [PetAtlasPacker]::Pack($strip, (Source 'wall-bonk.png'), 3, 2, 0, [int[]](0..5), 104, $true)
        $strip.Save((Join-Path $AssetDirectory 'usagi_wall_bonk.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $strip.Dispose() }
    return
}
if ($GrabAlternateOnly -or $GrabShakeOnly -or $GrabAlternateShakeOnly) {
    $name = if ($GrabAlternateShakeOnly) { 'grab-alt-shake' } elseif ($GrabShakeOnly) { 'grab-shake' } else { 'grab-alt' }
    $strip = New-Object System.Drawing.Bitmap 768,128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        [PetAtlasPacker]::Pack($strip, (Source "$name.png"), 3, 2, 0, [int[]](0..5), 104)
        $strip.Save((Join-Path $AssetDirectory "$name.clip.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $strip.Dispose() }
    return
}
if ($ClimbV2Only) {
    $strip = New-Object System.Drawing.Bitmap 512,128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        [PetAtlasPacker]::PackClimbCycle($strip, (Source 'climb-v2.png'))
        $strip.Save((Join-Path $AssetDirectory 'climb-v2.clip.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $strip.Dispose() }
    return
}
if ($ActionsOnly -or $ClimbOnly) {
    $actions = @(
        @{ suffix='climb'; source='climb.png'; cols=3; rows=2; alignClimbFoot=$true },
        @{ suffix='hang'; source='hang.png'; cols=4; rows=1 },
        @{ suffix='pullup'; source='pull-up.png'; cols=4; rows=1 },
        @{ suffix='dropdown'; source='ledge-drop.png'; cols=3; rows=1 },
        @{ suffix='grabbed'; source='grab.png'; cols=3; rows=2 },
        @{ suffix='release'; source='release.png'; cols=3; rows=1 },
        @{ suffix='dizzy'; source='dizzy.png'; cols=3; rows=2 },
        @{ suffix='dizzy_recovery'; source='dizzy-recovery.png'; cols=4; rows=1 }
    )
    if ($ClimbOnly) { $actions = @($actions[0]) }
    $packed = [Collections.Generic.List[object]]::new()
    try {
        foreach ($def in $actions) {
            $count = $def.cols * $def.rows
            $sheet = New-Object System.Drawing.Bitmap ($count * 128),128,([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $entry = @{ File = 'usagi_' + $def.suffix + '.png'; Sheet = $sheet; Summary = '' }
            $packed.Add($entry)
            # Wider action poses have room to lean without shrinking the entire animation.
            $entry.Summary = [PetAtlasPacker]::Pack($sheet, (Source $def.source), $def.cols, $def.rows, 0, [int[]](0..($count - 1)), 104, $false, $null, [bool]$def.alignClimbFoot)
        }
        $packed | ForEach-Object {
            $_.Sheet.Save((Join-Path $AssetDirectory $_.File), [System.Drawing.Imaging.ImageFormat]::Png)
            Write-Host ($_.Summary + ' -> ' + $_.File)
        }
    } finally {
        $packed | ForEach-Object { $_.Sheet.Dispose() }
    }
    return
}
$atlas = New-Object System.Drawing.Bitmap(1024,1280,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$definitions = @(
    @{ state='Idle'; source='idle.png'; cols=4; rows=1; frames=0..3; fps=8; loop=$true },
    @{ state='Walk'; source='run.png'; cols=4; rows=2; frames=0..7; fps=8; loop=$true },
    @{ state='Run'; source='run.png'; cols=4; rows=2; frames=0..7; fps=12; loop=$true },
    @{ state='Jump'; source='jump.png'; cols=4; rows=1; frames=0..3; fps=10; loop=$false },
    @{ state='Fall'; source='fall.png'; cols=3; rows=1; frames=0..2; fps=8; loop=$true },
    @{ state='Land'; source='land.png'; cols=3; rows=1; frames=0..2; fps=12; loop=$false },
    @{ state='Sit'; source='sit.png'; cols=4; rows=1; frames=0..3; fps=10; loop=$false },
    @{ state='Sleep'; source='sleep.png'; cols=4; rows=1; frames=0..3; fps=8; loop=$true },
    @{ state='React'; source='react.png'; cols=4; rows=1; frames=0..3; fps=10; loop=$false },
    @{ state='Dragged'; source='fall.png'; cols=3; rows=1; frames=@(2); fps=10; loop=$false }
)
$clips = [ordered]@{}; $report = @()
try {
    for ($i=0;$i -lt $definitions.Count;$i++) {
        $def=$definitions[$i]
        $report += [PetAtlasPacker]::Pack($atlas,(Source $def.source),$def.cols,$def.rows,$i,[int[]]$def.frames)
        $clips[$def.state]=[ordered]@{ row=$i; startFrame=0; frameCount=$def.frames.Count; frameDuration=1.0/$def.fps; loop=$def.loop; offsetX=0; offsetY=0 }
    }
    $atlas.Save((Join-Path $AssetDirectory 'sprites.png'),[System.Drawing.Imaging.ImageFormat]::Png)
    $manifest=[ordered]@{ sheet='sprites.png'; frameWidth=128; frameHeight=128; anchorX=64; anchorY=120; displayHeight=110; fallbacks=@{ Grabbed='Fall' }; animations=$clips }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $AssetDirectory 'animations.json') -Encoding UTF8
    $report | Set-Content -LiteralPath (Join-Path $AssetDirectory 'import-report.txt')
    $report
} finally { $atlas.Dispose() }
Write-Host 'Imported supplied Usagi artwork. Walk reuses Run at 8 FPS; Dragged holds the last Fall frame.'
