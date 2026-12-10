param([switch]$Stage)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (Get-Process -Name DolphinPanel -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $PSScriptRoot 'DolphinPanel.exe') }) { $Stage = $true }
$buildFile = Join-Path $PSScriptRoot $(if($Stage){'DolphinPanel.next.exe'}else{'DolphinPanel.exe'})
$compileArgs = @('/nologo','/target:winexe',('/out:' + $buildFile),'/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Web.Extensions.dll',(Join-Path $PSScriptRoot 'DolphinPanel.cs'),(Join-Path $PSScriptRoot 'DeckDesign.cs'),(Join-Path $PSScriptRoot 'FunTools.cs'),(Join-Path $PSScriptRoot 'FunLab.cs'))
$compileArgs += Join-Path $PSScriptRoot 'ControlDeck.cs'
$compileArgs += Join-Path $PSScriptRoot 'PanelTheme.cs'
$compileArgs += Join-Path $PSScriptRoot 'LibraryCache.cs'
$compileArgs += Join-Path $PSScriptRoot 'PanelChecks.cs'
$compileArgs += '/reference:System.Net.Http.dll'
$compileArgs += Join-Path $PSScriptRoot 'LibraryArtwork.cs'
$compileArgs += Join-Path $PSScriptRoot 'ReleaseStatus.cs'
$compileArgs += Join-Path $PSScriptRoot 'SportsAudio.cs'
$compileArgs += Join-Path $PSScriptRoot 'ConsoleSystems.cs'
$iconPath = Join-Path $PSScriptRoot 'Assets\original-dolphin.ico'
if (Test-Path -LiteralPath $iconPath) { $compileArgs += '/win32icon:' + $iconPath }
& $compiler @compileArgs
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
$check = Start-Process -FilePath $buildFile -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path $PSScriptRoot 'panel.log') -Tail 15; throw 'Self-test failed. See panel.log.' }
Get-Content -LiteralPath (Join-Path $PSScriptRoot 'self-test-result.json')
$funCheck = Start-Process -FilePath $buildFile -ArgumentList '--fun-self-test' -WindowStyle Hidden -Wait -PassThru
if ($funCheck.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path $PSScriptRoot 'panel.log') -Tail 15; throw 'Fun-controls self-test failed. See panel.log.' }
Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fun-test-result.json')
$labCheck = Start-Process -FilePath $buildFile -ArgumentList '--fun-lab-test' -WindowStyle Hidden -Wait -PassThru
if ($labCheck.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path $PSScriptRoot 'panel.log') -Tail 15; throw 'Fun-lab self-test failed. See panel.log.' }
Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fun-lab-test-result.json')
if($Stage){Write-Output ('Built update: '+$buildFile)}
$uiCheck = Start-Process -FilePath $buildFile -ArgumentList '--ui-check' -WindowStyle Hidden -Wait -PassThru
if($uiCheck.ExitCode -ne 0){Get-Content -LiteralPath (Join-Path $PSScriptRoot 'panel.log') -Tail 15;throw 'Panel rendering check failed.'}
Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ui-check-result.json')
