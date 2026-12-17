# Temporary video-cookie preset scoped to the separate test copy.
function Assert-PlainPath([string]$path) {
    if (Test-Path -LiteralPath $path) {
        if ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing reparse point: $path"
        }
    }
}
function Restore-KeplerVideo([string]$root) {
    $config=Join-Path $root 'config'
    $snapshot=Join-Path $config '.kepler-alpha10-video'
    Assert-PlainPath $config
    Assert-PlainPath $snapshot
    if (!(Test-Path -LiteralPath $snapshot)) { return }
    # No file is changed before ready is written.
    if (!(Test-Path -LiteralPath (Join-Path $snapshot 'ready') -PathType Leaf)) {
        throw "Incomplete video backup: $snapshot. No preset writes should have occurred. Inspect before removing."
    }
    foreach ($name in @('video.json','video.json.backup')) {
        $target=Join-Path $config $name
        $saved=Join-Path $snapshot $name
        $absent=Join-Path $snapshot ($name+'.absent')
        Assert-PlainPath $target
        Assert-PlainPath $saved
        Assert-PlainPath $absent
        if ((Test-Path -LiteralPath $saved -PathType Leaf) -and !(Test-Path -LiteralPath $absent)) {
            Copy-Item -LiteralPath $saved -Destination $target -Force
        } elseif ((Test-Path -LiteralPath $absent -PathType Leaf) -and !(Test-Path -LiteralPath $saved)) {
            if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force }
        } else { throw "Missing or ambiguous preset backup: $name" }
    }
    # Remove only our known snapshot files; no recursive deletion.
    foreach ($name in @('video.json','video.json.backup','video.json.absent','video.json.backup.absent','ready')) {
        $file=Join-Path $snapshot $name
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
    }
    Remove-Item -LiteralPath $snapshot
}
function Set-KeplerVideo([string]$root,[string]$preset,[bool]$fsr) {
    if ($preset -notin @('Performance','Balanced','Quality')) { throw 'Unknown graphics preset.' }
    $config=Join-Path $root 'config'
    Assert-PlainPath $config
    $snapshot=Join-Path $config '.kepler-alpha10-video'
    if (Test-Path -LiteralPath $snapshot) { throw 'Leftover video preset backup. Run RESTORE_TEST_COPY.cmd.' }
    if (!(Test-Path -LiteralPath $config)) { New-Item -ItemType Directory -Path $config | Out-Null }
    foreach ($name in @('video.json','video.json.backup')) {
        Assert-PlainPath (Join-Path $config $name)
    }
    # The engine reads .backup first if it exists. Match its precedence.
    $cookies=[ordered]@{}
    foreach ($name in @('video.json.backup','video.json')) {
        $file=Join-Path $config $name
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            $source=Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
            if ($null -eq $source -or $source -isnot [System.Management.Automation.PSCustomObject]) { throw "Unexpected video cookie format: $file" }
            foreach ($prop in $source.PSObject.Properties) { $cookies[$prop.Name]=$prop.Value }
            break
        }
    }
    # Values are JSON-encoded strings inside each CookieItem, not raw numbers.
    $texture=0; $shadow=0; $fog=-1; $water=0; $scale=0.6; $width=1280; $height=720
    if ($preset -eq 'Balanced') { $texture=1; $scale=0.8 }
    if ($preset -eq 'Quality') { $texture=2; $shadow=1; $fog=0; $water=1; $scale=1.0; $width=1920; $height=1080 }
    $mode=if ($fsr -and $scale -lt 1.0) { 2 } else { 0 }
    $values=[ordered]@{
        'texture.quality'=$texture; 'shadow.quality'=$shadow; 'volumetricfog.quality'=$fog; 'water.quality'=$water
        'render.scale'=$scale; 'upscaler.mode'=$mode; 'upscaler.fsr1_sharpness'=0.25
        'aa.mode'=0; 'postprocess.split'=$true; 'postprocess.ao'=-1; 'postprocess.dof'=-1
        'postprocess.ssr'=-1; 'postprocess.motionblur'=-1; 'postprocess.bloom'=$false
        'defaultreswidth'=$width; 'defaultresheight'=$height; 'borderless'=$false; 'fullscreen'=$false; 'vsync'=$false
    }
    # Without a stored native MSAA enum the engine defaults to NONE; launch adds -msaa 0.
    $cookies.Remove('aaquality')
    foreach ($key in $values.Keys) {
        $cookies[$key]=[ordered]@{Value=(ConvertTo-Json -InputObject $values[$key] -Compress);Timeout=-1;DeleteAt=0}
    }
    $json=ConvertTo-Json -InputObject $cookies -Depth 20
    New-Item -ItemType Directory -Path $snapshot | Out-Null
    foreach ($name in @('video.json','video.json.backup')) {
        $file=Join-Path $config $name
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            Copy-Item -LiteralPath $file -Destination (Join-Path $snapshot $name)
        } else { New-Item -ItemType File -Path (Join-Path $snapshot ($name+'.absent')) | Out-Null }
    }
    New-Item -ItemType File -Path (Join-Path $snapshot 'ready') | Out-Null
    try {
        foreach ($name in @('video.json','video.json.backup')) {
            [IO.File]::WriteAllText((Join-Path $config $name),$json,[Text.UTF8Encoding]::new($false))
        }
    } catch { Restore-KeplerVideo $root; throw }
}
