# 작업 지시서 (Kiro → Codex) — SM 1주차 SM-3: 씬 전환기와 상시 서비스

## Issue 번호 / 목표
- Issue: #23
- 목표: 지역 씬(`02_HouseRaid`, `03_Settlement`)을 single 모드로 전환하는 `SceneLoader`와, 씬을 넘어 유지되는 **상시 서비스**(`GameManager`, `SceneLoader`)를 자동 생성하는 구조를 만든다. 어느 씬에서 Play해도 서비스가 생성되어 각자 씬에서 단독 테스트할 수 있어야 한다.
- 규칙 원문: `AGENTS.md` 6장. 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`
- 방식 변경 이력: 처음에는 additive 방식으로 지시서를 썼으나, 지역 씬이 동시에 로드될 일이 없어서 single 모드 + 상시 서비스로 확정했다.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/SM
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영, SM-2 PR #26 병합 포함)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Core/` (`SceneLoader.cs`, `ServicesBootstrapper.cs` 신규)
- 프리팹/리소스: `Assets/_Project/Resources/Services.prefab`(신규), `Assets/_Project/Prefabs/Common/EventSystem.prefab`(신규)
- 씬: **수정하지 않는다.** `01_Nest`, `02_HouseRaid`, `03_Settlement`는 물론 `00_Bootstrap`도 필요한 경우가 아니면 건드리지 않는다.

