# Sound Switcher 설치 (현재 사용자, 관리자 권한 불필요)
#   설치 위치: %LOCALAPPDATA%\Programs\SoundSwitcher
#   시작 메뉴 바로가기, Windows 시작 시 자동 실행, '설치된 앱' 목록 등록
# 실행: Install.cmd 더블클릭, 또는
#   powershell -NoProfile -ExecutionPolicy Bypass -File Install.ps1 [-NoLaunch] [-Quiet]
param([switch]$NoLaunch, [switch]$Quiet)

$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$dst = Join-Path $env:LOCALAPPDATA 'Programs\SoundSwitcher'
$sys = [Environment]::GetFolderPath('System')
$ps = Join-Path $sys 'WindowsPowerShell\v1.0\powershell.exe'
$conhost = Join-Path $sys 'conhost.exe'
$version = '1.1.0'
$apoPage = 'https://sourceforge.net/projects/equalizerapo/'
$apoUrl = 'https://downloads.sourceforge.net/project/equalizerapo/1.4.2/EqualizerAPO-x64-1.4.2.exe'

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
# Equalizer APO 공식 설치 파일을 받아 실행합니다. 결과 안내 문구를 돌려줍니다.
function Install-EqualizerApo {
    $exe = Join-Path $env:TEMP 'EqualizerAPO-x64-1.4.2.exe'
    try {
        & curl.exe -sSLf -o $exe $apoUrl
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) { throw "다운로드 실패 (curl $LASTEXITCODE)" }
        Show-Dlg 'Equalizer APO 설치 창을 엽니다' (
            "1. 관리자 권한 확인에서 '예'를 누릅니다.`n" +
            "2. 설치 마지막에 나오는 장치 선택 창(Device Selector)에서 EQ를 쓸 출력 장치를 체크합니다.`n" +
            "3. 설치가 끝나면 바로 적용됩니다. 소리가 바뀌지 않으면 재부팅하세요.") 'eq' @('계속') | Out-Null
        Start-Process -FilePath $exe -Wait
        Remove-Item $exe -ErrorAction SilentlyContinue
        if ([SoundSwitcher.EqApo]::Installed) { return "`n`n이퀄라이저: 트레이 메뉴의 '이퀄라이저 설정'에서 쓸 수 있습니다." }
        return "`n`n이퀄라이저: Equalizer APO 설치가 끝나지 않았습니다. 나중에 설치하면 EQ 메뉴가 나타납니다."
    }
    catch {
        Start-Process $apoPage
        return "`n`n이퀄라이저: Equalizer APO를 자동으로 설치하지 못했습니다 ($($_.Exception.Message)).`n열린 페이지에서 직접 받아 설치하면 EQ 메뉴가 나타납니다."
    }
}

try {
    # 1. 실행 중인 Sound Switcher 종료
    Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
        Where-Object { $_.CommandLine -match 'SoundSwitcher\.ps1' } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
    Start-Sleep -Milliseconds 500

    # 2. 파일 복사
    $firstInstall = -not (Test-Path $dst)
    New-Item -ItemType Directory -Force $dst | Out-Null
    foreach ($d in 'src', 'assets') {
        Remove-Item -Recurse -Force (Join-Path $dst $d) -ErrorAction SilentlyContinue
        Copy-Item -Recurse (Join-Path $src $d) (Join-Path $dst $d)
    }
    Copy-Item (Join-Path $src 'SoundSwitcher.ps1'), (Join-Path $src 'Uninstall.ps1'), (Join-Path $src 'README.md') $dst -Force

    # 3. 컴파일 확인 + 시작 메뉴 바로가기 (작업 표시줄 아이콘용 앱 ID 포함)
    $cs = @(Get-ChildItem (Join-Path $dst 'src\*.cs') | ForEach-Object { $_.FullName }) + (Join-Path $src 'tools\Shortcut.cs')
    Add-Type -Path $cs -ReferencedAssemblies System.Windows.Forms, System.Drawing
    if (-not $Quiet) { [SoundSwitcher.DarkDialog]::InitTheme((Join-Path $dst 'assets')) }
    $launchArgs = "--headless `"$ps`" -NoProfile -ExecutionPolicy Bypass -File `"$dst\SoundSwitcher.ps1`""
    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Sound Switcher.lnk'
    [SoundSwitcher.Shortcut]::Create($lnk, $conhost, $launchArgs, $dst, "$dst\assets\app.ico", 'Sound Switcher')

    # 4. 자동 실행: 처음 설치이거나 이미 켜져 있었다면 새 위치로 등록
    if ($firstInstall -or [SoundSwitcher.Settings]::GetStartup()) { [SoundSwitcher.Settings]::SetStartup($true, $dst) }

    # 5. '설치된 앱' 목록 등록
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SoundSwitcher'
    New-Item -Force $key | Out-Null
    $size = [int]((Get-ChildItem -Recurse $dst | Measure-Object Length -Sum).Sum / 1KB)
    $props = @{
        DisplayName     = 'Sound Switcher'
        DisplayVersion  = $version
        DisplayIcon     = "$dst\assets\app.ico"
        Publisher       = 'Sound Switcher'
        InstallLocation = $dst
        UninstallString = "`"$conhost`" --headless `"$ps`" -NoProfile -ExecutionPolicy Bypass -File `"$dst\Uninstall.ps1`""
        InstallDate     = (Get-Date -Format 'yyyyMMdd')
    }
    foreach ($k in $props.Keys) { Set-ItemProperty $key -Name $k -Value $props[$k] }
    Set-ItemProperty $key -Name NoModify -Value 1 -Type DWord
    Set-ItemProperty $key -Name NoRepair -Value 1 -Type DWord
    Set-ItemProperty $key -Name EstimatedSize -Value $size -Type DWord

    # 6. 이퀄라이저(선택): Equalizer APO가 있으면 앱에 EQ 메뉴가 나타납니다.
    $eqNote = ''
    if (-not $Quiet) {
        Add-Type -AssemblyName System.Windows.Forms
        if ([SoundSwitcher.EqApo]::Installed) {
            $eqNote = "`n`n이퀄라이저: Equalizer APO가 있어 EQ를 쓸 수 있습니다."
        }
        else {
            $ask = Show-Dlg '이퀄라이저(EQ)도 쓰시겠어요?' (
                "EQ를 쓰려면 무료 프로그램 Equalizer APO를 함께 설치해야 합니다.`n관리자 권한 확인이 한 번 필요합니다.`n`n" +
                "'EQ 없이'를 누르면 EQ 없이 설치됩니다. 나중에 Equalizer APO를 설치하면 EQ 메뉴가 자동으로 나타납니다.") 'eq' @('함께 설치', 'EQ 없이') 0 1
            if ($ask -eq 0) { $eqNote = Install-EqualizerApo }
        }
    }

    # 7. 실행
    if (-not $NoLaunch) { Start-Process -FilePath $conhost -ArgumentList $launchArgs }
    if (-not $Quiet) {
        Show-Dlg 'Sound Switcher를 설치했습니다' "시작 메뉴와 작업 표시줄 트레이에서 찾을 수 있습니다.`n위치: $dst$eqNote" 'app' | Out-Null
    }
    Write-Output "installed: $dst"
}
catch {
    if (-not $Quiet) {
        Show-Dlg '설치하지 못했습니다' $_.Exception.Message 'clear' -Danger | Out-Null
    }
    throw
}
