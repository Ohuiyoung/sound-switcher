# Sound Switcher

단축키나 트레이 메뉴로 Windows 기본 출력 장치를 바꾸는 프로그램입니다.
Sound BlasterX G6는 목록에 한 줄로 나오고, 헤드셋(전면)과 스피커(후면)는 따로 고릅니다.

## 설치 / 제거

- **설치**: `Install.cmd`를 더블클릭합니다. 관리자 권한은 필요 없습니다.
  - 설치 중에 이퀄라이저도 쓸지 묻습니다. '예'를 누르면 Equalizer APO 공식 설치 파일을 받아 설치 창을 엽니다(이때만 관리자 권한이 필요합니다).
  - 설치 위치는 `%LOCALAPPDATA%\Programs\SoundSwitcher`입니다.
  - 시작 메뉴 바로가기와 Windows 시작 시 자동 실행이 등록됩니다.
  - **설정 > 앱 > 설치된 앱** 목록에 나타납니다.
- **업데이트**: 새 파일로 `Install.cmd`를 다시 실행합니다. 설정은 그대로 유지됩니다.
- **제거**: 설정 > 앱 > 설치된 앱에서 Sound Switcher를 찾아 **제거**를 누릅니다. 단축키 설정까지 지울지 물어봅니다.
- 다른 PC에 옮길 때는 `dist\SoundSwitcher-1.1.0.zip`을 압축 해제한 뒤 `Install.cmd`를 실행합니다.
  인터넷에서 받은 zip이라면 압축을 풀기 전에 zip 파일의 **속성 > 차단 해제**에 체크해야 스크립트가 실행됩니다.

## 실행

- 시작 메뉴의 **Sound Switcher**를 실행하거나, Windows가 시작되면 자동으로 실행됩니다.
- 작업 표시줄에도 Sound Switcher 아이콘으로 표시됩니다. 고정해 두고 눌러서 설정 창을 열 수도 있습니다.
- 트레이 아이콘을 **왼쪽 클릭**하면 설정 창이 열립니다. **오른쪽 클릭**하면 빠른 전환 메뉴가 나옵니다.
- 트레이 아이콘은 지금 쓰는 출력에 따라 헤드셋, 스피커, 사운드바 모양으로 바뀝니다.

## 기능

| 기능 | 설명 |
|---|---|
| 장치별 단축키 | 장치마다 단축키를 지정합니다. 처음 기본값은 Ctrl+Alt+1, 2, 3… 입니다. |
| 다음 장치로 전환 | 목록 순서대로 돌아가며 전환합니다. 기본값은 Ctrl+Alt+S입니다. |
| G6 헤드셋 ↔ 스피커 | 전면과 후면을 서로 바꿉니다. 기본값은 Ctrl+Alt+G입니다. G6가 아닌 장치를 쓰는 중이면 G6로 전환하면서 마지막 단자를 씁니다. |
| 음소거 켜기/끄기 | 지금 쓰는 출력 장치를 음소거하거나 해제합니다. 기본값은 Ctrl+Alt+M입니다. 음소거 중에는 트레이 아이콘이 음소거 모양으로 바뀝니다. 볼륨 키나 Windows 믹서로 음소거해도 같이 표시됩니다. |
| G6 출력 단자 | G6가 사용 중이면 카드가 펼쳐지고, 그 안에서 헤드셋(전면)이나 스피커(후면)를 고릅니다. |
| 마지막 단자 기억 | G6로 전환하거나, 앱이 시작되거나, G6를 다시 연결하면 마지막으로 고른 단자가 적용됩니다. |
| 장치 편집 | 목록에 보일 장치를 고르고 순서(순환 순서)를 정합니다. 연결이 끊긴 장치는 삭제할 수 있습니다. |
| 이퀄라이저 (선택) | 설치할 때 쓸지 고릅니다. Equalizer APO가 설치되어 있을 때만 EQ 메뉴가 나타납니다. 장치마다(G6는 헤드셋과 스피커 따로) 프리셋이나 10밴드 EQ를 정합니다. 출력을 바꾸면 그 장치의 EQ가 자동으로 적용됩니다. [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)가 필요합니다. |
| EQ 단축키 | EQ 켜기/끄기, 지금 장치의 프리셋 차례로 바꾸기. 기본값은 없으니 설정 창에서 지정합니다. |
| Fn·미디어 키 | F13~F24, 볼륨, 재생, 계산기 같은 키는 Ctrl/Alt 없이 단독으로 지정할 수 있습니다. |

