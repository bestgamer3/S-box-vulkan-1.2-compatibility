# Windows PowerShell host-only fixture; no game files touched.
$ErrorActionPreference='Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'Video-Preset.ps1')
$temp=Join-Path ([IO.Path]::GetTempPath()) ('KeplerVideoTest-'+[Guid]::NewGuid())
New-Item -ItemType Directory -Path (Join-Path $temp 'config') | Out-Null
try {
    $file=Join-Path $temp 'config\video.json'
    $backup=$file+'.backup'
    [IO.File]::WriteAllText($file,'{"user.key":{"Value":"42","Timeout":-1,"DeleteAt":0}}')
    [IO.File]::WriteAllText($backup,'{"user.key":{"Value":"43","Timeout":-1,"DeleteAt":0}}')
    $hash=(Get-FileHash $file).Hash; $backHash=(Get-FileHash $backup).Hash
    foreach ($preset in @('Performance','Balanced','Quality')) {
        Set-KeplerVideo $temp $preset $true
        $data=Get-Content $file -Raw | ConvertFrom-Json
        if ($data.'user.key'.Value -ne '43') { throw 'Backup precedence failed' }
        $expected=if ($preset -eq 'Performance') { 0.6 } elseif ($preset -eq 'Balanced') { 0.8 } else { 1.0 }
        if (($data.'render.scale'.Value | ConvertFrom-Json) -ne $expected) { throw 'Wrong render scale' }
        if ($data.'aa.mode'.Value -ne '0') { throw 'Wrong AA mode' }
        Restore-KeplerVideo $temp
        if ((Get-FileHash $file).Hash -ne $hash -or (Get-FileHash $backup).Hash -ne $backHash) { throw 'Restore changed original cookie bytes' }
        Write-Host "PASS: $preset cookie schema, backup precedence, restore"
    }
    Remove-Item $backup
    Set-KeplerVideo $temp Performance $false
    Restore-KeplerVideo $temp
    if (Test-Path $backup) { throw 'Originally absent backup not restored' }
    if ((Get-FileHash $file).Hash -ne $hash) { throw 'Main cookie not restored' }
    Write-Host 'PASS: restore originally absent backup'
} finally { Remove-Item -LiteralPath $temp -Recurse -Force }
