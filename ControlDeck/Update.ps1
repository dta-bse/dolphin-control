param([string]$Root = 'C:\Dolphin', [switch]$Interactive)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$repo = 'dta-bse/dolphin-control'
function Get-Release {
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -TimeoutSec 12 -Headers @{'User-Agent'='Dolphin-Control-Updater';Accept='application/vnd.github+json'}
    $archive = @($release.assets | Where-Object name -eq 'dolphin-control-win-x64.zip')
    $checksum = @($release.assets | Where-Object name -eq 'dolphin-control-release.json')
    if ($archive.Count -ne 1 -or $checksum.Count -ne 1) { throw 'This release does not contain a complete Windows update.' }
    foreach ($asset in @($archive[0],$checksum[0])) {
        if (-not $asset.browser_download_url.StartsWith("https://github.com/$repo/releases/download/",[StringComparison]::Ordinal)) { throw 'Unexpected release download location.' }
    }
    $client=New-Object Net.WebClient
    try {
        $manifestText=[Text.Encoding]::UTF8.GetString($client.DownloadData($checksum[0].browser_download_url)).TrimStart([char]0xFEFF)
        $manifest=$manifestText | ConvertFrom-Json
    } finally {$client.Dispose()}
    if ($manifest.tag -ne $release.tag_name -or $manifest.sha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Invalid release manifest.' }
    [PSCustomObject]@{Tag=$release.tag_name;Summary=$manifest.summary;Url=$archive[0].browser_download_url;SHA256=$manifest.sha256;Page=$release.html_url}
}
if (-not $Interactive) { Get-Release | ConvertTo-Json -Compress; exit }
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
Add-Type -AssemblyName System.Net.Http
[Windows.Forms.Application]::EnableVisualStyles()
$form = New-Object Windows.Forms.Form
$form.Text='Dolphin Control updates'; $form.ClientSize=New-Object Drawing.Size(510,270)
$form.StartPosition='CenterScreen'; $form.FormBorderStyle='FixedDialog'; $form.MaximizeBox=$false
$form.Font=New-Object Drawing.Font('Segoe UI',10)
$heading=New-Object Windows.Forms.Label;$heading.Text='Dolphin Control updates';$heading.SetBounds(24,20,460,38);$heading.Font=New-Object Drawing.Font('Segoe UI Semibold',17);$form.Controls.Add($heading)
$status=New-Object Windows.Forms.Label;$status.SetBounds(26,75,456,85);$status.Text='Check for the latest Dolphin Control release.';$form.Controls.Add($status)
$progress=New-Object Windows.Forms.ProgressBar;$progress.SetBounds(26,161,456,7);$form.Controls.Add($progress)
$reopen=New-Object Windows.Forms.CheckBox;$reopen.SetBounds(26,179,280,27);$reopen.Text='Reopen panel after installation';$reopen.Checked=$true;$form.Controls.Add($reopen)
$notes=New-Object Windows.Forms.LinkLabel;$notes.Text='Release notes';$notes.SetBounds(365,183,115,24);$notes.Add_LinkClicked({Start-Process "https://github.com/$repo/releases/latest"});$form.Controls.Add($notes)
$action=New-Object Windows.Forms.Button;$action.SetBounds(26,217,300,36);$action.Text='Check for updates';$form.Controls.Add($action)
$close=New-Object Windows.Forms.Button;$close.SetBounds(345,217,137,36);$close.Text='Close';$close.Add_Click({$form.Close()});$form.Controls.Add($close)
$script:available=$null
$action.Add_Click({
    $action.Enabled=$false
    try {
        if ($null -eq $script:available) {
            $pendingPath=Join-Path $Root 'ControlDeck\update-status.json'
            if(Test-Path -LiteralPath $pendingPath) {
                $pending=Get-Content -LiteralPath $pendingPath -Raw | ConvertFrom-Json
                if($pending.state -in @('waiting','installing') -and (Get-Process -Id $pending.worker -ErrorAction SilentlyContinue)) {
                    $status.Text=$pending.message;$action.Text='Update already queued';return
                }
            }
            $status.Text='Checking your GitHub releases...';$form.Refresh()
            $script:available=Get-Release
            $current='not installed'
            $versionFile=Join-Path $Root 'ControlDeck\version.json'
            if (Test-Path -LiteralPath $versionFile) { $current=(Get-Content -LiteralPath $versionFile -Raw | ConvertFrom-Json).tag }
            if ($current -eq $script:available.Tag) { $status.Text="Installed $current. This is the latest release.";$action.Text='Up to date';return }
            $status.Text="Installed $current    Available $($script:available.Tag)`r`n$($script:available.Summary)"
            $action.Text='Download and install when closed';$action.Enabled=$true
        } else {
            $directory=Join-Path $Root ('Updates\'+[Guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path $directory -Force | Out-Null
            $package=Join-Path $directory 'dolphin-control-win-x64.zip'
            $status.Text='Downloading the verified release...';$form.Refresh();$progress.Style='Marquee'
            $client=New-Object Net.Http.HttpClient
            try {
                $task=$client.GetByteArrayAsync($script:available.Url)
                while(-not $task.IsCompleted){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 35}
                [IO.File]::WriteAllBytes($package,$task.GetAwaiter().GetResult())
            } finally { $client.Dispose() }
            if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne $script:available.SHA256) { throw 'The download checksum does not match. Nothing was installed.' }
            $worker=Join-Path $PSScriptRoot 'Apply-Update.ps1'
            $arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$worker+'"'),'-Root',('"'+$Root+'"'),'-Package',('"'+$package+'"'),'-ExpectedSha256',$script:available.SHA256)
            if($reopen.Checked){$arguments+='-ReopenPanel'}
            Start-Process powershell.exe -ArgumentList $arguments -WindowStyle Hidden
            $progress.Style='Blocks';$progress.Value=100
            $status.Text='Downloaded and verified. Close Dolphin and the admin panel to finish installing. Your current game can keep running until then.'
            $action.Text='Update queued';$close.Text='Done'
        }
    } catch {
        $status.Text=if($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404){'No published Windows release yet. The project is installed locally; check again after its first release.'}else{$_.Exception.Message}
        $script:available=$null;$action.Text='Try again';$action.Enabled=$true;$progress.Style='Blocks'
    }
})
$form.Add_Shown({$action.PerformClick()})
[void]$form.ShowDialog()
