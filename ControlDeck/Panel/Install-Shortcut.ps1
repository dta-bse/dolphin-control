param([string]$PanelPath = (Join-Path $PSScriptRoot 'DolphinPanel.exe'))
$ErrorActionPreference = 'Stop'
$panelFile = (Resolve-Path -LiteralPath $PanelPath).Path
$shell = New-Object -ComObject WScript.Shell
$programs = [Environment]::GetFolderPath('Programs')
$linkPath = Join-Path $programs 'Dolphin Control Panel.lnk'
$link = $shell.CreateShortcut($linkPath)
$link.TargetPath = $panelFile
$link.Arguments = '--toggle'
$link.WorkingDirectory = Split-Path -Parent $panelFile
$link.Description = 'Open Dolphin Control Panel. Ctrl+Alt+D also opens it when closed.'
$link.Hotkey = ''
$link.Save()
$desktopShortcutPath=Join-Path ([Environment]::GetFolderPath('Desktop')) 'Dolphin Control Panel.lnk'
$desktopShortcut=$shell.CreateShortcut($desktopShortcutPath)
$desktopShortcut.TargetPath=$panelFile
$desktopShortcut.Arguments='--toggle'
$desktopShortcut.WorkingDirectory=Split-Path -Parent $panelFile
$desktopShortcut.Description=$link.Description
$desktopShortcut.Hotkey='CTRL+ALT+D'
$desktopShortcut.Save()
if (-not ('DolphinShortcut.Notify' -as [type])) {
    Add-Type -TypeDefinition 'namespace DolphinShortcut { public static class Notify { [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)] public static extern void SHChangeNotify(uint e, uint f, string p, System.IntPtr q); } }'
}
[DolphinShortcut.Notify]::SHChangeNotify(0x00002000,0x0005,$desktopShortcutPath,[IntPtr]::Zero)
$check = $shell.CreateShortcut($desktopShortcutPath)
if (($check.Hotkey -split '\+' | Sort-Object) -join '+' -ne 'Alt+Ctrl+D' -or $check.TargetPath -ne $panelFile) { throw 'Shortcut verification failed.' }
[PSCustomObject]@{Shortcut=$desktopShortcutPath;StartMenu=$linkPath;Hotkey=$check.Hotkey;Target=$check.TargetPath;Arguments=$check.Arguments}
