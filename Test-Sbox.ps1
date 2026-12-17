param([string]$GameRoot,[string]$TestRoot,[switch]$NoSyncValidation,[switch]$BuildOnly,[switch]$CpuGeometry,[switch]$LocalSandbox,[ValidateSet('Keep','Performance','Balanced','Quality')][string]$Preset='Performance',[switch]$Diagnostic,[switch]$WarmCache,[switch]$FSR1,[switch]$Native,[switch]$PrepareNative)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
. (Join-Path $PSScriptRoot 'Video-Preset.ps1')
. (Join-Path $PSScriptRoot 'Native-Session.ps1')
$log=Join-Path $PSScriptRoot 'Kepler_Alpha11.txt'
$rendererLog=Join-Path $PSScriptRoot 'Kepler_Alpha11_Renderer.txt'
Set-Content -LiteralPath $log -Encoding UTF8 -Value "Alpha 11 native/test-copy s&box session - $(Get-Date -Format o)"
Remove-Item -LiteralPath $rendererLog -ErrorAction SilentlyContinue
function Log($message) { Add-Content -LiteralPath $log -Encoding UTF8 -Value "$message"; Write-Host "$message" }
function Invoke-Tool($exe,[string[]]$arguments) {
    $old=$ErrorActionPreference
    try {
        $ErrorActionPreference='Continue'
        & $exe @arguments 2>&1 | ForEach-Object { Log "$_" }
        return $LASTEXITCODE
    } finally { $ErrorActionPreference=$old }
}
function Normalize($path) { [IO.Path]::GetFullPath($path.Trim().Trim('"')).TrimEnd('\') }
function Verify-Game($root) {
    foreach($entry in $expected.PSObject.Properties) {
        $file=Join-Path $root $entry.Name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing game file: $file" }
        $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        if ($hash -ne $entry.Value) {
            Log "VERSION MISMATCH $($entry.Name): expected $($entry.Value); actual $hash"
            throw 'This differs from the supplied s&box build. No patch applied. Send the log and updated game binaries.'
        }
        Log "MATCH $($entry.Name)"
    }
}
$installed=$false
$nativeLock=$null
$nativeStarted=$false
$enginePatched=$null
$videoInstalled=$false
Remove-Item Env:SBOX_KEPLER_PIPELINE_CACHE -ErrorAction SilentlyContinue
$engineInstalled=$false
$localTrace=Join-Path $PSScriptRoot "Kepler_Alpha11_LocalHost.txt"
Remove-Item -LiteralPath $localTrace -ErrorAction SilentlyContinue
Remove-Item Env:SBOX_KEPLER_LOCAL_SANDBOX,Env:SBOX_KEPLER_LOCAL_LOG -ErrorAction SilentlyContinue
$backup=$null
$patchTarget=$null
$r2r=$null
$r2rBackup=$null
$oldEnginePath=$null
$enginePathCaptured=$false
$exitCode=1
try {
    if ($PrepareNative) { $Native=$true }
    if ($Native -and !$BuildOnly) {
        if ($TestRoot) { throw 'Do not supply a separate TestRoot in native mode.' }
        $GameRoot=Native-Root $GameRoot
        $nativeLock=Native-Lock $GameRoot
        Native-Preflight $GameRoot
        Log "NATIVE MODE: $GameRoot (temporary session install, no full game copy)"
        if (Test-Path -LiteralPath (Join-Path $GameRoot 'config\.kepler-alpha10-video')) { throw 'Leftover video snapshot. Run RESTORE_NATIVE.cmd.' }
    }
    $dotnet=(Get-Command dotnet -ErrorAction Stop).Source
    $rc=Invoke-Tool $dotnet @('--list-sdks')
    if ($rc -ne 0) { throw 'dotnet failed' }
    $output=Join-Path $PSScriptRoot 'build-alpha11'
    $project=Join-Path $PSScriptRoot 'source\engine\Borealis.Vulkan\Borealis.Vulkan.csproj'
    $rc=Invoke-Tool $dotnet @('build',$project,'-c','Release','-o',$output,'--nologo')
    if ($rc -ne 0) { throw "Renderer compilation failed: $rc" }
    $patched=Join-Path $output 'Borealis.Vulkan.dll'
    if (!(Test-Path -LiteralPath $patched -PathType Leaf)) { throw 'Patched DLL not produced' }
    Log "BUILD PASS; patched DLL SHA256: $((Get-FileHash -LiteralPath $patched).Hash)"
    if ($BuildOnly) { exit 0 }
    if (Get-Process -Name 'sbox','sbox-dev' -ErrorAction SilentlyContinue) { throw 'Close all running s&box instances before testing.' }
    $expected=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'expected-game-sha256.json') -Raw | ConvertFrom-Json
    if (!$GameRoot) { $GameRoot=Read-Host 'Paste the folder containing your installed sbox.exe (Steam library)' }
    $GameRoot=Normalize $GameRoot
    Verify-Game $GameRoot
    $api=Join-Path $PSScriptRoot 'tools\ApiCheck\ApiCheck.csproj'
    $apiArgs=@('run','--project',$api,'-c','Release','--',(Join-Path $GameRoot 'bin\managed\Borealis.Vulkan.dll'),$patched)
    if ($env:VULKAN_SDK -and (Test-Path (Join-Path $env:VULKAN_SDK 'Bin\spirv-as.exe')) -and (Test-Path (Join-Path $env:VULKAN_SDK 'Bin\spirv-opt.exe')) -and (Test-Path (Join-Path $env:VULKAN_SDK 'Bin\spirv-val.exe'))) {
        foreach ($test in @('HalfPackSmoke','HalfVectorScalarLayout')) {
            $fixture=Join-Path $output ($test+'.spv')
            $rc=Invoke-Tool (Join-Path $env:VULKAN_SDK 'Bin\spirv-as.exe') @('--target-env','vulkan1.2',(Join-Path $PSScriptRoot ('validation\'+$test+'.spvasm')),'-o',$fixture)
            if ($rc -ne 0) { throw "FP16 legalization fixture assembly failed ($test); no game patch applied." }
            $apiArgs += $fixture
        }
    } else { Log 'FP16 legalizer smoke skipped: Vulkan SDK tools absent. Shader dumps remain available.' }
    $rc=Invoke-Tool $dotnet $apiArgs
    if ($rc -ne 0) { throw 'Assembly API or pipeline-cache or FP16 legalization check failed. No patch applied.' }
    if ($Native) {
        $rc=Invoke-Tool 'powershell.exe' @('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'validation\Test-NativeSession.ps1'))
        if ($rc -ne 0) { throw 'Native transaction fixture failed; refusing game assembly changes.' }
    }
    if ($PrepareNative) { Log 'Native build and checks passed. Game assemblies unchanged; use START_SBOX_KEPLER.cmd to play.'; $exitCode=0; exit 0 }
    if ($Native) {
        $TestRoot=$GameRoot
        Native-Preflight $GameRoot
    } else {
    if (!$TestRoot) {
        $default=Join-Path (Split-Path -Parent $GameRoot) 'sbox-kepler-alpha6'
        $answer=Read-Host "Test copy folder (Enter for $default; requires space for the full game)"
        if ($answer) { $TestRoot=$answer } else { $TestRoot=$default }
    }
    $TestRoot=Normalize $TestRoot
    if ($TestRoot -eq $GameRoot -or $TestRoot.StartsWith($GameRoot+'\',[StringComparison]::OrdinalIgnoreCase) -or $GameRoot.StartsWith($TestRoot+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Test copy must be a separate folder, not inside or above the original.' }
    $marker=Join-Path $TestRoot '.kepler-alpha6-test-copy'
    if (!(Test-Path -LiteralPath $TestRoot)) {
        Log "COPY $GameRoot -> $TestRoot"
        $rc=Invoke-Tool 'robocopy.exe' @($GameRoot,$TestRoot,'/E','/XJ','/R:1','/W:1','/NFL','/NDL','/NP')
        if ($rc -ge 8) { throw "Copy failed: robocopy $rc. Remove incomplete copy manually after checking it." }
        Set-Content -LiteralPath $marker -Value $GameRoot
    } elseif (!(Test-Path -LiteralPath $marker -PathType Leaf)) {
        throw 'Existing folder is not an Alpha 6 test copy. Choose a new empty path.'
    } elseif ((Get-Content -LiteralPath $marker -Raw).Trim() -ne $GameRoot) {
        throw 'This test copy was made from a different installation.'
    }
    } # end separate test-copy setup
    $patchTarget=Join-Path $TestRoot 'bin\managed\Borealis.Vulkan.dll'
    $r2r=Join-Path $TestRoot 'bin\win64\managed\Borealis.Vulkan.dll'
    $backup=$patchTarget+'.alpha6-original'
    $r2rBackup=$r2r+'.alpha6-original'
    if ((Test-Path -LiteralPath $backup) -or (Test-Path -LiteralPath $r2rBackup)) {
        throw 'Leftover test backups detected; run RESTORE_TEST_COPY.cmd before retrying.'
    }
    Verify-Game $TestRoot
    foreach($item in @($TestRoot,(Join-Path $TestRoot 'bin'),(Join-Path $TestRoot 'bin\managed'),(Join-Path $TestRoot 'bin\win64'),(Join-Path $TestRoot 'bin\win64\managed'),$patchTarget,$r2r)) {
        if ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing reparse point: $item" }
    }
    $engineTarget=Join-Path $TestRoot 'bin\managed\Sandbox.Engine.dll'
    $engineR2r=Join-Path $TestRoot 'bin\win64\managed\Sandbox.Engine.dll'
    $engineBackup=$engineTarget+'.alpha9-original'
    $engineR2rBackup=$engineR2r+'.alpha9-original'
    if ((Test-Path -LiteralPath $engineBackup) -or (Test-Path -LiteralPath $engineR2rBackup)) { throw 'Leftover Alpha 9 engine backups; run RESTORE_TEST_COPY.cmd.' }
    if ($LocalSandbox) {
        foreach ($item in @($engineTarget,$engineR2r)) {
            if ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing reparse point: $item" }
        }
        if ((Get-FileHash -LiteralPath $engineR2r).Hash -ne 'BC65B7EC914D7D5087248C3371F3BE18A3902473783C7836082FA2250227E851') { throw 'Engine R2R version mismatch.' }
        $cecil=Join-Path $GameRoot 'bin\managed\Mono.Cecil.dll'
        if (!(Test-Path -LiteralPath $cecil -PathType Leaf)) { throw 'Stock Mono.Cecil.dll missing.' }
        $localProject=Join-Path $PSScriptRoot 'tools\LocalHostPatch\LocalHostPatch.csproj'
        $localTools=Join-Path $output 'local-tools'
        $rc=Invoke-Tool $dotnet @('build',$localProject,'-c','Release','-o',$localTools,"-p:CecilPath=$cecil",'--nologo')
        if ($rc -ne 0) { throw 'Local-host patch tool build failed; no files modified.' }
        $enginePatched=Join-Path $output 'Sandbox.Engine.local.dll'
        Remove-Item -LiteralPath $enginePatched -ErrorAction SilentlyContinue
        $rc=Invoke-Tool $dotnet @((Join-Path $localTools 'LocalHostPatch.dll'),$engineTarget,$enginePatched)
        if ($rc -ne 0 -or !(Test-Path -LiteralPath $enginePatched -PathType Leaf)) { throw 'Local-host patch refused; no files modified.' }
        # This is a separate, opt-in local game session; auth and package checks stay unchanged.
        Set-Content -LiteralPath $localTrace -Encoding UTF8 -Value 'Alpha 11 local Sandbox host runtime trace (Alpha 9 patch)'
        $env:SBOX_KEPLER_LOCAL_SANDBOX='1'
        $env:SBOX_KEPLER_LOCAL_LOG=$localTrace
        if (!$Native) {
            Copy-Item -LiteralPath $engineTarget -Destination $engineBackup
            $engineInstalled=$true
            Move-Item -LiteralPath $engineR2r -Destination $engineR2rBackup
            Copy-Item -LiteralPath $enginePatched -Destination $engineTarget -Force
        }
        Log 'LOCAL MODE: experimental Sandbox-only no-lobby engine branch prepared.' 
    } else { Log 'ONLINE MODE: stock engine, Alpha 10 performance renderer only.' }
    if (Test-Path -LiteralPath (Join-Path $TestRoot 'config\.kepler-alpha10-video')) { throw 'Leftover video snapshot. Run RESTORE_TEST_COPY.cmd.' }
    if ($Preset -ne 'Keep') {
        $rc=Invoke-Tool 'powershell.exe' @('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'validation\Test-VideoPreset.ps1'))
        if ($rc -ne 0) { throw 'Video preset fixture failed; refusing preset changes.' }
    }
    if ($Native) {
        # Mark before Begin: a partial transaction is also recovered or left for manual Steam verification.
        $nativeStarted=$true
        Native-Begin $GameRoot $patched $enginePatched
        Log 'NATIVE SESSION PATCH APPLIED; stock R2R renderer temporarily removed.'
    }
    if ($Preset -ne 'Keep') {
        Set-KeplerVideo $TestRoot $Preset ([bool]$FSR1)
        $videoInstalled=$true
        Log "VIDEO PRESET: $Preset; experimental FSR1=$([bool]$FSR1); temporary session video settings"
    } else { Log 'VIDEO PRESET: Keep current settings' }
    if (!$Native) {
        Copy-Item -LiteralPath $patchTarget -Destination $backup
        $installed=$true
        Move-Item -LiteralPath $r2r -Destination $r2rBackup
        Copy-Item -LiteralPath $patched -Destination $patchTarget -Force
        Log 'PATCH APPLIED TO TEST COPY ONLY; stock R2R renderer disabled.'
    }
    Set-Content -LiteralPath $rendererLog -Encoding UTF8 -Value 'Alpha 11 renderer performance trace'
    $env:SBOX_KEPLER_ALPHA6='1'
    $env:SBOX_KEPLER_LOG=$rendererLog
    $shaderDumps=Join-Path $PSScriptRoot 'ShaderDumps_Alpha11'
    New-Item -ItemType Directory -Path $shaderDumps -Force | Out-Null
    $env:SBOX_KEPLER_SHADER_DUMPS=$shaderDumps
    if (!$env:VULKAN_SDK -or !(Test-Path (Join-Path $env:VULKAN_SDK 'Bin\spirv-opt.exe')) -or !(Test-Path (Join-Path $env:VULKAN_SDK 'Bin\spirv-val.exe'))) { Log 'WARNING: Vulkan SDK spirv-opt/spirv-val missing; FP16 shaders will remain blocked and be saved for analysis.' }
    Log "Shader diagnostic directory: $shaderDumps"
    $env:DOTNET_ReadyToRun='0'
    $env:COMPlus_ReadyToRun='0'
    $env:BOREALIS_HANGWATCH='0'
    $oldEnginePath=[Environment]::GetEnvironmentVariable('FACEPUNCH_ENGINE','User')
    $enginePathCaptured=$true
    $argsList=@('-kepler','-novr','-no-meshlets','-no-hiz-occlusion','-borealisvulkan-nomarkers','-borealisvulkan-nopipelinecache')
    if ($Diagnostic) {
        $argsList += '-borealisvulkan-validation'
        if (!$NoSyncValidation) { $argsList += '-borealisvulkan-syncvalidation' }
        Log 'DIAGNOSTIC MODE: validation requested; synchronization unless explicitly disabled, persistent cache off.'
    } else {
        Log 'PERFORMANCE MODE: no requested Vulkan validation layer; not a validation pass.'
        if ($WarmCache) {
            $mode=if ($CpuGeometry) { 'cpu' } else { 'gpu' }
            $cacheRoot=Join-Path $PSScriptRoot ('PipelineCache_Alpha11_'+$mode+'_'+(Get-FileHash -LiteralPath $patched).Hash)
            New-Item -ItemType Directory -Path $cacheRoot -Force | Out-Null
            $env:SBOX_KEPLER_PIPELINE_CACHE=$cacheRoot
            Log "ISOLATED CACHE EXPERIMENT: $cacheRoot (no stock cache read/write)"
        }
    }
    if ($Preset -eq 'Quality') { $argsList += @('-width','1920','-height','1080','-sw','-msaa','0','-novsync') }
    elseif ($Preset -ne 'Keep') { $argsList += @('-width','1280','-height','720','-sw','-msaa','0','-novsync') }
    if ($CpuGeometry) {
        $argsList += '-no-gpudriven'
        Log 'GEOMETRY MODE: CPU fallback (same as Alpha 7, with sprite fix)'
    } else {
        $argsList += @('-no-resident','-no-gpudriven-visibility')
        Log 'GEOMETRY MODE: GPU-driven vertex fetch with vector FP16 fallback; resident/visibility optimizations off'
    }
    $started=Get-Date
    Log "Launching $TestRoot\sbox.exe $argsList"
    $proc=Start-Process -FilePath (Join-Path $TestRoot 'sbox.exe') -WorkingDirectory $TestRoot -ArgumentList $argsList -PassThru -Wait
    Log "Game launcher exit code: $($proc.ExitCode)"
    $trace=Get-Content -LiteralPath $rendererLog -Raw
    if ($trace -notmatch 'DEVICE ENTRY') { Log 'RESULT: PATCH NOT OBSERVED (possible Steam redirection or failure before device creation)' }
    elseif ($trace -match 'SHADER BLOCKED') { Log 'RESULT: ONE OR MORE SHADERS REMAIN BLOCKED; examine diagnostics and ShaderDumps_Alpha11' }
    elseif ($trace -match 'PRESENT ACCEPTED') { Log 'RESULT: VULKAN PRESENTATION OBSERVED; inspect screen and validation logs (not proof of playable menu)'; $exitCode=0 }
    elseif ($trace -match 'DEVICE SETUP COMPLETE') { Log 'RESULT: ENGINE DEVICE CREATED; no recorded present' }
    else { Log 'RESULT: ENGINE DEVICE ENTRY OBSERVED; initialization incomplete' }
    if ($proc.ExitCode -ne 0) { Log 'Game process returned a nonzero exit code.'; $exitCode=1 }
    if ($trace -match 'VALIDATION Error') { Log 'VULKAN VALIDATION ERRORS DETECTED'; $exitCode=2 }
    if (!$Diagnostic) { Log 'Validation not requested: absence of validation messages is NOT evidence of correctness.' }
    $samples=Select-String -LiteralPath $rendererLog -Pattern 'PERF SAMPLE:' | ForEach-Object { $_.Line }
    $perfReport=Join-Path $PSScriptRoot 'Kepler_Alpha11_Performance.txt'
    Set-Content -LiteralPath $perfReport -Encoding UTF8 -Value (@("Preset=$Preset; FSR1=$([bool]$FSR1); diagnostic=$([bool]$Diagnostic); cache=$([bool]($WarmCache -and !$Diagnostic)); CPU=$([bool]$CpuGeometry)",'Presentation timing, not GPU execution time; includes loading/menu if present.') + @($samples))
    Log "Performance samples: $perfReport" 
    if ($LocalSandbox) {
        if ((Get-Content -LiteralPath $localTrace -Raw) -match 'LOCAL HOST RETAINED') {
            Log 'LOCAL HOST BRANCH OBSERVED; verify player spawn and movement manually.'
        } else { Log 'LOCAL HOST BRANCH NOT OBSERVED; check game identity and logs.'; $exitCode=3 }
    }
    $logs=Join-Path $TestRoot 'logs'
    if (Test-Path -LiteralPath $logs -PathType Container) {
        $collect=Join-Path $PSScriptRoot ('GameLogs_'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
        New-Item -ItemType Directory -Path $collect | Out-Null
        Get-ChildItem -LiteralPath $logs -File | Where-Object { $_.LastWriteTime -ge $started -and $_.Extension -in '.log','.txt' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $collect }
        Log "Recent game logs (review for personal info before sharing): $collect"
    }
} catch {
    Log "ERROR: $_"
} finally {
    if ($installed) {
        try {
            if (Test-Path -LiteralPath $backup) { Copy-Item -LiteralPath $backup -Destination $patchTarget -Force; Remove-Item -LiteralPath $backup }
            if (Test-Path -LiteralPath $r2rBackup) { Move-Item -LiteralPath $r2rBackup -Destination $r2r -Force }
            Log 'Test copy renderer restored.'
        } catch { Log "RESTORE FAILED: $_ ; run RESTORE_TEST_COPY.cmd"; $exitCode=1 }
    }
    if ($engineInstalled) {
        try {
            if (Test-Path -LiteralPath $engineBackup) { Copy-Item -LiteralPath $engineBackup -Destination $engineTarget -Force; Remove-Item -LiteralPath $engineBackup }
            if (Test-Path -LiteralPath $engineR2rBackup) { Move-Item -LiteralPath $engineR2rBackup -Destination $engineR2r -Force }
            Log 'Test copy engine restored.'
        } catch { Log "ENGINE RESTORE FAILED: $_ ; run RESTORE_TEST_COPY.cmd"; $exitCode=1 }
    }
    Remove-Item Env:SBOX_KEPLER_LOCAL_SANDBOX,Env:SBOX_KEPLER_LOCAL_LOG -ErrorAction SilentlyContinue
    $nativeRecovered=$true
    if ($nativeStarted) {
        try { Native-Restore $GameRoot; Log 'Native recovery completed.' }
        catch { Log "NATIVE RESTORE STOPPED: $_ ; close game then run RESTORE_NATIVE.cmd. If updated use Steam Verify."; $nativeRecovered=$false; $exitCode=1 }
    }
    if ($videoInstalled -and $nativeRecovered) {
        try { if ($Native) { Native-AssertClosed }; Restore-KeplerVideo $TestRoot; Log 'Session video settings restored.' }
        catch { Log "VIDEO RESTORE FAILED: $_ ; run the recovery launcher for your mode"; $exitCode=1 }
    }
    Remove-Item Env:SBOX_KEPLER_PIPELINE_CACHE -ErrorAction SilentlyContinue
    if ($enginePathCaptured) {
        try {
            if ([Environment]::GetEnvironmentVariable('FACEPUNCH_ENGINE','User') -eq $TestRoot) {
                [Environment]::SetEnvironmentVariable('FACEPUNCH_ENGINE',$oldEnginePath,'User')
            }
        } catch { Log "Could not restore FACEPUNCH_ENGINE: $_" }
    }
    Remove-Item Env:SBOX_KEPLER_ALPHA6,Env:SBOX_KEPLER_LOG,Env:SBOX_KEPLER_SHADER_DUMPS -ErrorAction SilentlyContinue
    if ($nativeLock) { $nativeLock.Dispose() }
}
Log "FINAL EXIT: $exitCode"
exit $exitCode
