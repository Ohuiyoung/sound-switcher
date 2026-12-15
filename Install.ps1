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

# Equalizer APO 공식 설치 파일을 받아 실행합니다. 결과 안내 문구를 돌려줍니다.
function Install-EqualizerApo {
    $exe = Join-Path $env:TEMP 'EqualizerAPO-x64-1.4.2.exe'
    try {
        & curl.exe -sSLf -o $exe $apoUrl
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) { throw "다운로드 실패 (curl $LASTEXITCODE)" }
        [System.Windows.Forms.MessageBox]::Show(
            "Equalizer APO 설치 창을 엽니다.`n`n" +
            "1. 관리자 권한 확인에서 '예'를 누릅니다.`n" +
            "2. 설치 마지막에 나오는 장치 선택 창(Device Selector)에서 EQ를 쓸 출력 장치를 체크합니다.`n" +
            "3. 재부팅하면 EQ가 동작합니다.",
            'Sound Switcher - 이퀄라이저') | Out-Null
        Start-Process -FilePath $exe -Wait
        Remove-Item $exe -ErrorAction SilentlyContinue
        if ([SoundSwitcher.EqApo]::Installed) { return "`n`n이퀄라이저: 재부팅한 뒤 트레이 메뉴의 '이퀄라이저 설정'에서 쓸 수 있습니다." }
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
            $ask = [System.Windows.Forms.MessageBox]::Show(
                "이퀄라이저(EQ)도 쓰시겠어요?`n`n" +
                "EQ를 쓰려면 무료 프로그램 Equalizer APO를 함께 설치해야 합니다.`n" +
                "(관리자 권한 확인이 나오고, 설치 후 재부팅이 필요합니다)`n`n" +
                "'아니요'를 누르면 EQ 없이 설치됩니다.`n나중에 Equalizer APO를 설치하면 EQ 메뉴가 자동으로 나타납니다.",
                'Sound Switcher - 이퀄라이저', 'YesNo', 'Question')
            if ($ask -eq 'Yes') { $eqNote = Install-EqualizerApo }
        }
    }

    # 7. 실행
    if (-not $NoLaunch) { Start-Process -FilePath $conhost -ArgumentList $launchArgs }
    if (-not $Quiet) {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show("Sound Switcher를 설치했습니다.`n`n위치: $dst`n시작 메뉴와 작업 표시줄 트레이에서 찾을 수 있습니다.$eqNote", 'Sound Switcher') | Out-Null
    }
    Write-Output "installed: $dst"
}
catch {
    if (-not $Quiet) {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show("설치하지 못했습니다.`n`n$($_.Exception.Message)", 'Sound Switcher') | Out-Null
    }
    throw
}
