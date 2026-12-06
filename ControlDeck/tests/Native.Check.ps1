$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$sourceRoot=Split-Path -Parent $project
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('DolphinNativeCheck-'+[Guid]::NewGuid().ToString('N'))
$testUser=Join-Path $testRoot 'Dolphin-x64\User'
$tool=Join-Path $sourceRoot 'Binary\x64\DolphinTool.exe'
if(-not (Test-Path -LiteralPath $tool)){throw 'DolphinTool must be bundled for game discovery.'}
[IO.Directory]::CreateDirectory($testRoot) | Out-Null
$header=New-Object byte[] 65536
[Text.Encoding]::ASCII.GetBytes('TEST01').CopyTo($header,0)
$header[28]=0xC2;$header[29]=0x33;$header[30]=0x9F;$header[31]=0x3D
[Text.Encoding]::ASCII.GetBytes('Synthetic metadata fixture').CopyTo($header,32)
$fixture=Join-Path $testRoot 'synthetic-header.iso'
[IO.File]::WriteAllBytes($fixture,$header)
$metadata=& $tool header -j -i $fixture | ConvertFrom-Json
if($LASTEXITCODE -ne 0 -or $metadata.game_id -ne 'TEST01' -or $metadata.is_wii -isnot [bool] -or $metadata.is_wii){throw 'Bundled DolphinTool metadata or console detection failed.'}
[IO.Directory]::CreateDirectory((Join-Path $testUser 'Config')) | Out-Null
[IO.File]::WriteAllText((Join-Path $testUser 'Config\Dolphin.ini'),"[Analytics]`r`nPermissionAsked = True`r`nEnabled = False`r`n[AutoUpdate]`r`nUpdateTrack = `r`n")
$start=New-Object Diagnostics.ProcessStartInfo
$start.FileName=Join-Path $sourceRoot 'Binary\x64\Dolphin.exe'
$start.Arguments='-u "'+$testUser+'"'
$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.WindowStyle='Hidden'
$start.EnvironmentVariables['DOLPHIN_CONTROL_HEADLESS']='1'
$process=[Diagnostics.Process]::Start($start)
try {
    $endpoint=Join-Path $testUser 'Config\ControlDeck\endpoint.json'
    $watch=[Diagnostics.Stopwatch]::StartNew()
    while(-not (Test-Path -LiteralPath $endpoint) -and -not $process.HasExited -and $watch.ElapsedMilliseconds -lt 15000){Start-Sleep -Milliseconds 100}
    if($process.HasExited){throw ('Native instance exited: '+$process.ExitCode)}
    if(-not (Test-Path -LiteralPath $endpoint)){throw 'Native bridge was not created.'}
    node (Join-Path $project 'mcp\native-check.mjs') --root $testRoot
    if($LASTEXITCODE -ne 0){throw 'Native MCP integration check failed.'}
    $previousRoot=$env:DOLPHIN_ROOT
    $env:DOLPHIN_ROOT=$testRoot
    $assembly=[Reflection.Assembly]::LoadFrom((Join-Path $project 'Panel\DolphinPanel.exe'))
    $type=$assembly.GetType('DolphinPanel.NativeBridge')
    $task=$type.GetMethod('Call').Invoke($null,@('status',@{}))
    $status=$task.GetAwaiter().GetResult()
    if($status['state'] -ne 'stopped'){throw 'Panel native status check failed.'}
    Write-Output 'PASS: bundled DolphinTool synthetic metadata, native MCP and C# panel clients, exact live speed, unlimited, controller reload, invalid-value rejection.'
} finally {
    if(-not $process.HasExited){Stop-Process -Id $process.Id}
    $process.Dispose()
    if(Test-Path variable:previousRoot){$env:DOLPHIN_ROOT=$previousRoot}
}
