# 작업 지시서 (Kiro → Codex) — SM 1주차 SM-3: 씬 로더와 00_Bootstrap 구성

## Issue 번호 / 목표
- Issue: #23
- 목표: additive 씬 통합의 뼈대를 만든다. `GameManager`의 씬 전환 요청을 받아 지역 씬(`02_HouseRaid`, `03_Settlement`)을 additive로 로드·언로드하는 `SceneLoader`를 만들고, 공용 요소(`AudioListener`, `EventSystem`)를 `00_Bootstrap`에 한 벌만 둔다.
- 규칙 원문: `AGENTS.md` 6장. 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/SM
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Core/` (`SceneLoader.cs`, `AudioListenerFollower.cs`, `Editor/PlayFromBootstrap.cs` 신규)
- 씬: `Assets/_Project/Scenes/00_Bootstrap.unity`
- 프리팹: 없음
- **`01_Nest`, `02_HouseRaid`, `03_Settlement`는 수정하지 않는다.** 이 씬들의 중복 `AudioListener`·`EventSystem`은 씬 파일을 고치지 않고 `SceneLoader`가 로드 시점에 비활성화한다.

## 관련 API / 선행 작업
- 관련 공통 API: `Scripts/Core/GameManager.cs`의 `OnSceneTransitionRequested(string)`, `DefaultRaidSceneName`, `DefaultSettlementSceneName` (변경 금지, 읽기만)
- 선행 작업(의존): SM-1 병합 완료. SM-2(Issue #22)와는 독립이며 같은 `dev/SM` 브랜치이므로 **SM-2가 병합된 뒤 시작한다.**

## 구현 범위

### 해야 할 것
- `SceneLoader` : `MonoBehaviour`. 상시 씬 `00_Bootstrap`에 둔다.
  - `OnEnable`에서 `GameManager.OnSceneTransitionRequested`를 구독하고 `OnDisable`에서 해제한다. `GameManager.Start()`가 첫 요청을 보내므로 구독은 반드시 `Start`보다 먼저(`OnEnable`) 이뤄져야 한다. `GameManager` 참조는 인스펙터 필드로 받는다(같은 씬이라 가능).
  - 요청받은 씬을 `LoadSceneMode.Additive`로 비동기 로드한다. 로드가 끝나면 **그 씬을 활성 씬으로 지정**(`SceneManager.SetActiveScene`)해 해당 씬의 조명 설정이 적용되게 한다.
  - 새 지역 씬이 로드되면 **이전 지역 씬을 언로드**한다. 지역 씬은 한 번에 하나만 로드돼 있다. `00_Bootstrap`은 언로드하지 않는다.
  - 요청받은 씬이 이미 로드돼 있으면 무시한다. 로드 중에 새 요청이 오면 가장 마지막 요청 하나만 대기시켜 현재 로드가 끝난 뒤 처리한다.
  - 씬 이름이 빌드 설정에 없으면 오류 로그를 남기고 아무것도 로드하지 않는다.
  - 이벤트 `OnRegionSceneLoaded(string sceneName)`를 제공한다(다른 시스템이 로드 완료를 알 수 있게).
- **중복 공용 요소 비활성화**: 지역 씬이 로드된 직후 그 씬 안의 `AudioListener`와 `EventSystem` 컴포넌트를 찾아 `enabled = false`로 만든다. 개인 테스트용으로 각 씬에 들어 있는 것을 병합 후에도 충돌 없이 쓰기 위함이다. 비활성화한 개수를 로그로 남긴다.
- `00_Bootstrap.unity` 구성 (게임플레이 콘텐츠 없이 공용 요소만):
  - `GameManager`, `SceneLoader`
  - `AudioListener` 전용 오브젝트 + `AudioListenerFollower`: 카메라가 꺼지면 그 위의 `AudioListener`도 꺼지므로 카메라에서 분리한다. `LateUpdate`에서 `Camera.main`의 위치·회전을 따라간다. `Camera.main`이 null이면 이동하지 않는다.
  - `EventSystem` + **`InputSystemUIInputModule`**. 프로젝트는 새 Input System만 활성(`activeInputHandler: 1`)이라 `StandaloneInputModule`은 쓰지 않는다.
  - **카메라는 두지 않는다.** 카메라는 각 지역 씬이 가진다.
  - 인벤토리 UI 캔버스와 `PlayerInventory`는 아직 없으므로 두지 않는다. 총명 Step 2와 이후 통합 단계에서 `00_Bootstrap`에 프리팹으로 추가한다.
- `PlayFromBootstrap` (에디터 전용, `Scripts/Core/Editor/`): 메뉴 `NutNut/Play From Bootstrap`를 토글로 만들어, 켜면 Play 시작 씬을 `00_Bootstrap`으로 지정(`EditorSceneManager.playModeStartScene`)하고 끄면 해제한다. 상태는 `EditorPrefs`로 유지하고 메뉴에 체크 표시를 한다. 기본값은 꺼짐이며, 켜 둔 동안만 어느 씬을 열었든 Bootstrap부터 시작한다.

### 하지 말아야 할 것 (범위 밖)
- `01_Nest`, `02_HouseRaid`, `03_Settlement` 씬 파일 수정
- `GameManager` 수정, `IInventory` 변경, 인벤토리 접근점(SM-2)
- 화면 전환 연출(페이드 등), 저장/불러오기, 로딩 UI
- 플레이어·카메라·인벤토리·UI 구현
- ProjectSettings / Packages 변경(빌드 설정의 씬 목록은 이미 00~03이 들어 있으므로 변경 불필요), 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준: `NutNut/Play From Bootstrap`을 켠 상태로 `00_Bootstrap`을 Play했을 때 아래가 확인된다.
  1. 시작하면 `GameManager`가 약탈 단계 요청을 보내고 `02_HouseRaid`가 additive로 로드된다. 활성 씬이 `02_HouseRaid`다.
  2. `GameManager.AdvancePhase()`를 호출하면 `03_Settlement`가 로드되고 `02_HouseRaid`는 언로드된다. 다시 호출하면 반대로 전환된다.
  3. 전환 내내 `00_Bootstrap`은 로드된 상태로 남는다.
  4. 지역 씬이 로드될 때 그 씬의 `AudioListener`와 `EventSystem`이 비활성화되고, 활성 `AudioListener`는 `00_Bootstrap`의 것 하나뿐이다. "There are 2 audio listeners" 경고가 나오지 않는다.
  5. `AudioListenerFollower`가 활성 카메라를 따라간다.
  6. 같은 씬을 연속으로 요청해도 중복 로드되지 않는다.
  7. 존재하지 않는 씬 이름을 요청하면 오류 로그만 남고 상태가 깨지지 않는다.
  8. 메뉴 토글을 끄면 일반 Play가 원래대로 현재 열린 씬에서 시작한다.
  9. 콘솔에 의도한 로그 외의 오류·경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 Play하고 `SceneManager`의 로드된 씬 목록, 활성 씬, `AudioListener`/`EventSystem` 활성 개수, 콘솔을 확인해 보고서에 붙인다.
  - **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 확정된 결정: 조명은 각 씬이 갖고, `AudioListener`와 `EventSystem`은 `00_Bootstrap`에 한 벌만 둔다(기준은 `01_Nest`의 것). 카메라는 씬마다 두고 한 번에 하나만 활성이다.
- 본 작업은 `00_Bootstrap` 씬을 수정하므로 SM이 직접 검토한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 에셋 없음. `AudioListener` 전용 오브젝트에는 시각 요소를 붙이지 않는다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 SM 1주차 SM-3(씬 로더와 00_Bootstrap 구성) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #23 본문과 최신 댓글
- Docs/Handoffs/week1-sm-scene-loader-bootstrap.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/SM 에서 작업 (SM-2 / Issue #22 가 develop 에 병합된 뒤 시작):
    git checkout dev/SM
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Core/SceneLoader.cs: GameManager.OnSceneTransitionRequested 구독(OnEnable/OnDisable), 요청 씬을 Additive 비동기 로드 후 SetActiveScene, 이전 지역 씬 언로드(00_Bootstrap 은 유지), 이미 로드된 씬 무시, 로드 중 요청은 마지막 하나만 대기, 빌드 설정에 없는 씬은 오류 로그, OnRegionSceneLoaded 이벤트.
- 지역 씬 로드 직후 그 씬의 AudioListener / EventSystem 컴포넌트를 enabled=false 로 만들고 개수를 로그. 지역 씬 파일은 수정하지 않는다.
- 00_Bootstrap.unity: GameManager, SceneLoader, AudioListener 전용 오브젝트 + AudioListenerFollower(LateUpdate 에서 Camera.main 추적), EventSystem + InputSystemUIInputModule(StandaloneInputModule 금지). 카메라는 두지 않는다.
- Scripts/Core/Editor/PlayFromBootstrap.cs: 메뉴 NutNut/Play From Bootstrap 토글(EditorSceneManager.playModeStartScene, EditorPrefs 유지, 기본 꺼짐).

[범위 밖]
- 01_Nest / 02_HouseRaid / 03_Settlement 씬 수정, GameManager 수정, 인벤토리 접근점(SM-2)
- 화면 전환 연출, 저장/불러오기, 플레이어·카메라·인벤토리·UI 구현
- ProjectSettings / Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (02 로드 → AdvancePhase 로 03 전환 → 반대 전환, 00_Bootstrap 유지, 활성 AudioListener 1개, 중복 로드 없음, 잘못된 씬 이름 처리, 메뉴 토글 해제 시 원래대로)
- Unity MCP 로 Play 하여 로드된 씬 목록·활성 씬·AudioListener/EventSystem 활성 개수·콘솔 확인. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/SM 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #23 댓글에 올림. 미검증 항목 명시.
```