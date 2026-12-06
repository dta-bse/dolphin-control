param(
    [Parameter(Mandatory)][string]$Root,
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedSha256,
    [int]$WaitSeconds = 3600,
    [switch]$ReopenPanel
)
$ErrorActionPreference = 'Stop'
$rootPath = [IO.Path]::GetFullPath($Root).TrimEnd('\')
if ($rootPath -eq [IO.Path]::GetPathRoot($rootPath).TrimEnd('\') -or -not (Test-Path -LiteralPath (Join-Path $rootPath 'Dolphin-x64\Dolphin.exe'))) { throw 'Choose an existing Dolphin Control installation folder.' }
if ((Get-FileHash -LiteralPath $Package -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Update checksum mismatch.' }
$statusPath = Join-Path $rootPath 'ControlDeck\update-status.json'
$staging = Join-Path $rootPath ('Updates\stage-'+[Guid]::NewGuid().ToString('N'))
$backup = Join-Path $rootPath ('Backups\ControlDeck\'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$mutexDigest=[Security.Cryptography.SHA256]::Create()
try{$mutexKey=[BitConverter]::ToString($mutexDigest.ComputeHash([Text.Encoding]::UTF8.GetBytes($rootPath.ToLowerInvariant()))).Replace('-','')}finally{$mutexDigest.Dispose()}
$mutex = New-Object Threading.Mutex($false,('Local\DolphinControlUpdater-'+$mutexKey))
$ownsMutex = $false
$installed = New-Object Collections.Generic.List[object]
function Write-Status([string]$State,[string]$Message) {
    [IO.Directory]::CreateDirectory((Split-Path -Parent $statusPath)) | Out-Null
    @{state=$State;message=$Message;worker=$PID;time=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath $statusPath -Encoding UTF8
}
function Safe-Destination([string]$Relative,[string]$Base) {
    if ($Relative -match '(^|/)(User|ROMS|NAND|StateSaves|Backups|Requests|CheatCatalog|covers)(/|$)' -or $Relative -match '\.(iso|rvz|wbfs|wad|gcz|gcm|wia|ciso|sav|raw|pem|key)$' -or $Relative -match '(^|/)(settings\.json|\.env[^/]*)$') { throw "Forbidden update entry: $Relative" }
    if ($Relative -notmatch '^(Dolphin-x64/(Dolphin(Tool)?\.exe|[^/]+\.dll|qt\.conf|portable\.txt|Sys/.+|QtPlugins/.+\.dll|Licenses/.+)|Panel/(DolphinPanel\.exe|templates\.json|Profiles/[a-z0-9-]+\.ini|Assets/original-dolphin\.ico|Install-Shortcut\.ps1|FUN-CONTROLS\.txt)|ControlDeck/(version\.json|Update\.ps1|Apply-Update\.ps1|Install-MCP\.ps1|mcp/.+)|LICENSE\.txt)$') { throw "Unexpected update entry: $Relative" }
    $resolved = [IO.Path]::GetFullPath((Join-Path $Base $Relative.Replace('/','\')))
    if (-not $resolved.StartsWith($Base.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Update entry escapes the installation folder.' }
    $resolved
}
try {
    $ownsMutex = $mutex.WaitOne(0)
    if (-not $ownsMutex) { throw 'Another Dolphin update is already queued.' }
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    [IO.Directory]::CreateDirectory($staging) | Out-Null
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
    $files = New-Object Collections.Generic.List[string]
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName.EndsWith('/')) { continue }
            if ($entry.FullName.Contains('\') -or $entry.FullName.Contains(':') -or $entry.FullName.Split('/') -contains '..') { throw 'Invalid update path.' }
            $destination = Safe-Destination $entry.FullName $staging
            [IO.Directory]::CreateDirectory((Split-Path -Parent $destination)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$destination,$false)
            $files.Add($entry.FullName)
        }
    } finally { $archive.Dispose() }
    foreach ($required in @('Dolphin-x64/Dolphin.exe','Panel/DolphinPanel.exe','ControlDeck/version.json','ControlDeck/mcp/server.mjs')) { if (-not $files.Contains($required)) { throw "Incomplete update: $required" } }
    $pendingVersion = Get-Content -LiteralPath (Join-Path $staging 'ControlDeck\version.json') -Raw | ConvertFrom-Json
    if ($pendingVersion.tag -notmatch '^v\d+\.\d+\.\d+([-.][a-zA-Z0-9.]+)?$') { throw 'Invalid update version.' }
    Write-Status 'waiting' 'Update verified. Close Dolphin and the panel to finish.'
    $deadline = [DateTime]::UtcNow.AddSeconds($WaitSeconds)
    do {
        $active = @(Get-Process Dolphin,DolphinPanel -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($rootPath+'\',[StringComparison]::OrdinalIgnoreCase) })
        if ($active.Count -eq 0) { break }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Update wait expired. Click Update again when Dolphin is closed.' }
        Start-Sleep -Milliseconds 500
    } while ($true)
    Write-Status 'installing' 'Installing the verified app files.'
    foreach ($relative in $files) {
        $target = Safe-Destination $relative $rootPath
        $source = Safe-Destination $relative $staging
        $prior = Test-Path -LiteralPath $target
        if ($prior) {
            $saved = Join-Path $backup $relative.Replace('/','\')
            [IO.Directory]::CreateDirectory((Split-Path -Parent $saved)) | Out-Null
            Copy-Item -LiteralPath $target -Destination $saved
        }
        if ($relative -eq 'Panel/templates.json' -and $prior) {
            Add-Type -AssemblyName System.Web.Extensions
            $serializer=New-Object Web.Script.Serialization.JavaScriptSerializer
            $merged=New-Object Collections.Generic.List[object]
            $keys=New-Object 'Collections.Generic.HashSet[string]'
            foreach($item in $serializer.DeserializeObject([IO.File]::ReadAllText($source))) {
                $merged.Add($item);[void]$keys.Add($item['Key'])
            }
            foreach($item in $serializer.DeserializeObject([IO.File]::ReadAllText($target))) {
                if(-not $keys.Contains($item['Key'])){$merged.Add($item)}
            }
            [IO.File]::WriteAllText($source,$serializer.Serialize($merged.ToArray()))
        }
        [IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
        $installed.Add([PSCustomObject]@{Target=$target;Prior=$prior;Relative=$relative})
        Copy-Item -LiteralPath $source -Destination $target -Force
    }
    & (Join-Path $rootPath 'Panel\Install-Shortcut.ps1') | Out-Null
    Write-Status 'installed' ("Installed "+$pendingVersion.tag+". Previous app files are backed up.")
} catch {
    for ($index=$installed.Count-1; $index -ge 0; $index--) {
        $file=$installed[$index]
        if ($file.Prior) { Copy-Item -LiteralPath (Join-Path $backup $file.Relative.Replace('/','\')) -Destination $file.Target -Force }
        elseif (Test-Path -LiteralPath $file.Target) { Remove-Item -LiteralPath $file.Target }
    }
    if($ownsMutex){Write-Status 'failed' $_.Exception.Message}
    throw
} finally {
    if ($ownsMutex) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
if($ReopenPanel){
    $panel=Join-Path $rootPath 'Panel\DolphinPanel.exe'
    Start-Process -FilePath $panel -WorkingDirectory (Split-Path -Parent $panel)
}
