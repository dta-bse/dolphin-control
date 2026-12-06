$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$temporary=Join-Path ([IO.Path]::GetTempPath()) ('DolphinUpdateTest-'+[Guid]::NewGuid().ToString('N'))
$root=Join-Path $temporary 'install'
$payload=Join-Path $temporary 'payload'
function Put([string]$Base,[string]$Relative,[string]$Text) {
    $file=Join-Path $Base $Relative
    [IO.Directory]::CreateDirectory((Split-Path -Parent $file)) | Out-Null
    [IO.File]::WriteAllText($file,$Text)
}
function Assert([bool]$Condition,[string]$Message) {if(-not $Condition){throw $Message}}
function Archive([string]$Path) {
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::Open($Path,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($file in Get-ChildItem -LiteralPath $payload -File -Recurse) {
            $name=$file.FullName.Substring($payload.Length+1).Replace('\','/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$name) | Out-Null
        }
    }finally{$zip.Dispose()}
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}
Put $root 'Dolphin-x64\Dolphin.exe' 'old-app'
Put $root 'Dolphin-x64\User\Config\sentinel.txt' 'private settings'
Put $root 'ROMS\sentinel.txt' 'library sentinel'
Put $root 'Panel\settings.json' '{"private":true}'
Put $root 'Panel\templates.json' '[{"Key":"base","Title":"old"},{"Key":"custom-owner","Title":"keep me"}]'
Put $payload 'Dolphin-x64\Dolphin.exe' 'new-app'
Put $payload 'Panel\DolphinPanel.exe' 'new-panel'
Put $payload 'Panel\Install-Shortcut.ps1' '# Test fixture: do not touch real shortcuts.'
Put $payload 'Panel\templates.json' '[{"Key":"base","Title":"new"}]'
Put $payload 'ControlDeck\version.json' '{"tag":"v0.1.0"}'
Put $payload 'ControlDeck\mcp\server.mjs' '// test fixture'
$package=Join-Path $temporary 'valid.zip';$hash=Archive $package
& (Join-Path $project 'Apply-Update.ps1') -Root $root -Package $package -ExpectedSha256 $hash -WaitSeconds 0
Assert ((Get-Content -LiteralPath (Join-Path $root 'Dolphin-x64\Dolphin.exe') -Raw) -eq 'new-app') 'App update failed.'
Assert ((Get-Content -LiteralPath (Join-Path $root 'Dolphin-x64\User\Config\sentinel.txt') -Raw) -eq 'private settings') 'User data changed.'
Assert ((Get-Content -LiteralPath (Join-Path $root 'Panel\settings.json') -Raw) -eq '{"private":true}') 'Personal panel settings changed.'
$templates=Get-Content -LiteralPath (Join-Path $root 'Panel\templates.json') -Raw | ConvertFrom-Json
Assert (@($templates | Where-Object Key -eq 'custom-owner').Count -eq 1) 'Custom presets lost.'
Put $payload 'Dolphin-x64\User\forbidden.txt' 'must never install'
$package=Join-Path $temporary 'forbidden.zip';$hash=Archive $package
$rejected=$false
try{& (Join-Path $project 'Apply-Update.ps1') -Root $root -Package $package -ExpectedSha256 $hash -WaitSeconds 0}catch{$rejected=$true}
Assert $rejected 'Runtime overwrite was accepted.'
Assert (-not (Test-Path -LiteralPath (Join-Path $root 'Dolphin-x64\User\forbidden.txt'))) 'Forbidden entry was installed.'
Remove-Item -LiteralPath (Join-Path $payload 'Dolphin-x64\User\forbidden.txt')
Put $root 'ControlDeck\mcp\blocked' 'file blocks directory creation'
Put $payload 'ControlDeck\mcp\blocked\child.mjs' '// fail after earlier files have installed'
Put $payload 'Dolphin-x64\Dolphin.exe' 'must roll back'
$package=Join-Path $temporary 'rollback.zip';$hash=Archive $package
$rejected=$false
try{& (Join-Path $project 'Apply-Update.ps1') -Root $root -Package $package -ExpectedSha256 $hash -WaitSeconds 0}catch{$rejected=$true}
Assert $rejected 'Expected install failure did not occur.'
Assert ((Get-Content -LiteralPath (Join-Path $root 'Dolphin-x64\Dolphin.exe') -Raw) -eq 'new-app') 'App rollback failed.'
Write-Output 'PASS: verified update, user-data preservation, custom preset merge, runtime-path rejection, transactional rollback.'
