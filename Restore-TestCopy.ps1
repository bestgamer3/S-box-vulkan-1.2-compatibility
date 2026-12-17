$ErrorActionPreference='Stop'
if (Get-Process -Name 'sbox','sbox-dev' -ErrorAction SilentlyContinue) { throw 'Close s&box before restoring.' }
$root=[IO.Path]::GetFullPath((Read-Host 'Path of Alpha 6 test copy').Trim().Trim('"'))
$marker=Join-Path $root '.kepler-alpha6-test-copy'
if (!(Test-Path -LiteralPath $marker -PathType Leaf)) { throw 'Not an Alpha 6 test copy.' }
$expected=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'expected-game-sha256.json') -Raw | ConvertFrom-Json
$expected | Add-Member -NotePropertyName 'bin/win64/managed/Sandbox.Engine.dll' -NotePropertyValue 'BC65B7EC914D7D5087248C3371F3BE18A3902473783C7836082FA2250227E851'
foreach($rel in @('bin/managed/Borealis.Vulkan.dll','bin/win64/managed/Borealis.Vulkan.dll','bin/managed/Sandbox.Engine.dll','bin/win64/managed/Sandbox.Engine.dll')) {
    $target=Join-Path $root $rel
    $suffix=if ($rel.EndsWith('Sandbox.Engine.dll')) { '.alpha9-original' } else { '.alpha6-original' }
    $backup=$target+$suffix
    if (Test-Path -LiteralPath $backup -PathType Leaf) {
        if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $expected.PSObject.Properties[$rel].Value) { throw "Backup hash mismatch: $backup" }
        Copy-Item -LiteralPath $backup -Destination $target -Force
        Remove-Item -LiteralPath $backup
        Write-Host "Restored $target"
    }
}
. (Join-Path $PSScriptRoot 'Video-Preset.ps1')
Restore-KeplerVideo $root
Write-Host 'Recovery finished. Original Steam installation was not modified.'
