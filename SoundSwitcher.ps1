# Sound Switcher launcher.
# Smart App Control blocks unsigned .exe files on this PC, so the C# sources in
# .\src are compiled in memory by PowerShell and run from here.
# Start without a console window:
#   conhost.exe --headless powershell.exe -NoProfile -ExecutionPolicy Bypass -File SoundSwitcher.ps1 [-Tray]
param([switch]$Tray)

$ErrorActionPreference = 'Stop'
try {
    $src = Get-ChildItem -Path (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }
    Add-Type -Path $src -ReferencedAssemblies System.Windows.Forms, System.Drawing
    [SoundSwitcher.App]::Run($PSScriptRoot, $Tray.IsPresent)
}
catch {
    $dir = Join-Path $env:APPDATA 'SoundSwitcher'
    New-Item -ItemType Directory -Force $dir | Out-Null
    "$(Get-Date)  $($_ | Out-String)" | Add-Content -Encoding utf8 (Join-Path $dir 'error.log')
    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.MessageBox]::Show("Sound Switcher를 시작하지 못했습니다.`n`n$($_.Exception.Message)", 'Sound Switcher') | Out-Null
}