단축키는 설정 창의 **단축키 > 설정**을 눌러 여는 창에서 정합니다. 칸을 클릭한 뒤 원하는 조합을 누르면 지정됩니다. Backspace나 Delete를 누르면 지워지고, Esc를 누르면 취소됩니다.
빨간색으로 표시된 단축키는 다른 프로그램이 이미 쓰고 있어서 등록하지 못한 것입니다.

## 이퀄라이저 준비 (한 번만)

1. [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)를 설치합니다. 관리자 권한이 필요합니다.
2. 설치 마지막에 나오는 **장치 선택 창(Device Selector)**에서 EQ를 쓸 출력 장치(G6, 스피커 등)를 체크합니다.
3. Sound Switcher의 **이퀄라이저** 창에서 프리셋을 고르거나 슬라이더를 움직이면 바로 들립니다. **저장**을 눌러야 유지됩니다.
   설치 프로그램이 오디오 서비스를 다시 시작하므로 보통 재부팅 없이 바로 적용됩니다. 소리가 바뀌지 않으면 그때 재부팅하세요.

Sound Switcher는 Equalizer APO의 `config\SoundSwitcher.txt`를 만들고, `config.txt`가 그 파일만 불러오게 바꿉니다.
원래 `config.txt`는 `config.before-soundswitcher.txt`로 남겨 둡니다.
나중에 장치를 새로 꽂았다면 이퀄라이저 창의 **장치 선택 열기**로 그 장치를 체크하면 EQ가 걸립니다. 바로 적용되지 않으면 재부팅하세요.

## 구조

이 PC는 스마트 앱 컨트롤이 서명 없는 exe 실행을 막습니다.
그래서 `SoundSwitcher.ps1`이 `src\*.cs`를 PowerShell 안에서 메모리로 컴파일해 실행합니다.
시작할 때 콘솔 창이 뜨지 않도록 `conhost --headless`로 실행합니다.

- `src\Audio.cs`: 출력 장치 목록을 읽고 기본 장치를 바꿉니다(IPolicyConfig).
- `src\G6.cs`: G6 전면/후면 전환 HID 명령을 보냅니다. 명령 형식은 [soundblaster-x-g6-cli](https://github.com/nils-skowasch/soundblaster-x-g6-cli)를 따릅니다.
- `src\App.cs`: 트레이, 단축키, 전환 로직을 담당합니다.
- `src\Eq.cs`: EQ 프리셋과 Equalizer APO 설정 파일을 담당합니다.
- `src\MainForm.cs`, `src\HotkeyForm.cs`, `src\EqForm.cs`, `src\Dialog.cs`, `src\DeviceEditor.cs`, `src\Controls.cs`, `src\Osd.cs`: 화면을 담당합니다. 디자인은 `design\`에 있는 ChatGPT 시안을 따릅니다.
- `tools\IconPrep.cs`: ChatGPT로 만든 아이콘의 배경을 투명하게 하고, 잘라서 `assets\`에 저장합니다.

설정 파일은 `%APPDATA%\SoundSwitcher\settings.txt`이고, 오류가 나면 같은 폴더의 `error.log`에 기록됩니다.
진단 로그가 필요하면 환경 변수 `SOUNDSWITCHER_TRACE=1`을 설정한 뒤 실행하세요. `trace.log`에 기록됩니다.

## 참고

- G6 전면/후면 상태는 장치에서 읽어올 수 없습니다. 그래서 이 프로그램이 마지막으로 보낸 값을 표시합니다.
  Sound Blaster Command에서 단자를 바꾸면 화면 표시와 실제 상태가 다를 수 있습니다.
- FxSound를 기본 장치로 쓰면, 실제 소리는 FxSound 안에서 고른 장치로 나갑니다.
