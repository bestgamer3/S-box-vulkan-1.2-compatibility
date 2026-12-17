# Native mode is a temporary, recoverable installation into the actual Steam game folder.
# Requires the stock version and never overwrites a file changed by Steam.
$script:NativeJournalName='.kepler-alpha11-native'
$script:NativeR2rEngineHash='BC65B7EC914D7D5087248C3371F3BE18A3902473783C7836082FA2250227E851'
function Native-Hash([string]$p) {
    if (!(Test-Path -LiteralPath $p -PathType Leaf)) { return 'MISSING' }
    (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToUpperInvariant()
}
function Native-Plain([string]$p) {
    if (Test-Path -LiteralPath $p) {
        if ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing reparse point: $p" }
    }
}
function Native-Target([string]$root,[string]$rel) {
    $allowed=@('sbox.exe','bin/managed/Borealis.Vulkan.dll','bin/win64/managed/Borealis.Vulkan.dll','bin/managed/Sandbox.Engine.dll','bin/win64/managed/Sandbox.Engine.dll')
    if ($rel -cnotin $allowed) { throw "Unexpected native transaction path: $rel" }
    $p=Join-Path $root $rel
    $dir=Split-Path -Parent $p
    while ($dir.Length -ge $root.Length) {
        Native-Plain $dir
        if ($dir -eq $root) { break }
        $dir=Split-Path -Parent $dir
    }
    Native-Plain $p
    return $p
}
function Native-Expected {
    $raw=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'expected-game-sha256.json') -Raw | ConvertFrom-Json
    $hashes=[ordered]@{}
    foreach ($prop in $raw.PSObject.Properties) { $hashes[$prop.Name]=$prop.Value }
    $hashes['bin/win64/managed/Sandbox.Engine.dll']=$script:NativeR2rEngineHash
    return $hashes
}
function Native-Root([string]$root) {
    if (!$root) {
        $default=$null
        $steam=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue).SteamPath
        if ($steam) {
            $candidate=Join-Path $steam 'steamapps\common\sbox'
            if (Test-Path -LiteralPath (Join-Path $candidate 'sbox.exe') -PathType Leaf) { $default=$candidate }
        }
        if ($default) { $answer=Read-Host "Original Steam s&box folder (Enter for $default)"; $root=if ($answer) {$answer} else {$default} }
        else { $root=Read-Host 'Original Steam s&box folder containing sbox.exe (Steam > Manage > Browse local files)' }
    }
    if ([string]::IsNullOrWhiteSpace($root)) { throw 'No game folder entered.' }
    $root=[IO.Path]::GetFullPath($root.Trim().Trim('"')).TrimEnd('\')
    Native-Plain $root
    $common=Split-Path -Parent $root
    $steamapps=Split-Path -Parent $common
    if ((Split-Path -Leaf $common) -ne 'common' -or (Split-Path -Leaf $steamapps) -ne 'steamapps') { throw 'Native mode requires the Steam steamapps\common game folder, not a separate test copy.' }
    $manifest=Join-Path $steamapps 'appmanifest_590830.acf'
    Native-Plain $manifest
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw 'Steam s&box appmanifest_590830.acf not found in this library.' }
    $acf=Get-Content -LiteralPath $manifest -Raw
    $state=[regex]::Match($acf,'"StateFlags"\s+"(\d+)"')
    if ($state.Success -and $state.Groups[1].Value -ne '4') {
        Write-Warning 'Steam manifest is not in the ordinary fully installed state. Ensure updates/downloads are complete before patching.'
    }
    $name=[regex]::Match($acf,'"installdir"\s+"([^"]+)"')
    if (!$name.Success -or $name.Groups[1].Value -ne (Split-Path -Leaf $root)) { throw 'Steam appmanifest install directory does not match the selected folder.' }
    if (!(Test-Path -LiteralPath (Join-Path $root 'sbox.exe') -PathType Leaf)) { throw 'sbox.exe missing; repair with Steam first.' }
    return $root
}
function Native-AssertClosed {
    if (Get-Process -Name 'sbox','sbox-dev' -ErrorAction SilentlyContinue) { throw 'Close all running s&box instances before applying/restoring the native patch.' }
}
function Native-Lock([string]$root) {
    $p=Join-Path $root '.kepler-alpha11.lock'
    Native-Plain $p
    try { return [IO.File]::Open($p,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None) }
    catch { throw 'Another Kepler native launcher/recovery may be active, or the game directory is not writable.' }
}
function Native-BackupName([string]$rel) { return ($rel.Replace('/','_')+'.stock') }
function Native-Read([string]$root) {
    $journal=Join-Path $root $script:NativeJournalName
    Native-Plain $journal
    if (!(Test-Path -LiteralPath $journal)) { return $null }
    $ready=Join-Path $journal 'ready.json'
    Native-Plain $ready
    if (!(Test-Path -LiteralPath $ready -PathType Leaf)) { throw "Incomplete native backup ($journal). No patch should have been applied without ready.json. Use Steam Verify if uncertain; retain this folder." }
    $m=Get-Content -LiteralPath $ready -Raw | ConvertFrom-Json
    if ($m.Schema -ne 1 -or $m.Root -ne $root) { throw 'Invalid native journal identity.' }
    $expected=Native-Expected
    $entries=@($m.Entries)
    $allowed=@('bin/managed/Borealis.Vulkan.dll','bin/win64/managed/Borealis.Vulkan.dll','bin/managed/Sandbox.Engine.dll','bin/win64/managed/Sandbox.Engine.dll')
    if ($entries.Count -notin @(2,4)) { throw 'Invalid native journal entries.' }
    for ($i=0;$i -lt $entries.Count;$i++) {
        $e=$entries[$i]
        if ($e.Rel -cne $allowed[$i] -or $e.Stock -cne $expected[$e.Rel]) { throw 'Invalid native journal file/hash.' }
        if ($e.Rel.StartsWith('bin/win64/')) {
            if ($e.Patched -cne 'MISSING') { throw 'Invalid native journal R2R entry.' }
        } elseif ($e.Patched -cnotmatch '^[0-9A-F]{64}$' -or $e.Patched -eq $e.Stock) { throw 'Invalid native patched hash.' }
        $saved=Join-Path $journal (Native-BackupName $e.Rel)
        Native-Plain $saved
        if ((Native-Hash $saved) -cne $e.Stock) { throw "Native backup missing or corrupt: $saved" }
    }
    return $m
}
function Native-Preflight([string]$root) {
    $journal=Join-Path $root $script:NativeJournalName
    Native-Plain $journal
    if (Test-Path -LiteralPath $journal) { throw 'Native recovery journal exists. Run RESTORE_NATIVE.cmd before starting another session.' }
    Native-AssertClosed
    if (Test-Path -LiteralPath (Join-Path $root '.kepler-alpha6-test-copy')) { throw 'Selected folder is a Kepler test copy, not a native installation.' }
    $expected=Native-Expected
    foreach ($rel in $expected.Keys) {
        $actual=Native-Hash (Native-Target $root $rel)
        if ($actual -cne $expected[$rel]) { throw "VERSION MISMATCH $rel : expected $($expected[$rel]); actual $actual. Steam update or modified file; no native patch applied." }
    }
    Write-Host 'Native version check: exact supported stock build.'
}
function Native-AtomicReplace([string]$source,[string]$target,[string]$journal,[string]$expectedCurrent) {
    $stage=Join-Path $journal ('stage-'+[Guid]::NewGuid()+'.tmp')
    $displaced=Join-Path $journal ('displaced-'+[Guid]::NewGuid()+'.tmp')
    Copy-Item -LiteralPath $source -Destination $stage
    if ((Native-Hash $target) -cne $expectedCurrent) { throw "Target changed while staging: $target" }
    if ($expectedCurrent -ne 'MISSING') {
        [IO.File]::Replace($stage,$target,$displaced)
        if ((Native-Hash $displaced) -cne $expectedCurrent) {
            # An external writer raced the replace. Restore its bytes if our staged file is still current.
            if ((Native-Hash $target) -ceq (Native-Hash $source)) {
                [IO.File]::Replace($displaced,$target,(Join-Path $journal ('race-'+[Guid]::NewGuid()+'.tmp')))
            }
            throw "Concurrent target replacement detected: $target. Inspect journal; Steam Verify before retrying."
        }
        Remove-Item -LiteralPath $displaced -Force
    } else { [IO.File]::Move($stage,$target) }
}
function Native-Begin([string]$root,[string]$renderer,[string]$localEngine) {
    Native-Preflight $root
    $journal=Join-Path $root $script:NativeJournalName
    $expected=Native-Expected
    $entries=@(
        [pscustomobject]@{Rel='bin/managed/Borealis.Vulkan.dll';Source=$renderer;Stock=$expected['bin/managed/Borealis.Vulkan.dll'];Patched=(Native-Hash $renderer)}
        [pscustomobject]@{Rel='bin/win64/managed/Borealis.Vulkan.dll';Source=$null;Stock=$expected['bin/win64/managed/Borealis.Vulkan.dll'];Patched='MISSING'}
    )
    if ($localEngine) {
        $entries+=@(
            [pscustomobject]@{Rel='bin/managed/Sandbox.Engine.dll';Source=$localEngine;Stock=$expected['bin/managed/Sandbox.Engine.dll'];Patched=(Native-Hash $localEngine)}
            [pscustomobject]@{Rel='bin/win64/managed/Sandbox.Engine.dll';Source=$null;Stock=$expected['bin/win64/managed/Sandbox.Engine.dll'];Patched='MISSING'}
        )
    }
    foreach ($e in $entries) {
        if ($e.Source -and ($e.Patched -cnotmatch '^[0-9A-F]{64}$' -or $e.Patched -eq $e.Stock)) { throw 'Invalid patched assembly input.' }
    }
    New-Item -ItemType Directory -Path $journal | Out-Null
    # No target mutation before every backup is copied, verified and the journal published.
    foreach ($e in $entries) {
        $saved=Join-Path $journal (Native-BackupName $e.Rel)
        Copy-Item -LiteralPath (Native-Target $root $e.Rel) -Destination $saved
        if ((Native-Hash $saved) -cne $e.Stock) { throw "Stock backup changed while preparing: $($e.Rel)" }
    }
    $meta=[pscustomobject]@{Schema=1;Root=$root;Entries=@($entries | Select-Object Rel,Stock,Patched)}
    $temp=Join-Path $journal 'ready.tmp'
    [IO.File]::WriteAllText($temp,($meta|ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
    [IO.File]::Move($temp,(Join-Path $journal 'ready.json'))
    # Check all files a second time after the backups, before changes.
    foreach ($rel in $expected.Keys) {
        if ((Native-Hash (Native-Target $root $rel)) -cne $expected[$rel]) { throw "Version changed while preparing $rel; transaction not applied." }
    }
    Native-AssertClosed
    foreach ($e in $entries) {
        Native-AssertClosed
        $target=Native-Target $root $e.Rel
        if ((Native-Hash $target) -cne $e.Stock) { throw "Target changed before patch: $target" }
        if ($e.Source) { Native-AtomicReplace $e.Source $target $journal $e.Stock }
        else {
            $removed=Join-Path $journal ('removed-'+[Guid]::NewGuid()+'.tmp')
            [IO.File]::Move($target,$removed)
            if ((Native-Hash $removed) -cne $e.Stock) {
                if (!(Test-Path -LiteralPath $target)) { [IO.File]::Move($removed,$target) }
                throw "Concurrent R2R update detected: $target"
            }
        }
        if ((Native-Hash $target) -cne $e.Patched) { throw "Patch verification failed: $target" }
    }
    foreach ($rel in $expected.Keys) {
        $e=@($entries | Where-Object {$_.Rel -ceq $rel})
        $wanted=if ($e.Count -eq 1) { $e[0].Patched } else { $expected[$rel] }
        if ((Native-Hash (Native-Target $root $rel)) -cne $wanted) { throw "Concurrent update detected at $rel; launch refused." }
    }
    Write-Host 'Native renderer installed for this session; original backups verified.' 
}
function Native-Restore([string]$root) {
    Native-AssertClosed
    $journal=Join-Path $root $script:NativeJournalName
    $m=Native-Read $root
    if ($null -eq $m) { return }
    $expected=Native-Expected
    $entries=@($m.Entries)
    # Validate all guards before restoring ANY file. New Steam files must never be overwritten.
    foreach ($rel in $expected.Keys) {
        $actual=Native-Hash (Native-Target $root $rel)
        $e=@($entries | Where-Object {$_.Rel -ceq $rel})
        if ($e.Count -eq 1) {
            if ($actual -cne $e[0].Stock -and $actual -cne $e[0].Patched) { throw "UPDATE/CONFLICT $rel; current=$actual. Will not overwrite. Use Steam Verify and then ARCHIVE_NATIVE_BACKUP.cmd." }
        } elseif ($actual -cne $expected[$rel]) { throw "UPDATE/CONFLICT $rel; original build changed. Will not restore old files. Use Steam Verify and then ARCHIVE_NATIVE_BACKUP.cmd." }
    }
    foreach ($e in $entries) {
        Native-AssertClosed
        $target=Native-Target $root $e.Rel
        $actual=Native-Hash $target
        if ($actual -ceq $e.Stock) { continue }
        if ($actual -cne $e.Patched) { throw "Target changed during recovery: $target" }
        Native-AtomicReplace (Join-Path $journal (Native-BackupName $e.Rel)) $target $journal $e.Patched
        if ((Native-Hash $target) -cne $e.Stock) { throw "Stock restoration hash mismatch: $target" }
    }
    # All restored and verified; archive marker temporarily so an interrupted cleanup is recoverable.
    $done=Join-Path $root ('.kepler-alpha11-restored-'+[Guid]::NewGuid())
    [IO.Directory]::Move($journal,$done)
    $known=@('ready.json')+@($entries | ForEach-Object { Native-BackupName $_.Rel })
    Get-ChildItem -LiteralPath $done -Force | ForEach-Object {
        if (!$_.PSIsContainer -and !($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -and ($_.Name -in $known -or $_.Name -match '^(stage|removed|displaced)-[0-9a-f-]{36}\.tmp$')) {
            Remove-Item -LiteralPath $_.FullName -Force
        }
    }
    if (!(Get-ChildItem -LiteralPath $done -Force)) { Remove-Item -LiteralPath $done }
    else { Write-Warning "Retained unexpected recovery files in $done" }
    Write-Host 'Native stock assemblies restored and verified.'
}
function Native-Archive([string]$root) {
    Native-AssertClosed
    $journal=Join-Path $root $script:NativeJournalName
    Native-Plain $journal
    if (!(Test-Path -LiteralPath $journal)) { Write-Host 'No native recovery journal.'; return }
    if (!(Test-Path -LiteralPath (Join-Path $journal 'ready.json'))) {
        # No file is changed by this installer before ready.json exists.
        $expected=Native-Expected
        foreach ($rel in $expected.Keys) {
            if ((Native-Hash (Native-Target $root $rel)) -eq 'MISSING') { throw 'Game files missing. Steam Verify before archiving.' }
        }
        $m=$null
    } else { $m=Native-Read $root }
    # Archive only after Steam repaired every affected file; never archive a still-installed patch or missing target.
    foreach ($e in @($m.Entries | Where-Object {$_ -ne $null})) {
        $actual=Native-Hash (Native-Target $root $e.Rel)
        if ($actual -eq 'MISSING' -or $actual -ceq $e.Patched) { throw 'Steam Verify has not replaced all modified/missing files. Do not archive yet.' }
    }
    $journal=Join-Path $root $script:NativeJournalName
    $dest=Join-Path $root ('.kepler-alpha11-archived-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid())
    [IO.Directory]::Move($journal,$dest)
    Write-Host "Historical backups retained in $dest. New Steam files were not changed."
}
