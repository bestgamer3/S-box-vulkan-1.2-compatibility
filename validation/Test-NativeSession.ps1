# Windows-only transaction test. All test files are synthetic and isolated in a temp folder.
$ErrorActionPreference='Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'Native-Session.ps1')
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('KeplerNativeFixture-'+[Guid]::NewGuid())
$root=Join-Path $tmp 'game'
$rels=@('sbox.exe','bin/managed/Borealis.Vulkan.dll','bin/win64/managed/Borealis.Vulkan.dll','bin/managed/Sandbox.Engine.dll','bin/win64/managed/Sandbox.Engine.dll')
$fixtureExpected=[ordered]@{}
# Override the fixed release hash table only in this standalone fixture process.
function Native-Expected { return $fixtureExpected }
try {
    foreach ($r in $rels) {
        $p=Join-Path $root $r
        [IO.Directory]::CreateDirectory((Split-Path -Parent $p)) | Out-Null
        [IO.File]::WriteAllText($p,"STOCK $r")
        $fixtureExpected[$r]=Native-Hash $p
    }
    $renderer=Join-Path $tmp 'patched-renderer.dll'; $engine=Join-Path $tmp 'patched-engine.dll'
    [IO.File]::WriteAllText($renderer,'MOD RENDERER')
    [IO.File]::WriteAllText($engine,'MOD ENGINE')
    $journal=Join-Path $root $script:NativeJournalName
    $il=Join-Path $root $rels[1]; $r2r=Join-Path $root $rels[2]
    $lock=Native-Lock $root
    try {
        $second=$null; $denied=$false
        try { $second=Native-Lock $root } catch { $denied=$true } finally { if ($second) {$second.Dispose()} }
        if (!$denied) { throw 'Lock allowed another writer' }
        Native-Begin $root $renderer ''
        if ((Native-Hash $il) -ne (Native-Hash $renderer) -or (Test-Path $r2r)) { throw 'Native install did not modify exact target pair' }
        Native-Restore $root
        foreach ($r in $rels) { if ((Native-Hash (Join-Path $root $r)) -ne $fixtureExpected[$r]) { throw "Restore failed $r" } }
        if (Test-Path $journal) { throw 'Journal not retired' }
        Write-Host 'PASS: native renderer install and exact roundtrip'
        Native-Begin $root $renderer $engine
        Native-Restore $root
        foreach ($r in $rels) { if ((Native-Hash (Join-Path $root $r)) -ne $fixtureExpected[$r]) { throw "Offline restore failed $r" } }
        Write-Host 'PASS: optional engine pair roundtrip'
        Native-Begin $root $renderer ''
        # Model interruption after one stock file was restored.
        Copy-Item -LiteralPath (Join-Path $journal (Native-BackupName $rels[2])) -Destination $r2r
        Native-Restore $root
        foreach ($r in $rels) { if ((Native-Hash (Join-Path $root $r)) -ne $fixtureExpected[$r]) { throw "Partial recovery failed $r" } }
        Write-Host 'PASS: partial restoration resumes safely' 
        Native-Begin $root $renderer ''
        $exe=Join-Path $root 'sbox.exe'
        [IO.File]::WriteAllText($exe,'SIMULATED STEAM UPDATE')
        $conflict=$false
        try { Native-Restore $root } catch { $conflict=$true }
        if (!$conflict -or (Native-Hash $il) -ne (Native-Hash $renderer) -or (Test-Path $r2r) -or !(Test-Path $journal)) { throw 'Conflict handling modified files' }
        Write-Host 'PASS: update conflict refuses every restore'
        # Simulate Steam replacing both renderer files with newly updated stock.
        [IO.File]::WriteAllText($il,'NEW STOCK IL')
        [IO.File]::WriteAllText($r2r,'NEW STOCK R2R')
        $newHash=Native-Hash $il
        Native-Archive $root
        if ((Test-Path $journal) -or (Native-Hash $il) -ne $newHash) { throw 'Archive overwrote updated stock' }
        Write-Host 'PASS: archive retains old backup without modifying new files'
        $refused=$false
        try { Native-Preflight $root } catch { $refused=$true }
        if (!$refused) { throw 'New version was accepted' }
        Write-Host 'PASS: unsupported game version rejected'
    } finally { $lock.Dispose() }
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
}
