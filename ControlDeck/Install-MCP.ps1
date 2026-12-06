param([string]$Root = 'C:\Dolphin')
$ErrorActionPreference='Stop'
$node=(Get-Command node -ErrorAction Stop).Source
$entry=Join-Path $Root 'ControlDeck\mcp\server.mjs'
if (-not (Test-Path -LiteralPath $entry)) { throw 'Install the Control Deck companion files first.' }
if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $entry) 'node_modules\@modelcontextprotocol\sdk'))) {
    Push-Location (Split-Path -Parent $entry)
    try { npm ci --omit=dev --ignore-scripts --no-audit --no-fund; if($LASTEXITCODE -ne 0){throw 'MCP dependency installation failed.'} } finally { Pop-Location }
}
codex mcp add dolphin-control -- $node $entry --root $Root
if ($LASTEXITCODE -ne 0) { throw 'Codex MCP registration failed.' }
Write-Output 'Dolphin MCP registered. Existing chats may need their MCP connection refreshed or a new chat.'
Write-Output ('Connection check: node "'+(Join-Path (Split-Path -Parent $entry) 'check.mjs')+'" --root "'+$Root+'"')
