param([switch]$SkipNative)
$ErrorActionPreference='Stop'
$sourceRoot=Split-Path -Parent $PSScriptRoot
Push-Location $sourceRoot
try {
    # Run companion checks first, with source system data and no installed games or personal config.
    $previousRoot=$env:DOLPHIN_ROOT
    $testRoot=Join-Path ([IO.Path]::GetTempPath()) ('DolphinPanelTests-'+[Guid]::NewGuid().ToString('N'))
    $testSys=Join-Path $testRoot 'Dolphin-x64\Sys'
    [IO.Directory]::CreateDirectory((Split-Path -Parent $testSys)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'Data\Sys') -Destination (Split-Path -Parent $testSys) -Recurse
    try {
        $env:DOLPHIN_ROOT=$testRoot
        & (Join-Path $PSScriptRoot 'Panel\Build.ps1')
    } finally {$env:DOLPHIN_ROOT=$previousRoot}
    Push-Location (Join-Path $PSScriptRoot 'mcp')
    try {
        npm ci --omit=dev --ignore-scripts --no-audit --no-fund --fetch-timeout=30000 --fetch-retries=1
        if($LASTEXITCODE -ne 0){throw 'MCP dependency setup failed.'}
        npm test
        if($LASTEXITCODE -ne 0){throw 'MCP tests failed.'}
    } finally {Pop-Location}
    python (Join-Path $PSScriptRoot 'source_guard.py')
    if($LASTEXITCODE -ne 0){throw 'Source-only guard failed.'}
    & (Join-Path $PSScriptRoot 'tests\Update.Tests.ps1')
    if(-not $SkipNative) {
        $nativeMarker=Join-Path $sourceRoot 'Binary\x64\control-deck-native-build.json'
        if(Test-Path -LiteralPath $nativeMarker){Remove-Item -LiteralPath $nativeMarker}
        git submodule update --init --recursive --depth 1 --jobs 8
        if($LASTEXITCODE -ne 0){throw 'Submodule setup failed.'}
        $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        $msbuild=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if(-not $msbuild){throw 'Visual Studio 2022 Build Tools with C++ and Windows SDK 22621 or newer are required.'}
        & $msbuild Source\dolphin-emu.sln /m:4 '/t:Dolphin;DolphinTool' /p:Configuration=Release /p:Platform=x64 /p:AutoUpdate=false /v:minimal /nologo
        if($LASTEXITCODE -ne 0){throw 'Native Dolphin build failed.'}
        @{source=(git rev-parse HEAD:Source);configuration='Release/x64/AutoUpdate=false'} | ConvertTo-Json | Set-Content -LiteralPath $nativeMarker -Encoding UTF8
    }
    if(Test-Path -LiteralPath (Join-Path $sourceRoot 'Binary\x64\Dolphin.exe')) { & (Join-Path $PSScriptRoot 'tests\Native.Check.ps1') }
} finally {Pop-Location}
