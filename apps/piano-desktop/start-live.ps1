param(
    [string]$Dotnet = 'dotnet',
    [string]$PreviewRoot = (Join-Path $env:LOCALAPPDATA 'ArsenalPianoBuild\LivePreview'),
    [string]$DataRoot = (Join-Path $env:LOCALAPPDATA 'Arsenal Piano Live Preview'),
    [switch]$NoDemo,
    [switch]$BuildOnly
)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. (Join-Path $PSScriptRoot 'launch-paths.ps1')
function Run-Native([string]$Program,[string[]]$Arguments){& $Program @Arguments;if($LASTEXITCODE -ne 0){throw "$Program exited with $LASTEXITCODE"}}
if(!(Test-Path 'node_modules/esbuild')){Run-Native 'npm.cmd' @('ci','--no-fund','--no-audit')}
if(!(Test-Path 'Assets/instruments.js') -or !(Test-Path 'Assets/collection/catalog.json') -or !(Test-Path 'Assets/harmony.js') -or !(Test-Path 'Assets/crystal.scene.json.gz')){Run-Native 'npm.cmd' @('run','assets')}
Run-Native 'node' @('tools/build-vfx.mjs')
New-Item -ItemType Directory -Path $PreviewRoot,$DataRoot -Force | Out-Null
$PreviewRoot=Resolve-PianoLaunchPath $PreviewRoot
$DataRoot=Resolve-PianoLaunchPath $DataRoot
# Preview profiles are separate. The first window cannot take a MIDI port away
# from a performance already running in the released app.
$settingsPath=Join-Path $DataRoot 'settings.json'
if(!(Test-Path -LiteralPath $settingsPath)){
    $saved=Join-Path $env:LOCALAPPDATA 'Arsenal Piano\settings.json'
    $settings=if(Test-Path -LiteralPath $saved){Get-Content -LiteralPath $saved -Raw | ConvertFrom-Json}else{[pscustomobject]@{Version=1;Input='';Output=''}}
    $settings.Input='';$settings.Output=''
    $settings | ConvertTo-Json | Set-Content -LiteralPath $settingsPath -Encoding utf8
}
# A successful one-shot build proves actual OS lock ownership, not just a stale PID.
Run-Native 'node' @('tools/live-preview.mjs','--root',$PreviewRoot,'--once')
# Every native host build has its own directory; an open preview is never overwritten.
$hostDirectory=Join-Path $PreviewRoot ('hosts\'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6))
Run-Native $Dotnet @('publish','Arsenal.Piano.csproj','-c','Release','--self-contained','true','-p:PublishSingleFile=true','-p:DebugType=none','-o',$hostDirectory,'-v','quiet')
$executable=Join-Path $hostDirectory 'Arsenal Piano.exe'
[ordered]@{schema=1;executable=$executable;dataRoot=$DataRoot;builder=(Join-Path $PSScriptRoot 'tools\live-preview.mjs');publishedUtc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PreviewRoot 'current-host.json.tmp') -Encoding utf8
Move-Item -LiteralPath (Join-Path $PreviewRoot 'current-host.json.tmp') -Destination (Join-Path $PreviewRoot 'current-host.json') -Force
if($BuildOnly){Write-Output $executable;return}
& (Join-Path $PSScriptRoot 'start-current.ps1') -PreviewRoot $PreviewRoot -DataRoot $DataRoot -NoDemo:$NoDemo
Write-Output "Live Preview started. Scene > Live Preview shows updates and errors. F9 retries; F5 stops the demo."
