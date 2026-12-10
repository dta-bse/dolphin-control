param([ValidatePattern('^v\d+\.\d+\.\d+([-.][a-zA-Z0-9.]+)?$')][string]$Tag='v0.1.8')
$ErrorActionPreference='Stop'
$sourceRoot=Split-Path -Parent $PSScriptRoot
$stage=Join-Path $PSScriptRoot ('staging\'+[Guid]::NewGuid().ToString('N'))
$dist=Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $stage,$dist -Force | Out-Null
function Copy-AppFile([string]$Source,[string]$Relative) {
    $target=Join-Path $stage $Relative
    [IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
    Copy-Item -LiteralPath $Source -Destination $target
}
$binary=Join-Path $sourceRoot 'Binary\x64'
Copy-AppFile (Join-Path $binary 'Dolphin.exe') 'Dolphin-x64\Dolphin.exe'
Copy-AppFile (Join-Path $binary 'DolphinTool.exe') 'Dolphin-x64\DolphinTool.exe'
[IO.File]::WriteAllText((Join-Path $stage 'Dolphin-x64\portable.txt'),'')
foreach($file in Get-ChildItem -LiteralPath $binary -File -Filter '*.dll'){Copy-AppFile $file.FullName ('Dolphin-x64\'+$file.Name)}
Copy-AppFile (Join-Path $binary 'qt.conf') 'Dolphin-x64\qt.conf'
foreach($folder in @('QtPlugins')) {
    Copy-Item -LiteralPath (Join-Path $binary $folder) -Destination (Join-Path $stage ('Dolphin-x64\'+$folder)) -Recurse
}
Copy-Item -LiteralPath (Join-Path $sourceRoot 'Data\Sys') -Destination (Join-Path $stage 'Dolphin-x64\Sys') -Recurse
Copy-AppFile (Join-Path $sourceRoot 'COPYING') 'LICENSE.txt'
foreach($name in @('DolphinPanel.exe','templates.json','Install-Shortcut.ps1','FUN-CONTROLS.txt')) {Copy-AppFile (Join-Path $PSScriptRoot ('Panel\'+$name)) ('Panel\'+$name)}
$templates=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Panel\templates.json') -Raw | ConvertFrom-Json
foreach($template in $templates){Copy-AppFile (Join-Path $PSScriptRoot ('Panel\Profiles\'+$template.File)) ('Panel\Profiles\'+$template.File)}
Copy-AppFile (Join-Path $PSScriptRoot 'Panel\Assets\original-dolphin.ico') 'Panel\Assets\original-dolphin.ico'
foreach($name in @('Update.ps1','Apply-Update.ps1','Install-MCP.ps1')){Copy-AppFile (Join-Path $PSScriptRoot $name) ('ControlDeck\'+$name)}
foreach($name in @('package.json','package-lock.json','server.mjs','bridge.mjs','check.mjs')){Copy-AppFile (Join-Path $PSScriptRoot ('mcp\'+$name)) ('ControlDeck\mcp\'+$name)}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'mcp\node_modules') -Destination (Join-Path $stage 'ControlDeck\mcp\node_modules') -Recurse
$commit=git -C $sourceRoot rev-parse HEAD
if($LASTEXITCODE -ne 0){throw 'Cannot identify the source commit.'}
$summary=git -C $sourceRoot log -1 --format=%s
$versionText=@{tag=$Tag;commit=$commit;base='Dolphin 2509';source="https://github.com/dta-bse/dolphin-control/commit/$commit"} | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $stage 'ControlDeck\version.json'),$versionText)
$zip=Join-Path $dist 'dolphin-control-win-x64.zip'
if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip}
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($file in Get-ChildItem -LiteralPath $stage -File -Recurse) {
        $relative=$file.FullName.Substring($stage.Length+1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {$archive.Dispose()}
$manifestText=@{tag=$Tag;commit=$commit;summary=$summary;sha256=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant();asset='dolphin-control-win-x64.zip';source="https://github.com/dta-bse/dolphin-control/commit/$commit"} | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $dist 'dolphin-control-release.json'),$manifestText)
Write-Output $zip
