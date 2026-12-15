# Sound Switcher 제거. '설정 > 앱 > 설치된 앱'에서 제거를 누르면 실행됩니다.
param([switch]$Quiet)

$dir = $PSScriptRoot
Add-Type -AssemblyName System.Windows.Forms
# 앱과 같은 다크 대화상자 (소스를 아직 불러오지 못했으면 Windows 기본 메시지 창). 누른 버튼 번호를 돌려줍니다.
function Show-Dlg([string]$Heading, [string]$Message, [string]$Icon = 'app', [string[]]$Buttons = @('확인'), [int]$Accent = 0, [int]$Cancel = 0, [switch]$Danger) {
    if ('SoundSwitcher.DarkDialog' -as [type]) {
        return [SoundSwitcher.DarkDialog]::Ask($null, 'Sound Switcher', $Heading, $Message, $Icon, [bool]$Danger, $Buttons, $Accent, $Cancel)
    }
    Add-Type -AssemblyName System.Windows.Forms
    $kind = if ($Buttons.Count -gt 1) { 'YesNo' } else { 'OK' }
    $res = [System.Windows.Forms.MessageBox]::Show("$Heading`n`n$Message", 'Sound Switcher', $kind)
    if ($res -eq 'No') { return 1 } else { return 0 }
}
if (-not $Quiet) {
    try {
        Add-Type -Path (Get-ChildItem (Join-Path $dir 'src\*.cs')).FullName -ReferencedAssemblies System.Windows.Forms, System.Drawing
        [SoundSwitcher.DarkDialog]::InitTheme((Join-Path $dir 'assets'))
    } catch { }
}

# 실행 중인 Sound Switcher 종료
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -match 'SoundSwitcher\.ps1' } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
Start-Sleep -Milliseconds 500

# 자동 실행, 바로가기, '설치된 앱' 항목 삭제
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name SoundSwitcher -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Sound Switcher.lnk') -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SoundSwitcher' -Recurse -ErrorAction SilentlyContinue

# Equalizer APO 설정을 Sound Switcher 이전 상태로 되돌림
try {
    $eqKey = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64').OpenSubKey('SOFTWARE\EqualizerAPO')
    $eqCfg = if ($eqKey) { $eqKey.GetValue('ConfigPath') }
    if (-not $eqCfg -and $eqKey) { $eqCfg = Join-Path $eqKey.GetValue('InstallPath') 'config' }
    if ($eqCfg -and (Test-Path $eqCfg)) {
        $backup = Join-Path $eqCfg 'config.before-soundswitcher.txt'
        $cfg = Join-Path $eqCfg 'config.txt'
        if ((Test-Path $cfg) -and (Select-String -Path $cfg -Pattern '^\s*Include:\s*SoundSwitcher\.txt' -Quiet)) {
            if (Test-Path $backup) { Copy-Item $backup $cfg -Force; Remove-Item $backup -ErrorAction SilentlyContinue }
            else { Set-Content $cfg '' }
        }
        Remove-Item (Join-Path $eqCfg 'SoundSwitcher.txt') -ErrorAction SilentlyContinue
    }
} catch { }

# 설정(단축키, 장치 목록)은 물어보고 삭제
$settings = Join-Path $env:APPDATA 'SoundSwitcher'
if (-not $Quiet -and (Test-Path $settings)) {
    $r = Show-Dlg '설정도 삭제할까요?' "단축키, 장치 목록, 이퀄라이저 설정을 지웁니다.`n'남겨 두기'를 누르면 다시 설치할 때 그대로 쓸 수 있습니다." 'trash' @('삭제', '남겨 두기') 1 1 -Danger
    if ($r -eq 0) { Remove-Item -Recurse -Force $settings -ErrorAction SilentlyContinue }
}

if (-not $Quiet) { Show-Dlg 'Sound Switcher를 제거했습니다' '' 'app' | Out-Null }

# 프로그램 폴더 삭제 (설치 위치에서 실행된 경우에만)
if ($dir -like (Join-Path $env:LOCALAPPDATA 'Programs\SoundSwitcher*')) {
    Set-Location $env:TEMP
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
}

