param([switch]$Smoke,[switch]$RegressionOnly,[switch]$Immediate,[switch]$NoSyncValidation)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Remove-Item Env:SBOX_KEPLER_ALPHA6,Env:SBOX_KEPLER_LOG -ErrorAction SilentlyContinue
$log = Join-Path $PSScriptRoot 'Kepler_Alpha5.txt'
Set-Content -LiteralPath $log -Encoding UTF8 -Value "Alpha 5 build and run - $(Get-Date -Format o)"
function Log($line) { Add-Content -LiteralPath $log -Encoding UTF8 -Value "$line"; Write-Host "$line" }
function Run($exe, [string[]]$arguments) {
    $old = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        & $exe @arguments 2>&1 | ForEach-Object { Log "$_" }
        return $LASTEXITCODE
    } finally { $ErrorActionPreference = $old }
}
try {
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if (!$dotnet) { throw 'Install the .NET 11 SDK (x64), then rerun.' }
    $rc = Run $dotnet.Source @('--list-sdks')
    if ($rc -ne 0) { throw "dotnet --list-sdks failed: $rc" }
    $sdks = & $dotnet.Source --list-sdks
    if (!($sdks -match '^11\.')) { throw '.NET 11 SDK is missing.' }
    $projectDir = Join-Path $PSScriptRoot 'source\engine\Launcher\KeplerProbe'
    $project = Join-Path $projectDir 'KeplerProbe.csproj'
    $build = Join-Path $PSScriptRoot 'build'
    New-Item -ItemType Directory -Path $build -Force | Out-Null
    $cs = Join-Path $build 'KeplerCompute.spv'
    $vs = Join-Path $build 'KeplerGraphics.vs.spv'
    $ps = Join-Path $build 'KeplerGraphics.ps.spv'
    $image = Join-Path $PSScriptRoot 'Alpha5_Regression.bmp'
    $cubeVS = Join-Path $build 'KeplerCube.vs.spv'
    $cubePS = Join-Path $build 'KeplerCube.ps.spv'
    $capture720 = Join-Path $PSScriptRoot 'Alpha5_720p.bmp'
    $capture1080 = Join-Path $PSScriptRoot 'Alpha5_1080p.bmp' 
    foreach ($f in @($cs,$vs,$ps,$cubeVS,$cubePS,$capture720,$capture1080,$image,[IO.Path]::ChangeExtension($image,'rgba'))) {
        Remove-Item -LiteralPath $f -ErrorAction SilentlyContinue
    }
    $dxc = $null
    $validator = $null
    if ($env:VULKAN_SDK) {
        $candidate = Join-Path $env:VULKAN_SDK 'Bin\dxc.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $dxc = $candidate }
        $candidate = Join-Path $env:VULKAN_SDK 'Bin\spirv-val.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $validator = $candidate }
    }
    if (!$dxc) {
        $cmd = Get-Command dxc.exe -ErrorAction SilentlyContinue
        if ($cmd) { $dxc = $cmd.Source }
    }
    if (!$dxc) { throw 'DXC not found: use the same Vulkan SDK as Alpha 4.' }
    Log "Shader compiler: $dxc"
    function CompileShader($profile,$entry,$name,$output,[string[]]$extra=@()) {
        $arguments = @('-spirv','-fspv-target-env=vulkan1.2','-T',$profile,'-E',$entry,'-O3','-HV','2021','-Fo',$output,(Join-Path $projectDir $name)) + $extra
        $rc = Run $dxc $arguments
        if ($rc -ne 0 -or !(Test-Path -LiteralPath $output)) { throw "DXC $entry failed ($rc)" }
        if ($validator) {
            $rc = Run $validator @('--target-env','vulkan1.2',$output)
            if ($rc -ne 0) { throw "spirv-val $entry failed ($rc)" }
        }
        Log "SHADER $entry : PASS"
    }
    CompileShader 'cs_6_6' 'MainCs' 'KeplerCompute.hlsl' $cs
    CompileShader 'vs_6_6' 'MainVs' 'KeplerGraphics.hlsl' $vs
    CompileShader 'ps_6_6' 'MainPs' 'KeplerGraphics.hlsl' $ps
    CompileShader 'vs_6_6' 'CubeVs' 'KeplerCube.hlsl' $cubeVS @('-fvk-invert-y')
    CompileShader 'ps_6_6' 'CubePs' 'KeplerCube.hlsl' $cubePS
    if (!$validator) { Log 'spirv-val not found; standalone shader validation skipped.' }
    $rc = Run $dotnet.Source @('build',$project,'-c','Release','-o',$build,'--nologo')
    if ($rc -ne 0) { throw "Build failed: $rc" }
    Log 'BUILD RESULT: PASS'
    $rc = Run $dotnet.Source @((Join-Path $build 'KeplerProbe.dll'),$cs,$vs,$ps,$image)
    Log "Alpha 4 regression exit code: $rc"
    if ($rc -ne 0) { throw "Regression failed ($rc); window test not started." }
    if ($RegressionOnly) { Log "Alpha 5 window test skipped by request."; exit 0 }
    Log 'Starting real-time Vulkan window; press F1/F2 to change render resolution, Esc to finish.'
    $windowArgs = @((Join-Path $build 'KeplerProbe.dll'),'--window',$cubeVS,$cubePS,$PSScriptRoot)
    if ($Smoke) { $windowArgs += '--smoke' }
    if ($Immediate) { $windowArgs += '--immediate' }
    if ($NoSyncValidation) { $windowArgs += '--no-sync-validation' }
    $rc = Run $dotnet.Source $windowArgs
    Log "Window probe exit code: $rc"
    if ($rc -eq 0) { Log 'ALPHA 5 SUITE RESULT: PASS' } else { Log 'ALPHA 5 SUITE RESULT: FAIL' }
    exit $rc
} catch {
    Log "ERROR: $_"
    exit 1
}