## 관련 API / 선행 작업
- 관련 공통 API: `Scripts/Core/GameManager.cs`의 `OnSceneTransitionRequested(string)`, `DefaultRaidSceneName`, `DefaultSettlementSceneName` (변경 금지, 읽기만)
- 선행 작업(의존): SM-1 병합 완료. SM-2(Issue #22, PR #26)와는 독립이지만 같은 `dev/SM` 브랜치이므로 **PR #26이 병합된 뒤 시작한다.**

## 구현 범위

### 해야 할 것
- **상시 서비스 프리팹** `Resources/Services.prefab`: 루트에 `GameManager`와 `SceneLoader`를 둔다. 카메라, `AudioListener`, `EventSystem`, UI는 넣지 않는다. `GameManager`의 씬 이름 필드는 기존 기본값(`02_HouseRaid`, `03_Settlement`)을 그대로 쓴다.
- **`ServicesBootstrapper`** (정적 클래스, 네임스페이스 없음): `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`에서 `Resources.Load("Services")`로 프리팹을 한 번만 생성하고 `DontDestroyOnLoad`를 적용한다.
  - 이미 생성돼 있으면 다시 만들지 않는다(중복 방지). 정적 상태는 `SubsystemRegistration`에서 초기화해 도메인 리로드를 끈 설정에서도 안전하게 한다.
  - 프리팹을 찾지 못하면 오류 로그를 남기고 중단한다.
- **`SceneLoader`** : `MonoBehaviour`. `GameManager` 참조는 같은 프리팹 안이므로 인스펙터 필드로 받는다.
  - `OnEnable`에서 `GameManager.OnSceneTransitionRequested`를 구독하고 `OnDisable`에서 해제한다. `GameManager.Start()`가 최초 요청을 보내므로 구독은 `Start`보다 먼저 끝나야 한다.
  - 요청받은 씬을 `LoadSceneMode.Single`로 비동기 로드한다. 로드가 끝나면 이벤트 `OnSceneLoaded(string sceneName)`를 발생시킨다.
  - 요청받은 씬이 **지금 열려 있는 씬과 같으면 무시한다**(자기 자신을 다시 로드하지 않는다).
  - 로드 중에 새 요청이 오면 가장 마지막 요청 하나만 대기시켜 현재 로드가 끝난 뒤 처리한다.
  - 씬 이름이 빌드 설정에 없으면 오류 로그를 남기고 아무것도 로드하지 않는다.
  - **최초 요청 처리 규칙**: 게임이 `00_Bootstrap`에서 시작한 경우에만 `GameManager`의 최초 요청(약탈 씬 로드)을 처리한다. 다른 씬(Sandbox, 02, 03 등)에서 직접 Play한 경우에는 최초 요청을 무시하고 지금 열린 씬을 그대로 유지한다. 이후 `AdvancePhase()`로 발생하는 요청은 정상 처리한다. 이 규칙이 없으면 개발자가 Sandbox에서 Play할 때 열려 있던 씬이 02로 교체돼 버린다.
- **`EventSystem` 공용 프리팹** `Prefabs/Common/EventSystem.prefab`: `EventSystem` + **`InputSystemUIInputModule`**. 프로젝트는 새 Input System만 활성(`activeInputHandler: 1`)이라 `StandaloneInputModule`은 쓰지 않는다. 각 지역 씬 담당이 UI가 필요할 때 이 프리팹을 씬에 한 개 놓는다.

### 하지 말아야 할 것 (범위 밖)
- 씬 파일 수정(`00_Bootstrap` 포함). 프리팹을 씬에 배치하지 않는다.
- `GameManager`·`IInventory` 수정, 인벤토리 접근점 변경(SM-2 완료)
- `PlayerInventory`를 서비스 프리팹에 넣는 일(총명 Step 1 병합 후 통합 단계에서 한다), 인벤토리 UI
- 화면 전환 연출(페이드 등), 저장/불러오기, 로딩 UI
- `Play From Bootstrap` 에디터 메뉴, `AudioListener` 따라가기, 로드된 씬의 컴포넌트 비활성화 처리 (single 모드에서는 필요 없다)
- ProjectSettings / Packages 변경(빌드 설정의 씬 목록 00~03은 이미 들어 있음), 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준: 에디터에서 아래가 확인된다.
  1. `00_Bootstrap`에서 Play하면 서비스가 한 번 생성되고(`DontDestroyOnLoad`), `GameManager`의 최초 요청으로 `02_HouseRaid`가 single 모드로 로드된다.
  2. `GameManager.AdvancePhase()`를 호출하면 `03_Settlement`로 교체되고, 다시 호출하면 `02_HouseRaid`로 돌아온다. 전환 전후에 서비스 인스턴스는 같다(인스턴스 ID 동일).
  3. `02_HouseRaid`나 Sandbox 씬에서 직접 Play해도 서비스가 자동 생성되고, 최초 요청은 무시되어 열려 있던 씬이 그대로 유지된다. 그 상태에서 `AdvancePhase()`를 호출하면 정상 전환된다.
  4. 서비스가 이미 있을 때 `00_Bootstrap`을 다시 로드해도 서비스가 중복 생성되지 않는다.
  5. 같은 씬을 연속으로 요청해도 다시 로드되지 않는다.
  6. 존재하지 않는 씬 이름을 요청하면 오류 로그만 남고 상태가 깨지지 않는다.
  7. 로드 중에 요청이 여러 번 와도 마지막 요청 하나만 처리된다.
  8. 서비스 프리팹에 카메라, `AudioListener`, `EventSystem`, UI가 없다. `EventSystem` 공용 프리팹은 `InputSystemUIInputModule`을 쓰고 `StandaloneInputModule`은 없다.
  9. 콘솔에 의도한 로그 외의 오류·경고가 없다("There are 2 audio listeners" 경고가 없어야 한다).
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 Play하고 열린 씬 목록, 활성 씬, 서비스 인스턴스 ID, 콘솔을 확인해 보고서에 붙인다.
  - **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 확정된 결정: single 모드 전환, 상시 서비스 자동 생성, 카메라·조명·`AudioListener`·`EventSystem`은 지역 씬이 각자 소유. 인벤토리 UI 캔버스는 씬마다 프리팹으로 둔다.
- 본 작업은 `Scripts/Core/`와 `Resources/`를 수정하는 공통 변경이므로 SM이 직접 검토한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 에셋 없음. 프리팹은 로직 컴포넌트만 가진다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 SM 1주차 SM-3(씬 전환기와 상시 서비스) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙: single 모드 + 상시 서비스)
- GitHub Issue #23 본문과 최신 댓글
- Docs/Handoffs/week1-sm-scene-loader-bootstrap.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/SM 에서 작업 (SM-2 PR #26 이 develop 에 병합된 뒤 시작):
    git checkout dev/SM
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Resources/Services.prefab: 루트에 GameManager + SceneLoader. 카메라/AudioListener/EventSystem/UI 는 넣지 않는다.
- Scripts/Core/ServicesBootstrapper.cs: RuntimeInitializeOnLoadMethod(BeforeSceneLoad)에서 Resources.Load("Services")를 한 번만 생성 + DontDestroyOnLoad. 중복 생성 방지, SubsystemRegistration 에서 정적 상태 초기화, 프리팹이 없으면 오류 로그.
- Scripts/Core/SceneLoader.cs: GameManager.OnSceneTransitionRequested 를 OnEnable/OnDisable 로 구독, LoadSceneMode.Single 비동기 로드, 현재 열린 씬과 같은 요청 무시, 로드 중 요청은 마지막 하나만 대기, 빌드 설정에 없는 씬은 오류 로그, OnSceneLoaded 이벤트.
- 최초 요청 규칙: 게임이 00_Bootstrap 에서 시작한 경우에만 GameManager 의 최초 요청을 처리한다. 다른 씬(Sandbox/02/03)에서 직접 Play 하면 최초 요청을 무시하고 열린 씬을 유지한다. 이후 AdvancePhase 요청은 정상 처리.
- Prefabs/Common/EventSystem.prefab: EventSystem + InputSystemUIInputModule (StandaloneInputModule 금지).

[범위 밖]
- 씬 파일 수정(00_Bootstrap 포함), 프리팹을 씬에 배치, GameManager/IInventory 수정, PlayerInventory·인벤토리 UI, 전환 연출·저장/불러오기
- Play From Bootstrap 메뉴, AudioListener 따라가기, 로드된 씬 컴포넌트 비활성화 처리
- ProjectSettings / Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (00_Bootstrap 시작 시 02 로드, AdvancePhase 로 03 전환·복귀, 서비스 인스턴스 동일, 다른 씬에서 직접 Play 시 최초 요청 무시, 중복 생성 없음, 같은 씬 재요청 무시, 잘못된 씬 이름 처리, 마지막 요청만 처리, 콘솔 깨끗)
- Unity MCP 로 Play 하여 열린 씬 목록·활성 씬·서비스 인스턴스 ID·콘솔 확인. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/SM 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #23 댓글에 올림. 미검증 항목 명시.
```