$ErrorActionPreference='Stop'
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('ArsenalLauncherTest-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
$source=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Copy-Item (Join-Path $source 'start-current.ps1'),(Join-Path $source 'launch-paths.ps1') -Destination $testRoot
$launcher=Join-Path $testRoot 'start-current.ps1'
$global:PianoLauncherTestState=@{mode='watcher';launches=0;killed=$false}
function Start-Process {
    param($FilePath,$ArgumentList,$WindowStyle,[switch]$PassThru,$RedirectStandardOutput,$RedirectStandardError)
    if($RedirectStandardOutput){throw [IO.IOException]::new('Simulated locked builder log')}
    $global:PianoLauncherTestState.launches++
    $global:PianoLauncherTestState.arguments=$ArgumentList
    $mock=[pscustomobject]@{Id=424242;HasExited=$false}
    $mock | Add-Member ScriptMethod Kill {$global:PianoLauncherTestState.killed=$true}
    $mock | Add-Member ScriptMethod WaitForExit {}
    return $mock
}
function Get-CimInstance {
    param($ClassName,$Filter)
    if($global:PianoLauncherTestState.launches -gt 0 -and !$global:PianoLauncherTestState.killed){return [pscustomobject]@{ExecutablePath=$global:PianoLauncherTestState.fakeExe;CommandLine=$global:PianoLauncherTestState.arguments}}
}
function Move-Item {
    param($LiteralPath,$Destination,[switch]$Force)
    if($global:PianoLauncherTestState.mode -eq 'receipt' -and $Destination.EndsWith('session.json')){throw [IO.IOException]::new('Simulated receipt failure')}
    Microsoft.PowerShell.Management\Move-Item -LiteralPath $LiteralPath -Destination $Destination -Force:$Force
}
try {
    # No real application or MIDI device is opened: process commands are mocks.
    $global:PianoLauncherTestState.fakeExe=Join-Path $testRoot 'fake.exe';Set-Content -LiteralPath $global:PianoLauncherTestState.fakeExe -Value 'fixture'
    $builder=Join-Path $testRoot 'builder.mjs';Set-Content -LiteralPath $builder -Value 'fixture'
    $global:PianoLauncherTestState.dataRoot=Join-Path $testRoot 'profile'
    [ordered]@{schema=1;executable=$global:PianoLauncherTestState.fakeExe;dataRoot=$global:PianoLauncherTestState.dataRoot;builder=$builder} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $testRoot 'current-host.json')
    & $launcher -PreviewRoot $testRoot -NoDemo -NoMidi
    $receipt=Get-Content (Join-Path $testRoot 'session.json') -Raw | ConvertFrom-Json
    if($receipt.appPid -ne 424242 -or $global:PianoLauncherTestState.killed){throw 'Watcher failure lost the app receipt'}
    if($global:PianoLauncherTestState.arguments -notmatch '--no-midi'){throw 'Diagnostic launch can open hardware MIDI'}
    if($receipt.executable -ne [Arsenal.Piano.LaunchPath]::Resolve($global:PianoLauncherTestState.fakeExe)){throw 'Receipt contains a redirected logical path'}
    & $launcher -PreviewRoot $testRoot -NoDemo
    if($global:PianoLauncherTestState.launches -ne 1){throw 'Watcher failure allowed a duplicate owner'}
    Write-Output 'PASS watcher startup failure retains receipt and prevents duplicate launch'
    Remove-Item -LiteralPath (Join-Path $testRoot 'session.json')
    $global:PianoLauncherTestState.mode='receipt';$global:PianoLauncherTestState.launches=0
    $rejected=$false
    try {& $launcher -PreviewRoot $testRoot -NoDemo -NoErrorDialog}catch{$rejected=$true}
    if(!$rejected -or !$global:PianoLauncherTestState.killed -or $global:PianoLauncherTestState.launches -ne 1){throw 'Receipt failure did not roll back the new process'}
    Write-Output 'PASS initial receipt failure closes only the newly launched process'
    $missing=Join-Path $testRoot 'missing-manifest';New-Item -ItemType Directory -Path $missing | Out-Null
    $rejected=$false
    try {& $launcher -PreviewRoot $missing -NoErrorDialog}catch{$rejected=$true}
    if(!$rejected -or !(Test-Path -LiteralPath (Join-Path $testRoot 'launch-error.log'))){throw 'Missing manifest did not retain launch diagnostics'}
    Write-Output 'PASS missing manifest reports failure with a durable error log'
} finally {
    $resolved=[IO.Path]::GetFullPath($testRoot);$prefix=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or !(Split-Path $resolved -Leaf).StartsWith('ArsenalLauncherTest-')){throw 'Unexpected test cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

