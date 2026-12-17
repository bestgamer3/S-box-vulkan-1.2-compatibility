param([ValidateSet('Check','Restore','Archive')][string]$Action='Check',[string]$GameRoot,[switch]$KeepVideo)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Native-Session.ps1')
. (Join-Path $PSScriptRoot 'Video-Preset.ps1')
$lock=$null
try {
    $root=Native-Root $GameRoot
    if ($Action -eq 'Check') {
        $expected=Native-Expected
        $log=Join-Path $PSScriptRoot 'Kepler_Alpha11_Version.txt'
        $lines=@('s&box Alpha 11 native compatibility check';"Date: $(Get-Date -Format o)")
        $compatible=$true
        foreach ($rel in $expected.Keys) {
            $actual=Native-Hash (Native-Target $root $rel)
            $result=if ($actual -ceq $expected[$rel]) {'MATCH'} else {$compatible=$false;'MISMATCH'}
            $lines+=("$result $rel expected=$($expected[$rel]) actual=$actual")
        }
        if (Test-Path -LiteralPath (Join-Path $root $script:NativeJournalName)) {
            $compatible=$false
            $lines+='RECOVERY JOURNAL PRESENT. Close the game then run RESTORE_NATIVE.cmd.'
        }
        if (Test-Path -LiteralPath (Join-Path $root 'config\.kepler-alpha10-video')) {
            $compatible=$false
            $lines+='VIDEO BACKUP PRESENT. Run RESTORE_NATIVE.cmd.'
        }
        $lines+=$(if ($compatible) {'COMPATIBLE: exact supported stock build; no game changes made.'} else {'NOT READY: restore prior session or wait for a compatible renderer update. No game changes made.'})
        Set-Content -LiteralPath $log -Value $lines -Encoding UTF8
        $lines | Write-Host
        if (!$compatible) { exit 2 }
        exit 0
    }
    Native-AssertClosed
    $lock=Native-Lock $root
    if ($Action -eq 'Archive') {
        Write-Host 'Use ONLY after Steam has finished verifying/repairing files following a conflicting game update.'
        if ((Read-Host 'Type ARCHIVE to preserve old backups without restoring outdated binaries') -cne 'ARCHIVE') { throw 'Cancelled.' }
        Native-Archive $root
    } else { Native-Restore $root }
    if (!$KeepVideo) {
        Restore-KeplerVideo $root
    } else {
        $config=Join-Path $root 'config'
        $snapshot=Join-Path $config '.kepler-alpha10-video'
        Native-Plain $config
        Native-Plain $snapshot
        if (Test-Path -LiteralPath $snapshot) {
            $dest=Join-Path $config ('.kepler-alpha11-video-archived-'+[Guid]::NewGuid())
            [IO.Directory]::Move($snapshot,$dest)
            Write-Host "Current video settings preserved; historical video backup retained at $dest"
        }
    }
    Write-Host 'Done. Original downloaded content and other configuration were not changed by recovery.'
    exit 0
} catch {
    Write-Host "STOP: $_"
    exit 1
} finally {
    if ($lock) { $lock.Dispose() }
}
