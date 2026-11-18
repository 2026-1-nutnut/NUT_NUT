# 작업 지시서 (Kiro → Codex) — 총명 3주차 W3-6: 설정창 (기본 기능)
## Issue 번호 / 목표
- Issue: #103
- 목표: **Esc로 여는 설정창**을 만든다. 기본 기능만 넣는다: **볼륨(마스터·BGM·효과음), 화면(전체화면·해상도), 마우스 감도**. 값은 저장되어 다음 실행에도 유지된다.
- 이 단계는 **설정 값의 저장·화면 구성·열고 닫기**와, 코드만으로 적용할 수 있는 것(마스터 볼륨, 화면 모드·해상도)의 적용까지다. **BGM·효과음 볼륨의 실제 적용은 영욱의 `SoundManager`(#47) 병합 후 영욱이, 마우스 감도의 실제 적용은 재웅이** 설정 값을 읽어 연결한다(다른 담당 파일을 건드리지 않기 위해서다).
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Inventory
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settings/` (신규, 설정 값·저장·적용), `Assets/_Project/Scripts/UI/Settings/` (신규, 설정창 UI)
- 씬: **수정하지 않는다.** 설정창은 코드가 자동으로 만든다(아래 "구현 범위" 3번).
- 프리팹: 만들지 않는다. 이번 단계의 화면은 코드로 만드는 TEMP 뷰다(`ShopView_TEMP`와 같은 방식). 최종 외형 교체는 윤주 UI 아트(#76) 이후다.
- **수정 금지**: 다른 담당 파일 전부. 특히 `ThirdPersonCamera`(재웅), `Scripts/Audio/`·`SoundManager`(영욱), `Scripts/Settlement/`(병현), `Scripts/Core/`, `Resources/Services.prefab`, `00_Bootstrap.unity`, 모든 씬, `ProjectSettings`(오디오 믹서·입력 포함), `Packages`.
## 관련 API / 선행 작업
- 선행 작업(의존): 없음. `SoundManager`(#47)와 재웅 카메라(#73)가 아직 병합되지 않아도 만들 수 있게 범위를 잘랐다.
- 읽기만 하는 기존 코드(수정 금지):
  - `TownInputLock`(static): 마을 패널이 열려 있는 동안 이동·E 상호작용을 막는 횟수 잠금. `Lock()`/`Unlock()`/`IsLocked`.
  - `DebugPanel_TEMP.BlocksEscape`(static): 디버그 패널이 Esc를 가져가는 중인지.
  - `InventoryToggle.IsVisible`, `BagGridUI.IsDragging`: 인벤토리 화면이 열려 있는지, 아이템을 드래그 중인지.
  - 상점·이정표·개조·창고·취침 컨트롤러는 각자 `Update`에서 Esc를 받아 닫는다(`keyboard.escapeKey.wasPressedThisFrame`). 이들이 열려 있을 때는 `TownInputLock`이 걸려 있다.
- 현재 Esc 사용처: 드래그 취소(`BagGridUI`), 인벤토리 닫기(`InventoryToggle`), 상점·이정표·개조·창고 닫기, 취침 확인 취소. **이들이 먼저 처리되어야 한다.**
- 입력은 새 Input System만 쓴다(`UnityEngine.Input` 금지). 규칙: `AGENTS.md` 6장.## 구현 범위
### 해야 할 것
1. **설정 값** (`GameSettings`, static 클래스, 전역 네임스페이스, `Scripts/Settings/`)
   - 값과 범위(시작값은 아래, 담당자가 조정): `MasterVolume` 0~1(기본 1), `BgmVolume` 0~1(기본 0.8), `SfxVolume` 0~1(기본 0.8), `MouseSensitivity` 0.25~2(기본 1, **배율**: 1이 현재 카메라 감도 그대로), `ScreenMode`(`FullScreenMode`), 해상도 가로·세로.
   - 읽기 속성, 값을 바꾸는 `Set...`(범위를 벗어나면 자르고 `NaN`은 무시), `ResetToDefaults()`, `event Action OnChanged`(값이 실제로 바뀔 때만). 다른 담당이 이 속성과 이벤트로 값을 읽는다.
   - 저장: `PlayerPrefs`(키 접두어 `nutnut.settings.`). 저장된 값이 범위 밖이거나 깨져 있으면(예: 마스터 볼륨 5, NaN) 기본값으로 되돌린다. 설정창을 닫을 때와 앱 종료 시 `PlayerPrefs.Save()`.
   - 에디터 도메인 리로드를 끈 설정에서도 Play마다 깨끗하게 시작하도록 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`에서 상태를 초기화한다(`TownInputLock` 방식).
2. **적용** (`SettingsApplier`, `Scripts/Settings/`)
   - **마스터 볼륨**: `AudioListener.volume`에 적용한다. `SoundManager`가 마스터를 또 곱하면 이중 적용이 되므로, 영욱에게 "마스터는 이미 적용됨"을 알린다(아래 인계 항목).
   - **화면**: `Screen.SetResolution(width, height, mode)`. **저장된 화면 값이 없으면(첫 실행) 건드리지 않는다**(에디터·현재 창 보존).
   - BGM·효과음 볼륨과 마우스 감도는 **적용하지 않고 값만 제공**한다.
   - 시작 시(`BeforeSceneLoad`) 저장된 값을 불러와 적용한다. 씬이 바뀌어도 유지된다.
3. **설정창 열고 닫기** (`SettingsController`, `Scripts/UI/Settings/`, `DontDestroyOnLoad` 오브젝트 1개)
   - **자동 생성**: `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`에서 한 번만 만든다(이미 있으면 만들지 않는다. 씬·`Services` 프리팹을 수정하지 않기 위해서다). 설정창이 쓸 캔버스는 이 오브젝트가 만들고, 씬에 `EventSystem`이 없으면 열 때 `InputSystemUIInputModule`이 붙은 것을 만든다(있으면 만들지 않는다).
   - **Esc 규칙**: 설정창이 닫혀 있을 때 Esc를 누르면 열고, 열려 있을 때 Esc를 누르면 닫는다. 단 **다른 UI가 열려 있거나 드래그 중이었으면 설정창을 열지 않는다**: 다른 UI의 Esc 처리가 먼저 일어나야 한다. 다른 UI가 같은 프레임에 Esc로 닫혀도 같은 입력으로 설정창이 따라 열리면 안 된다.
     - 구현 방식(처리 순서와 무관하게 동작해야 한다): 매 프레임 `LateUpdate`에서 "다른 UI가 열려 있음" 상태(`TownInputLock.IsLocked`, `DebugPanel_TEMP.BlocksEscape`, 열린 `InventoryToggle.IsVisible`, `BagGridUI.IsDragging`, 취침 확인 중)를 **스냅샷**으로 저장하고, 다음 프레임의 Esc에서 그 스냅샷이 "열려 있음"이면 설정창을 열지 않는다.
     - 위 상태를 읽기 위한 참조는 씬 로드 후 한 번 찾아 캐시한다(매 프레임 `Find` 금지). **다른 담당 파일은 수정하지 않는다.** 다른 UI의 열림 여부를 위 방법으로 알 수 없는 경우는 임의로 파일을 고치지 말고 Issue에 보고한다.
   - 열려 있는 동안: `Time.timeScale = 0`(닫을 때 **열기 전 값으로 복원**), 마을에서는 `TownInputLock.Lock()`을 정확히 한 번 걸고 닫을 때 `Unlock()`. 설정창이 열린 채 씬이 바뀌면 안전하게 닫고 `timeScale`·잠금을 복원한다.
   - 열려 있는지 알 수 있도록 `public static bool IsOpen`을 제공한다(다른 담당이 카메라·입력 정지에 쓸 수 있게).4. **설정창 화면** (`ISettingsView` + `SettingsView_TEMP`, 코드로 구성, 기존 TEMP 뷰와 같은 폰트 처리 방식 사용)
   - 항목: 마스터·BGM·효과음 볼륨 슬라이더(값 표시), 마우스 감도 슬라이더(배율 표시), 화면 모드(전체화면 / 테두리 없는 창 / 창 모드), 해상도 드롭다운, **[기본값]**, **[닫기]**.
   - 해상도 목록은 `Screen.resolutions`에서 가로×세로가 같은 것을 하나로 합쳐 큰 순서로 보여 주고, 현재 해상도를 선택 상태로 둔다. 저장된 해상도가 목록에 없으면 현재 해상도를 쓴다.
   - 볼륨·감도는 슬라이더를 움직이는 즉시 값에 반영한다. 화면 모드·해상도는 선택하는 즉시 적용한다(되돌리기 타이머는 만들지 않는다).
   - 설정창은 화면 가운데에 어두운 배경 위로 표시하고, 인벤토리·상점 UI보다 위에 그린다.
   - 한글 글자가 깨지지 않아야 한다.
5. **꼭 지킬 것**: 화면(`ISettingsView`)과 값·적용(`GameSettings`, `SettingsApplier`)을 분리한다. 나중에 윤주 UI 아트로 화면만 바꿔도 값·적용 코드는 그대로여야 한다.
### 하지 말아야 할 것 (범위 밖)
- 키 설정(키 바꾸기), 그래픽 품질 등급, 밝기·감마, 언어 선택, 게임 종료·메인 메뉴로 나가기 버튼, 일시정지 전용 메뉴(계속하기·저장), 컨트롤러 입력
- BGM·효과음 볼륨을 `SoundManager`/믹서에 연결하는 코드, 오디오 믹서 에셋 생성(영욱 담당)
- 마우스 감도를 `ThirdPersonCamera`에 연결하는 코드(재웅 담당, 파일 수정 금지)
- 설정창을 씬이나 `Services` 프리팹에 직접 배치하는 일, 프리팹 제작, 최종 UI 아트
- `ProjectSettings`·`Packages`·공용 inputactions 변경, 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. 다른 UI가 아무것도 열려 있지 않은 상태에서 Esc를 누르면 설정창이 열리고, 다시 Esc를 누르면 닫힌다. `02_HouseRaid`와 `03_Settlement` 모두에서 동작한다(씬에 따로 배치하지 않았는데도).
  2. 인벤토리가 열려 있을 때 Esc는 **인벤토리만** 닫고 설정창은 열리지 않는다. 한 번 더 누르면 그때 설정창이 열린다.
  3. 아이템을 드래그 중일 때 Esc는 드래그만 취소하고 설정창이 열리지 않는다.
  4. 마을의 상점·이정표·개조·창고·취침 확인 화면이 열려 있을 때 Esc는 그 화면만 닫고 설정창이 열리지 않는다(각각 확인).
  5. 설정창이 열리면 `Time.timeScale`이 0이 되고 닫으면 **열기 전 값**으로 돌아온다. 마을에서는 `TownInputLock`이 열 때 한 번 걸리고 닫을 때 풀려 닫은 뒤 이동·E 상호작용이 정상이다. 열린 채 씬이 바뀌어도 값이 복원된다.
  6. 마스터 볼륨 슬라이더를 움직이면 `AudioListener.volume`이 같은 값이 된다. BGM·효과음 볼륨, 마우스 감도는 `GameSettings`의 값이 슬라이더와 같다.
  7. 값을 바꾸고 설정창을 닫은 뒤 Play를 멈췄다가 다시 시작하면 같은 값으로 시작한다. 저장된 값이 범위 밖·`NaN`이면 기본값으로 시작한다. [기본값]은 모든 항목을 기본값으로 되돌린다.
  8. 첫 실행(저장된 화면 값 없음)에서는 화면 설정을 건드리지 않는다. 화면 모드·해상도를 고르면 `Screen.SetResolution`이 선택한 값으로 호출된다.
  9. 해상도 목록에 같은 가로×세로가 중복으로 나오지 않고 현재 해상도가 선택되어 있다. 한글이 깨지지 않는다.
  10. 다른 담당 파일, 씬, 프리팹, `ProjectSettings`가 변경되지 않았다(변경 파일 목록으로 확인). 기존 인벤토리·줍기·상점 동작이 그대로다.
  11. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 `00_Bootstrap`을 재생하고(그리고 `02_HouseRaid`를 직접 재생해서도), 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)로 Esc·I를 입력해 실제 Input System 경로로 위 1~5번을 재현한다. 상태를 직접 덮어쓰지 않는다. 같은 프레임에 닫힘과 열림이 겹치는지 확인하려면 Esc 한 번 입력 후 프레임별 `IsOpen`과 인벤토리 상태를 기록한다.
  - 슬라이더·드롭다운은 가상 마우스(클릭·드래그)로 시도한다. 불가능하면 UI 컴포넌트의 값을 바꿔 이벤트 경로를 확인하되, **그렇게 했다고 보고서에 적는다**.
  - **에디터에서는 창 모드·해상도가 실제로 바뀌지 않는다.** 에디터에서는 `SetResolution` 호출 인자와 저장 값까지만 확인하고, 실제 창 변화는 **빌드에서 사람 확인 필요(미검증)** 으로 적는다. 슬라이더 조작감과 화면 구성도 사람 확인이 필요하다.
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.## SM 결정이 필요한 항목
- 없음. 다음은 이 지시서가 정한 시작값이며 총명이 조정한다: 볼륨 기본값(1, 0.8, 0.8), 감도 범위(0.25~2), 열린 동안 시간 정지.
- 확인 요청: 설정창을 `Services` 프리팹이나 씬에 넣지 않고 **`RuntimeInitializeOnLoadMethod`로 스스로 만드는 방식**은 `ServicesBootstrapper`와 같은 패턴이지만 `AGENTS.md` 6장의 "지속 서비스는 `Services` 프리팹"과 다르다. 이번 단계는 `Services.prefab`을 SM 합의 없이 건드리지 않으려고 이 방식을 쓴다. 이견이 있으면 SM이 알려 준다.
## 인계 (이 단계 밖, 다른 담당이 한다)
- **영욱**: `SoundManager`(#47) 병합 후 BGM·효과음 재생 볼륨에 `GameSettings.BgmVolume`·`SfxVolume`을 곱하고, `OnChanged`를 구독해 즉시 반영한다. **마스터는 `AudioListener.volume`으로 이미 적용되므로 곱하지 않는다.**
- **재웅**: `ThirdPersonCamera`의 `rotationSensitivity`에 `GameSettings.MouseSensitivity`를 곱한다. 설정창이 열려 있는 동안(`SettingsController.IsOpen`) 카메라 회전(마우스 오른쪽 버튼)이 계속되는 문제도 이때 막는다.
- 알려진 제약: `Time.timeScale = 0`이어도 `ThirdPersonCamera`는 마우스 오른쪽 버튼 회전을 받는다. 설정창이 열린 동안 누른 점프 입력이 닫은 뒤에 반영될 수 있다. 둘 다 위 인계와 재웅 W3-2에서 확인한다.
## 에셋(모델·텍스처·머티리얼) 처리
- 에셋을 추가하지 않는다. 설정창은 유니티 기본 UI(Slider, Dropdown, Toggle, Text)로 코드에서 만든다. 색·크기는 인스펙터가 아니라 코드 상수로 한곳에 모아 두어 나중에 윤주 UI 아트(#76)로 바꾸기 쉽게 한다. 이름에 TEMP를 표시한다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 총명 3주차 W3-6(설정창, 기본 기능) 작업을 진행해줘.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #103 본문과 최신 댓글
- Docs/Handoffs/week3-chongmyeong-w3-6-settings.md
- Docs/Handoffs/week3-dev-roadmap.md
- Assets/_Project/Scripts/Settlement/Town/TownInputLock.cs, UI/Inventory/InventoryToggle.cs, Settlement/Shop/ShopView_TEMP.cs (읽기만, 패턴 참고)
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
- Scripts/Settings/GameSettings.cs (static): MasterVolume 0~1(1), BgmVolume 0~1(0.8), SfxVolume 0~1(0.8), MouseSensitivity 0.25~2 배율(1), ScreenMode(FullScreenMode), 해상도 가로·세로. Set...(범위 자르기, NaN 무시), ResetToDefaults(), event OnChanged(실제로 바뀔 때만). PlayerPrefs 저장(키 접두어 nutnut.settings.), 범위 밖·NaN 저장값은 기본값으로 복구, 닫을 때와 종료 시 PlayerPrefs.Save(). SubsystemRegistration 에서 상태 초기화.
- Scripts/Settings/SettingsApplier.cs: 마스터 볼륨은 AudioListener.volume 에 적용. 화면은 Screen.SetResolution(w, h, mode), 저장된 화면 값이 없으면(첫 실행) 건드리지 않는다. BGM·효과음 볼륨과 마우스 감도는 값만 제공(적용 안 함). BeforeSceneLoad 에서 저장값을 불러와 적용.
- Scripts/UI/Settings/SettingsController.cs: DontDestroyOnLoad 오브젝트 1개를 RuntimeInitializeOnLoadMethod(BeforeSceneLoad)로 자동 생성(씬·Services 프리팹 수정 금지, 중복 생성 방지). EventSystem 이 없으면 열 때 InputSystemUIInputModule 이 붙은 것을 생성(있으면 만들지 않음). Esc 로 열고 닫기. 다른 UI(TownInputLock.IsLocked, DebugPanel_TEMP.BlocksEscape, 열린 InventoryToggle.IsVisible, BagGridUI.IsDragging, 취침 확인 중)가 열려 있었으면 열지 않는다: 매 프레임 LateUpdate 에서 "다른 UI 열림" 스냅샷을 저장하고 다음 프레임 Esc 에서 그 스냅샷으로 판단(처리 순서와 무관, 같은 프레임 닫힘+열림 방지). 참조는 씬 로드 후 한 번 찾아 캐시(매 프레임 Find 금지). 다른 담당 파일은 수정 금지, 알 수 없는 경우는 Issue 에 보고.
- 열려 있는 동안 Time.timeScale = 0(닫을 때 열기 전 값 복원), 마을은 TownInputLock.Lock() 정확히 한 번 후 닫을 때 Unlock(). 열린 채 씬이 바뀌면 안전하게 닫고 복원. public static bool IsOpen 제공.
- ISettingsView + SettingsView_TEMP(코드로 구성, 기존 TEMP 뷰와 같은 폰트 처리, 한글 깨짐 없음): 마스터·BGM·효과음 볼륨 슬라이더(값 표시), 마우스 감도 슬라이더(배율 표시), 화면 모드(전체화면/테두리 없는 창/창 모드), 해상도 드롭다운(Screen.resolutions 에서 가로×세로 중복 제거, 큰 순서, 현재 해상도 선택), [기본값], [닫기]. 즉시 반영, 되돌리기 타이머 없음. 화면 가운데 어두운 배경 위, 다른 UI 보다 위. 화면과 값·적용 코드는 분리.
[범위 밖]
- 키 설정, 그래픽 품질, 밝기, 언어, 게임 종료·메인 메뉴 버튼, 일시정지 전용 메뉴, 컨트롤러 입력
- BGM·효과음을 SoundManager/믹서에 연결(영욱), 감도를 ThirdPersonCamera 에 연결(재웅), 믹서 에셋 생성, 씬·Services 프리팹 배치, 프리팹 제작, 최종 UI 아트
- 다른 담당 파일 전부(ThirdPersonCamera, Scripts/Audio, Scripts/Settlement, Scripts/Core), 씬·프리팹, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (아무 UI 없을 때 Esc 로 열고 닫기(02·03 모두), 인벤토리 열림·드래그·마을 패널(상점·이정표·개조·창고·취침 확인) 중 Esc 는 설정창을 열지 않음, timeScale·TownInputLock 복원, 마스터 볼륨이 AudioListener.volume 과 일치, 값 저장·재시작 유지·범위 밖 복구·기본값, 첫 실행 화면 불변·SetResolution 인자, 해상도 중복 없음·한글, 다른 담당 파일·씬·ProjectSettings 불변, 콘솔 깨끗)
- Unity MCP 로 00_Bootstrap 재생(그리고 02_HouseRaid 직접 재생), 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 Esc·I 입력을 넣어 실제 Input System 경로 검증, Esc 한 번 뒤 프레임별 IsOpen·인벤토리 상태 기록 첨부. 슬라이더·드롭다운은 가상 마우스를 시도하고 불가능하면 컴포넌트 값 설정으로 이벤트 경로를 확인하되 그렇게 했다고 보고서에 명시. 에디터에서는 창 모드·해상도가 실제로 바뀌지 않으므로 SetResolution 인자·저장 값까지만 확인하고 실제 창 변화는 빌드에서 사람 확인 필요(미검증)로 명시. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #103 댓글에 올림. 미검증 항목 명시.
```