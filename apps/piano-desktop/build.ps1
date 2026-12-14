param(
    [string]$Dotnet = 'dotnet',
    [string]$Version = '0.5.0',
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/tools/assert-desktop-available.ps1"
Set-Location $PSScriptRoot
if ($Version -notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$') { throw 'Use a semantic version, for example 0.1.0.' }
function Run-Native([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program exited with $LASTEXITCODE" }
}
Run-Native 'npm.cmd' @('ci', '--no-fund', '--no-audit')
Run-Native 'node' @('tools/export-crystal.mjs')
Run-Native 'node' @('tools/test-studio.mjs')
Run-Native 'node' @('tools/test-color.mjs')
Run-Native 'node' @('tools/build-instruments.mjs')
Run-Native 'node' @('tools/build-harmony.mjs')
Run-Native 'node' @('tools/test-harmony.mjs')
Run-Native 'node' @('tools/test-collection.mjs')
Run-Native 'node' @('tools/test-space-bed.mjs')
Run-Native 'node' @('tools/test-themes.mjs')
Run-Native 'node' @('tools/build-icon.mjs')
if (-not $SkipTests) {
    Run-Native 'node' @('tools/test-native-source-hash.mjs')
    Run-Native $Dotnet @('run', '--project', '../arsenal-engine/Tests/Arsenal.Engine.Tests.csproj', '-c', 'Release')
    Run-Native $Dotnet @('run', '--project', 'Tests/Piano.Tests.csproj', '-c', 'Release')
    Run-Native $Dotnet @('run', '--project', '../piano-scripting/Tests/Piano.Scripting.Tests.csproj', '-c', 'Release', '--', 'Assets')
}
Run-Native $Dotnet @('restore', 'Arsenal.Piano.csproj', '--locked-mode')
# A unique staging folder cannot pick up stale files from an earlier release.
$stage = Join-Path $PSScriptRoot ('artifacts/stage-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $stage 'Arsenal Piano'
Run-Native $Dotnet @('publish', 'Arsenal.Piano.csproj', '--no-restore', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none', '-p:DebugSymbols=false', "-p:Version=$Version", '-o', $package)
Copy-Item -LiteralPath '../../LICENSE','../../NOTICE','README.md','VERIFICATION.md','HDR-QUALITY.md','THEMES.md','HARMONY.md','STARRY-BED.md','THIRD-PARTY-NOTICES.md' -Destination $package
Copy-Item -LiteralPath 'licenses' -Destination $package -Recurse
Copy-Item -LiteralPath 'packages.lock.json','package-lock.json' -Destination $package
Copy-Item -LiteralPath 'Assets/collection/catalog.json' -Destination (Join-Path $package 'asset-provenance.json')
Copy-Item -LiteralPath 'Assets/harmony-provenance.json' -Destination $package
if (-not $SkipTests) {
    $probe = Join-Path $stage 'harmony-test-profile'
    $test = Start-Process -FilePath (Join-Path $package 'Arsenal Piano.exe') -ArgumentList ('--test-harmony --data-dir "' + $probe + '"') -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode -ne 0) { throw "Packaged harmony checks failed; inspect $probe" }
}
$metadata = [ordered]@{
    application = 'Arsenal Piano'; version = $Version; platform = 'win-x64'
    sourceCommit = (& git rev-parse HEAD).Trim(); builtUtc = [DateTime]::UtcNow.ToString('o')
    sourceDirty = [bool](& git status --porcelain -- . ../arsenal-engine ../piano-core ../piano-scripting ../piano-d3d12 ../arsenal-engine-d3d12 ../piano-render-lab ../../arsenal/web/piano.js ../../arsenal/web/piano ../../.github/workflows/piano-windows.yml)
    assetSha256 = (Get-FileHash 'Assets/collection/catalog.json' -Algorithm SHA256).Hash.ToLowerInvariant()
    harmonySha256 = (Get-FileHash 'Assets/harmony.js' -Algorithm SHA256).Hash.ToLowerInvariant()
    runtimeSha256 = (Get-FileHash 'Assets/instruments.js' -Algorithm SHA256).Hash.ToLowerInvariant()
    executableSha256 = (Get-FileHash (Join-Path $package 'Arsenal Piano.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
}
$metadata | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $package 'build-info.json') -Encoding utf8
$zip = Join-Path $PSScriptRoot "artifacts/Arsenal-Piano-$Version-win-x64.zip"
Compress-Archive -LiteralPath $package -DestinationPath $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Write-Host "Portable release: $zip"
Write-Host "Executable: $(Join-Path $package 'Arsenal Piano.exe')"
