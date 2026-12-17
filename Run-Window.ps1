param([switch]$Smoke,[switch]$Immediate,[switch]$NoSyncValidation)
Set-Location -LiteralPath $PSScriptRoot
$log = Join-Path $PSScriptRoot 'Kepler_Alpha5_Window.txt'
Set-Content -LiteralPath $log -Encoding UTF8 -Value "Alpha 5 window-only run - $(Get-Date -Format o)"
$build = Join-Path $PSScriptRoot 'build'
foreach ($file in @('KeplerProbe.dll','KeplerCube.vs.spv','KeplerCube.ps.spv')) {
    if (!(Test-Path -LiteralPath (Join-Path $build $file))) {
        Write-Host "Missing $file. Run BUILD_AND_TEST.cmd."
        exit 1
    }
}
$arguments=@((Join-Path $build 'KeplerProbe.dll'),'--window',(Join-Path $build 'KeplerCube.vs.spv'),(Join-Path $build 'KeplerCube.ps.spv'),$PSScriptRoot)
if ($Smoke) { $arguments += '--smoke' }
if ($Immediate) { $arguments += '--immediate' }
if ($NoSyncValidation) { $arguments += '--no-sync-validation' }
Remove-Item -LiteralPath (Join-Path $PSScriptRoot 'Alpha5_720p.bmp'),(Join-Path $PSScriptRoot 'Alpha5_1080p.bmp') -ErrorAction SilentlyContinue
& dotnet @arguments 2>&1 | ForEach-Object { Write-Host "$_"; Add-Content -LiteralPath $log -Encoding UTF8 -Value "$_" }
$rc=$LASTEXITCODE
Add-Content -LiteralPath $log -Encoding UTF8 -Value "Window probe exit code: $rc"
exit $rc
