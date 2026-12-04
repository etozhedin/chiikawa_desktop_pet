$ErrorActionPreference = 'Stop'
$assetRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\assets'))
function Read-PreviewManifest([string]$Name) {
    $directory = Join-Path $assetRoot $Name
    $manifest = Get-Content -LiteralPath (Join-Path $directory 'animations.json') -Raw | ConvertFrom-Json
    $actions = @(
        @{ Id='Climb'; Suffix='climb'; Duration=.10; Loop=$true },
        @{ Id='Hang'; Suffix='hang'; Duration=.16; Loop=$true },
        @{ Id='PullUp'; Suffix='pullup'; Duration=.15; Loop=$false },
        @{ Id='DropDown'; Suffix='dropdown'; Duration=.10; Loop=$false },
        @{ Id='Grabbed'; Suffix='grabbed'; Duration=.075; Loop=$true },
        @{ Id='Release'; Suffix='release'; Duration=.10; Loop=$false },
        @{ Id='Dizzy'; Suffix='dizzy'; Duration=.10; Loop=$true },
        @{ Id='Dizzy Recovery'; Suffix='dizzy_recovery'; Duration=.10; Loop=$false },
        @{ Id='Wall Bonk'; Suffix='wall_bonk'; Duration=.09; Loop=$false }
    )
    foreach ($action in $actions) {
        $file = $Name + '_' + $action.Suffix + '.png'
        $path = Join-Path $directory $file
        if (!(Test-Path -LiteralPath $path)) { continue }
        $png = [IO.File]::ReadAllBytes($path)
        if ($png.Length -lt 24) { continue }
        $width = ([int]$png[16] -shl 24) + ([int]$png[17] -shl 16) + ([int]$png[18] -shl 8) + $png[19]
        $height = ([int]$png[20] -shl 24) + ([int]$png[21] -shl 16) + ([int]$png[22] -shl 8) + $png[23]
        $count = $width / $manifest.frameWidth
        if ($height -ne $manifest.frameHeight -or $width % $manifest.frameWidth -ne 0 -or $count -lt 1 -or $count -gt 32) { continue }
        $clip = @{ sheet=$file; row=0; startFrame=0; frameCount=[int]$count; frameDuration=$action.Duration; loop=$action.Loop }
        $manifest.animations | Add-Member -NotePropertyName $action.Id -NotePropertyValue $clip -Force
    }
    $labels = @{ Climb='Climb'; ClimbUp='Climb Up'; ClimbDown='Climb Down'; HangOnLedge='Hang on Ledge'; PullUp='PullUp'; GrabbedAlternate='Grabbed Alternate'; GrabbedShake='Grab Shake'; GrabbedAlternateShake='Grab Alt Shake'; DizzyAlternate='Dizzy Alternate'; WindowDrop='Window Drop'; wall_tumble='Wall Tumble'; wall_get_up='Wall Get Up'; wall_fall='Wall Fall'; wall_back_land='Back Land' }
    foreach ($file in 'climb.animation.json','corner.animation.json','dizzy.animation.json','grab-alt.animation.json','grab-shake.animation.json','motion.animation.json','wall.animation.json') {
        $path = Join-Path $directory $file
        if (!(Test-Path -LiteralPath $path)) { continue }
        $clips = (Get-Content -LiteralPath $path -Raw | ConvertFrom-Json).animations
        foreach ($entry in $clips.PSObject.Properties) {
            $clip = $entry.Value
            if ($null -eq $clip.row) { $clip | Add-Member -NotePropertyName row -NotePropertyValue 0 -Force }
            if ($null -eq $clip.startFrame) { $clip | Add-Member -NotePropertyName startFrame -NotePropertyValue 0 -Force }
            $manifest.animations | Add-Member -NotePropertyName $labels[$entry.Name] -NotePropertyValue $clip -Force
        }
    }
    $manifest | ConvertTo-Json -Depth 8 -Compress
}
$usagi = Read-PreviewManifest 'usagi'
$momonga = Read-PreviewManifest 'momonga'
$template = @'
<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Chiikawa — animation preview</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f5f1e9;color:#3e342c;font:16px system-ui,sans-serif}main{max-width:1000px;margin:auto;padding:48px 24px}h1{font-size:40px;letter-spacing:-1.5px;margin:0 0 10px}p{color:#76685e;line-height:1.6}small{letter-spacing:2px;font-size:11px}section{display:grid;grid-template-columns:1fr 1fr;gap:24px;margin:32px 0}.card{background:#fffdf8;border:1px solid #ded6c9;border-radius:24px;padding:24px}.stage{height:290px;display:grid;place-items:center;border-radius:16px;background:repeating-conic-gradient(#f0ece5 0% 25%,#faf7f2 0% 50%) 0/24px 24px;overflow:hidden}.stage.dark{background:#25303a}.pet{width:128px;height:128px;transform:scale(1.7);background-repeat:no-repeat}.meta{display:flex;justify-content:space-between;align-items:center;margin-bottom:20px}.meta h2{margin:0;font-size:23px}.tag{font-size:11px;background:#f1eadb;padding:7px 10px;border-radius:20px}button{font:inherit;border:1px solid #d6cbb9;border-radius:9px;background:#fffdf8;color:#493a2d;padding:8px 12px;cursor:pointer}button.active{background:#4a4636;color:white;border-color:#4a4636}.states{display:flex;gap:7px;flex-wrap:wrap;margin-top:20px}.states button{font-size:13px}.controls{display:flex;gap:10px;margin-top:16px}.note{font-size:13px;min-height:40px}@media(max-width:700px){section{grid-template-columns:1fr}h1{font-size:30px}}footer{font-size:13px;line-height:1.8;color:#76685e}
</style><main><small>DESKTOP COMPANIONS / SPRITE REVIEW</small><h1>A little life on your desktop.</h1><p>Check each animation, its transparency and left/right facing. These are the exact packed sprites embedded in the app.</p><section id="cards"></section><footer>Usagi uses your supplied artwork. Walk reuses Run at 8 FPS; Dragged holds a Fall pose. Momonga uses supplied movement, rest, corner-climbing, grab and release artwork.<br>This local preview makes no network requests. Regenerate with <code>tools/Build-SpritePreview.ps1</code>.</footer></main>
<script>
const manifests={usagi:__USAGI__,momonga:__MOMONGA__};
for(const [name,m] of Object.entries(manifests)){
 const card=document.createElement('article');card.className='card';card.innerHTML=`<div class="meta"><h2>${name==='usagi'?'Usagi':'Momonga'}</h2></div><div class="stage"><div class="pet"></div></div><div class="states"></div><div class="controls"><button class="flip">Flip ↔</button><button class="bg">Background</button><button class="replay">Replay</button></div><p class="note"></p>`;
 document.querySelector('#cards').append(card);const pet=card.querySelector('.pet');let selected='Idle',start=performance.now(),flip=false;
 const buttons={};for(const state of Object.keys(m.animations)){const b=document.createElement('button');b.textContent=state;buttons[state]=b;card.querySelector('.states').append(b);b.onclick=()=>select(state)}
 function select(state){selected=state;start=performance.now();Object.entries(buttons).forEach(([s,b])=>b.classList.toggle('active',s===state));const c=m.animations[state];pet.style.backgroundImage=`url('${name}/${c.sheet || m.sheet}')`;pet.style.backgroundPosition=`${-c.startFrame*m.frameWidth}px ${-c.row*m.frameHeight}px`;card.querySelector('.note').textContent=`${c.frameCount} frames · ${(1/c.frameDuration).toFixed(0)} FPS · ${c.loop?'looping':'plays once, then holds'}${name==='usagi'&&state==='Walk'?' · temporary Run reuse':''}`;}
 card.querySelector('.flip').onclick=()=>{flip=!flip;pet.style.transform=`scale(${flip?-1.7:1.7},1.7)`};card.querySelector('.bg').onclick=()=>card.querySelector('.stage').classList.toggle('dark');card.querySelector('.replay').onclick=()=>select(selected);select('Idle');
 setInterval(()=>{const c=m.animations[selected],n=Math.floor((performance.now()-start)/1000/c.frameDuration),frame=c.loop?n%c.frameCount:Math.min(n,c.frameCount-1);pet.style.backgroundPosition=`${-(c.startFrame+frame)*m.frameWidth}px ${-c.row*m.frameHeight}px`},33);
}
</script></html>
'@
$html = $template.Replace('__USAGI__',$usagi).Replace('__MOMONGA__',$momonga)
[IO.File]::WriteAllText((Join-Path $assetRoot 'preview.html'),$html,[Text.UTF8Encoding]::new($false))
Write-Host 'Created assets/preview.html'
