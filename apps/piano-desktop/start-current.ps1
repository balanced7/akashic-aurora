param(
    [string]$PreviewRoot = (Join-Path $env:LOCALAPPDATA 'ArsenalPianoBuild\LivePreview'),
    [string]$DataRoot = '',
    [switch]$NoDemo,
    [switch]$NoMidi,
    [switch]$NoErrorDialog
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'launch-paths.ps1')
$launchLock=$null
try {
$PreviewRoot=Resolve-PianoLaunchPath $PreviewRoot
# Desktop shortcuts resolve this pointer at launch, rather than pinning an old EXE.
# Updating the pointer happens only after start-live.ps1 publishes a complete host.
$manifest=Get-Content -LiteralPath (Join-Path $PreviewRoot 'current-host.json') -Raw | ConvertFrom-Json
if($manifest.schema -ne 1 -or !(Test-Path -LiteralPath $manifest.executable -PathType Leaf)){throw 'No published native host. Run start-live.ps1 to build one.'}
$executable=Resolve-PianoLaunchPath $manifest.executable
if(!$DataRoot){$DataRoot=$manifest.dataRoot}
New-Item -ItemType Directory -Path $DataRoot -Force | Out-Null
$DataRoot=Resolve-PianoLaunchPath $DataRoot
    # Serialize rapid double-clicks; never launch competing MIDI owners/builders.
    $launchLock=[IO.File]::Open((Join-Path $PreviewRoot 'launcher.lock'),'OpenOrCreate','ReadWrite','None')
    $sessionPath=Join-Path $PreviewRoot 'session.json'
    if(Test-Path -LiteralPath $sessionPath){
        $previous=Get-Content -LiteralPath $sessionPath -Raw | ConvertFrom-Json
        $running=Get-CimInstance Win32_Process -Filter ('ProcessId = '+[int]$previous.appPid)
        if($running -and $running.ExecutablePath -and $running.CommandLine -and
            (Resolve-PianoLaunchPath $running.ExecutablePath) -eq $previous.executable -and $running.CommandLine.Contains($DataRoot)){
            if($previous.executable -ne $executable){throw 'An earlier preview is still open. Close that window before opening the newly published build.'}
            Write-Output 'Arsenal Piano is already open.';return
        }
    }
    $node=Get-Command node -ErrorAction SilentlyContinue
    $builder=$manifest.builder
    $arguments='--live-preview "'+$PreviewRoot+'" --data-dir "'+$DataRoot+'"'
    if(!$NoDemo){$arguments+=' --demo'}
    if($NoMidi){$arguments+=' --no-midi'}
    # This is the visible application requested by the desktop shortcut.
    $app=Start-Process -FilePath $executable -ArgumentList $arguments -PassThru
    function Save-LaunchSession($watcherId){
        [ordered]@{appPid=$app.Id;watcherPid=$watcherId;executable=$executable;dataRoot=$DataRoot;previewRoot=$PreviewRoot} | ConvertTo-Json | Set-Content -LiteralPath ($sessionPath+'.tmp') -Encoding utf8
        Move-Item -LiteralPath ($sessionPath+'.tmp') -Destination $sessionPath -Force
    }
    # Record the MIDI owner before optional watcher work can fail. If even this
    # receipt cannot be saved, roll back only the process this invocation created.
    try {Save-LaunchSession $null} catch {if(!$app.HasExited){$app.Kill();$app.WaitForExit()};throw}
    $watcher=$null
    try {if($node -and (Test-Path -LiteralPath $builder)){
        $watcher=Start-Process -FilePath $node.Source -ArgumentList ('"'+$builder+'" --root "'+$PreviewRoot+'" --parent-pid '+$app.Id) -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $PreviewRoot 'builder.log') -RedirectStandardError (Join-Path $PreviewRoot 'builder-errors.log')
        $connected=$false
        for($attempt=0;$attempt -lt 50;$attempt++){
            if($watcher.HasExited){break}
            $receipt=Join-Path $PreviewRoot 'builder.lock'
            if((Test-Path -LiteralPath $receipt) -and (Get-Content -LiteralPath $receipt -Raw).Trim() -eq [string]$watcher.Id){$connected=$true;break}
            Start-Sleep -Milliseconds 100
        }
        if(!$connected){Write-Warning ('Live asset builder could not connect. The published app remains usable. '+(Get-Content -LiteralPath (Join-Path $PreviewRoot 'builder-errors.log') -Raw))}
        Save-LaunchSession $watcher.Id
    }} catch {Write-Warning ('Live updates could not start; the published app remains usable. '+$_.Exception.Message)}
    Write-Output ('Arsenal Piano started: '+$executable)
} catch {
    $failure=$_
    $log=Join-Path $PSScriptRoot 'launch-error.log'
    try {Add-Content -LiteralPath $log -Encoding utf8 -Value ("{0:o} {1}" -f [DateTime]::Now,$failure.Exception.Message)} catch {}
    if(!$NoErrorDialog){
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show("Arsenal Piano could not start.`n`n$($failure.Exception.Message)`n`nDetails: $log",'Arsenal Piano','OK','Error') | Out-Null
    }
    throw $failure
} finally {if($launchLock){$launchLock.Dispose()}}
