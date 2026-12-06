param([switch]$SkipNative)
$ErrorActionPreference='Stop'
$sourceRoot=Split-Path -Parent $PSScriptRoot
Push-Location $sourceRoot
try {
    if(-not $SkipNative) {
        git submodule update --init --recursive --depth 1 --jobs 8
        if($LASTEXITCODE -ne 0){throw 'Submodule setup failed.'}
        $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        $msbuild=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if(-not $msbuild){throw 'Visual Studio 2022 Build Tools with C++ and Windows SDK 22621 or newer are required.'}
        & $msbuild Source\dolphin-emu.sln /m:4 /t:Dolphin /p:Configuration=Release /p:Platform=x64 /p:AutoUpdate=false /v:minimal /nologo
        if($LASTEXITCODE -ne 0){throw 'Native Dolphin build failed.'}
    }
    & (Join-Path $PSScriptRoot 'Panel\Build.ps1')
    Push-Location (Join-Path $PSScriptRoot 'mcp')
    try {
        npm ci --omit=dev --ignore-scripts --no-audit --no-fund
        if($LASTEXITCODE -ne 0){throw 'MCP dependency setup failed.'}
        npm test
        if($LASTEXITCODE -ne 0){throw 'MCP tests failed.'}
    } finally {Pop-Location}
    python (Join-Path $PSScriptRoot 'source_guard.py')
    if($LASTEXITCODE -ne 0){throw 'Source-only guard failed.'}
    & (Join-Path $PSScriptRoot 'tests\Update.Tests.ps1')
    if(Test-Path -LiteralPath (Join-Path $sourceRoot 'Binary\x64\Dolphin.exe')) { & (Join-Path $PSScriptRoot 'tests\Native.Check.ps1') }
} finally {Pop-Location}
