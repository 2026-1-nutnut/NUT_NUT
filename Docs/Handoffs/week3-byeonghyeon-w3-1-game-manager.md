# 작업 지시서 (Kiro → Codex) — 병현 3주차 W3-1: GameManager 개편 (하루 흐름)
## Issue 번호 / 목표
- Issue: #75
- 목표: `GameManager`를 **하루 흐름의 단일 진입점**으로 개편한다. 약탈 구역 선택 → 약탈 → 종료(탈출·발각·기절) → 정리·판매 → 취침 → 다음 날 아침이 코드 한 곳에서 돌아가게 하고, 다른 담당(재웅·병현)이 부를 수 있는 API(`StartRaid`, `EndRaid`, `RequestSleep`)와 정적 접근점(`GameManager.Instance`)을 만든다.
- 이 단계는 **`GameManager` 코드와 흐름 검증**까지다. 마을 컨트롤러(취침·이정표)를 실제로 연결하고 `TownDayLoop_TEMP`를 지우는 일, `Services` 프리팹 구성, 상점 Day 연결은 W3-2다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Core/GameManager.cs`, `Assets/_Project/Scripts/Core/SceneLoader.cs`, `Assets/_Project/Scripts/Core/DayPhase.cs`, 신규 `Assets/_Project/Scripts/Core/RaidEndReason.cs` (**이번 단계에 한해 SM 허용**: `GameManager`·`SceneLoader` 수정 허용 확인됨. `DayPhase`와 신규 `RaidEndReason`은 `GameManager` 개편에 필요한 범위만)
- 씬: 수정하지 않는다.
- 프리팹: **`Resources/Services.prefab`은 수정하지 않는다**(SM 합의 전). 직렬화된 `currentPhase: 1`은 아래 필드 이름 변경으로 우회한다.
- **수정 금지**: `Scripts/Core/Inventory/`, `Scripts/Core/Items/`, `Scripts/Core/StateMachine/`, `ServicesBootstrapper.cs`(필요하면 Issue에 보고), `Scripts/Player/`, `Scripts/Raid/`, `Scripts/Inventory/`, `Scripts/UI/`, `ProjectSettings`, `Packages`, `00_Bootstrap.unity` 등 모든 씬.
## 관련 API / 선행 작업
- 선행 작업(의존): 병현 Step 5(취침·이정표, 병합 완료), 1주차 SM-2(`SceneLoader`·`Services`)
- 현재 구조(develop 기준):
  - `GameManager`: `DayPhase`{`MorningNest`, `NightRaid`, `EveningSort`, `Sleep`}, 직렬화 `currentDay`(1), `currentPhase`(기본 `NightRaid`), `raidSceneName`(`02_HouseRaid`), `settlementSceneName`(`03_Settlement`). 이벤트 `OnPhaseChanged`, `OnDayChanged`, `OnSceneTransitionRequested`. `Start()`가 `EnterCurrentPhase()`를 호출한다. `AdvancePhase()`는 디버그 메뉴. **정적 접근점 없음.** `MorningNest`·`Sleep`은 TODO.
  - `SceneLoader`: `GameManager.OnSceneTransitionRequested`를 구독. 단일 모드 로드, **첫 요청은 활성 씬이 `00_Bootstrap`일 때만 처리**하고 직접 재생한 씬은 유지한다. 현재 씬으로의 요청은 무시한다. 로딩 중 요청은 대기열에 한 개 쌓는다.
  - `Resources/Services.prefab`: `GameManager` + `SceneLoader`. 직렬화 값에 `currentPhase: 1`이 있다. `ServicesBootstrapper`가 `BeforeSceneLoad`에 생성하고 `DontDestroyOnLoad`한다.
  - 마을: `NestSleepController.OnSleepRequested`(취침 확정), `RaidSignpostController.OnRaidZoneSelected(string zoneId)`(예: `house_01`). 임시로 `TownDayLoop_TEMP`가 취침 시 상점 Day를 올린다.
- 규칙: `AGENTS.md` 6장(단일 모드 씬 로드, `Services` 지속 서비스, 씬 간 인스펙터 참조 금지, 직접 `SceneManager.LoadScene` 금지).
## 구현 범위
### 해야 할 것
- **하루 흐름**(확정):
  ```
  MorningNest(03_Settlement) --StartRaid(zoneId)--> NightRaid(02_HouseRaid)
  NightRaid --EndRaid(reason)--> EveningSort(03_Settlement)
  EveningSort --RequestSleep()--> Sleep --(같은 프레임)--> Day+1 --> MorningNest(03_Settlement)
  ```
- `RaidEndReason` (신규, `Scripts/Core/RaidEndReason.cs`): `Extracted`(탈출 성공), `Caught`(발각), `Fainted`(기절).
- `GameManager` 정적 접근점: `public static GameManager Instance { get; private set; }`.
  - `Awake`에서 설정하고 `OnDestroy`에서 자신일 때만 해제한다. 이미 `Instance`가 있으면 중복 인스턴스를 로그와 함께 파괴한다.
  - 에디터 도메인 리로드를 끈 경우에도 남지 않도록 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`에서 `Instance = null`로 초기화한다(`ServicesBootstrapper`의 방식과 같게).
- 새 API(모두 현재 단계가 맞지 않으면 **상태를 바꾸지 않고 경고 로그와 함께 `false`를 반환**한다):
  - `bool StartRaid(string zoneId)`: `MorningNest`에서만. `zoneId`가 비어 있으면 거부. `CurrentRaidZoneId`를 저장하고 `NightRaid`로 전환, 약탈 씬을 요청한다. 구역별 씬 분기는 하지 않는다(지금은 `02_HouseRaid` 한 개).
  - `bool EndRaid(RaidEndReason reason)`: `NightRaid`에서만. `LastRaidResult`를 저장하고 `EveningSort`로 전환, 마을 씬을 요청한다. 압수·기절 손실 처리는 호출한 쪽(재웅 W3-9)이 한다. `GameManager`는 사유만 기록한다.
  - `bool RequestSleep()`: `EveningSort`에서만. 단계가 `Sleep`을 거쳐 날짜가 1 늘고 `MorningNest`가 된다. 마을 씬은 이미 열려 있으므로 씬 전환은 일어나지 않아도 된다(`SceneLoader`가 현재 씬 요청을 무시한다).
- 읽기 속성: `CurrentDay`, `CurrentPhase`, `CurrentRaidZoneId`(약탈 중이 아니면 `null`), `LastRaidResult`(`RaidEndReason?`).
- 이벤트: 기존 `OnPhaseChanged(DayPhase)`, `OnDayChanged(int)`, `OnSceneTransitionRequested(string)`를 유지하고 `OnRaidStarted(string zoneId)`, `OnRaidEnded(RaidEndReason)`를 추가한다. **발생 순서**(취침): `OnPhaseChanged(Sleep)` → `OnDayChanged(day+1)` → `OnPhaseChanged(MorningNest)`.
- 시작 단계: 새 직렬화 필드 `startPhase`(기본 `MorningNest`)를 쓴다. **기존 `currentPhase` 필드는 새 이름으로 바꿔** `Services.prefab`에 남은 `currentPhase: 1`이 무시되게 한다(프리팹을 수정하지 않는다). 새 이름과 이유를 코드 주석에 적는다.
- **직접 재생 동기화**: `Start()`에서 활성 씬이 약탈 씬(`raidSceneName`)이면 `NightRaid`로(구역 id `"debug"`), 정리 씬(`settlementSceneName`)이면 `startPhase`가 `NightRaid`가 아닌 한 `MorningNest`로 시작한다. `00_Bootstrap`에서 시작하면 `startPhase`를 따른다. 이렇게 해야 담당자가 `02_HouseRaid`를 직접 재생해도 `EndRaid`를 시험할 수 있고, 직접 재생한 씬은 유지된다(`SceneLoader` 기존 동작).
- `AdvancePhase()`(디버그 메뉴)는 **새 흐름을 따르도록** 유지한다: `MorningNest` → `StartRaid("debug")`, `NightRaid` → `EndRaid(Extracted)`, `EveningSort` → `RequestSleep()`.
- `SceneLoader`는 필요한 경우에만 최소로 수정한다(예: 새 이벤트 구독 정리). 수정했다면 이유를 보고서에 적는다.
### 하지 말아야 할 것 (범위 밖)
- `NestSleepController`·`RaidSignpostController`와 `GameManager`의 실제 연결, `TownDayLoop_TEMP` 삭제, 상점 `SetDay` 연결, `Services` 프리팹 수정, 씬 수정(W3-2)
- 저장·불러오기, 월세 납부·실패 처리, 구역별 씬 분기, 로딩 화면
- 압수·기절 손실 계산, 탈출 지점 판정(재웅 담당)
- `ServicesBootstrapper`, `IInventory`, 다른 담당 폴더 수정, 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. `GameManager.Instance`가 `Services`에서 만들어진 인스턴스를 가리키고, 씬이 바뀌어도 유지되며, 중복 인스턴스는 만들어지지 않는다. 플레이를 멈추고 다시 시작해도 이전 `Instance`가 남지 않는다.
  2. `00_Bootstrap`에서 재생하면 `MorningNest`로 시작해 `03_Settlement`이 열린다.
  3. `StartRaid("house_01")` → 단계 `NightRaid`, `CurrentRaidZoneId == "house_01"`, `02_HouseRaid`가 로드된다. `OnRaidStarted("house_01")`가 한 번 발생한다.
  4. `EndRaid(Extracted)`(그리고 `Caught`, `Fainted`) → 단계 `EveningSort`, `LastRaidResult`가 해당 값, `03_Settlement`이 로드된다. `OnRaidEnded`가 한 번 발생한다.
  5. `RequestSleep()` → 이벤트 순서가 `OnPhaseChanged(Sleep)`, `OnDayChanged(day+1)`, `OnPhaseChanged(MorningNest)`이고, 최종 단계 `MorningNest`, 날짜가 정확히 1 증가한다. 씬 로드가 중복으로 일어나지 않는다.
  6. 잘못된 단계에서의 호출은 모두 거부된다: `MorningNest`에서 `EndRaid`/`RequestSleep`, `NightRaid`에서 `StartRaid`/`RequestSleep`, `EveningSort`에서 `StartRaid`/`EndRaid`, 빈 `zoneId`. 반환값 `false`, 단계·날짜·씬이 그대로, 이벤트가 발생하지 않는다.
  7. 하루 전체를 두 번 돌려도(2일) 날짜가 3이 되고 단계가 정확히 순환한다.
  8. `02_HouseRaid`를 직접 재생하면 `NightRaid`로 동기화되고 씬이 유지되며 `EndRaid(Extracted)`가 동작한다. `03_Settlement`을 직접 재생하면 `MorningNest`로 시작하고 씬이 유지된다.
  9. `Services.prefab`과 모든 씬이 변경되지 않았다(변경 파일 목록으로 확인). `AdvancePhase()`가 새 흐름대로 동작한다.
  10. 마을(상점·취침·이정표) 기존 기능이 그대로 동작한다. 콘솔에 오류와 경고가 없다(의도한 거부 경고는 제외하고 보고서에 따로 적는다).
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 `00_Bootstrap`을 재생하고, 코드 실행으로 `GameManager.Instance`의 API를 호출해 위 순서를 재현한다. 호출 후 활성 씬 이름, 단계, 날짜, 이벤트 로그를 단계마다 보고서에 붙인다. 이 단계는 UI 입력이 아니라 **API 호출 검증**이므로, 보고서에 그렇게 명시한다(실제 취침·이정표 버튼 경로는 W3-2에서 검증).
  - 이벤트 순서는 구독 코드로 기록해 순서대로 붙인다. 직접 재생 시나리오(위 8번)도 각각 확인한다.
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.
## SM 결정이 필요한 항목
- 이번 단계는 `Resources/Services.prefab`과 `00_Bootstrap.unity`를 수정하지 않는다(SM 합의 전). W3-2에서 필요하면 SM 합의 후 진행한다.
- `Scripts/Core/`의 `GameManager`, `SceneLoader` 수정은 SM이 허용했다. 신규 `RaidEndReason.cs`와 `DayPhase.cs` 수정은 이 개편에 필요한 범위만 하고, 공통 API 변경으로 보고한다(다른 담당이 `EndRaid(RaidEndReason)`를 쓰게 되므로 PR 설명에 시그니처를 명시한다).
## 에셋(모델·텍스처·머티리얼) 처리
- 해당 없음(코드 작업). 임시 UI·오브젝트를 만들지 않는다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 3주차 W3-1(GameManager 개편: 하루 흐름) 작업을 진행해줘.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #75 본문과 최신 댓글
- Docs/Handoffs/week3-byeonghyeon-w3-1-game-manager.md
- Docs/Handoffs/week3-dev-roadmap.md
- Assets/_Project/Scripts/Core/GameManager.cs, SceneLoader.cs, ServicesBootstrapper.cs (현재 구조)
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
- 흐름: MorningNest(03_Settlement) -StartRaid(zoneId)-> NightRaid(02_HouseRaid) -EndRaid(reason)-> EveningSort(03_Settlement) -RequestSleep()-> Sleep -> (같은 프레임) Day+1 -> MorningNest(03_Settlement).
- Scripts/Core/RaidEndReason.cs 신규: Extracted / Caught / Fainted.
- GameManager: public static GameManager Instance (Awake 에서 설정, OnDestroy 에서 자신일 때만 해제, 중복 인스턴스는 로그 후 파괴, SubsystemRegistration 에서 null 초기화).
- bool StartRaid(string zoneId): MorningNest 에서만, 빈 zoneId 거부, CurrentRaidZoneId 저장, NightRaid 전환, 약탈 씬 요청(구역별 분기 없음). bool EndRaid(RaidEndReason): NightRaid 에서만, LastRaidResult 저장, EveningSort 전환, 마을 씬 요청(압수·기절 손실 처리는 호출자 몫). bool RequestSleep(): EveningSort 에서만, Sleep 을 거쳐 Day+1, MorningNest. 단계가 안 맞으면 상태 불변·경고 로그·false.
- 읽기 속성 CurrentDay / CurrentPhase / CurrentRaidZoneId(약탈 아니면 null) / LastRaidResult(RaidEndReason?). 이벤트: 기존 OnPhaseChanged / OnDayChanged / OnSceneTransitionRequested 유지 + OnRaidStarted(string) / OnRaidEnded(RaidEndReason). 취침 시 순서: OnPhaseChanged(Sleep) -> OnDayChanged(day+1) -> OnPhaseChanged(MorningNest).
- 시작 단계: 새 필드 startPhase(기본 MorningNest). 기존 currentPhase 필드는 이름을 바꿔 Services.prefab 의 currentPhase: 1 이 무시되게 한다(프리팹 수정 금지, 이유를 코드 주석에).
- 직접 재생 동기화: Start 에서 활성 씬이 02_HouseRaid 면 NightRaid(구역 "debug"), 03_Settlement 면 MorningNest, 00_Bootstrap 이면 startPhase. 직접 재생한 씬은 유지(SceneLoader 기존 동작).
- AdvancePhase()(디버그)는 새 흐름: MorningNest->StartRaid("debug"), NightRaid->EndRaid(Extracted), EveningSort->RequestSleep().
- SceneLoader 는 필요할 때만 최소 수정(이유를 보고서에).
[범위 밖]
- NestSleepController / RaidSignpostController 실제 연결, TownDayLoop_TEMP 삭제, 상점 SetDay 연결, Services 프리팹·씬 수정(W3-2)
- 저장·불러오기, 월세, 구역별 씬 분기, 로딩 화면, 압수·기절 계산, 탈출 지점 판정
- ServicesBootstrapper / IInventory / 다른 담당 폴더·씬 / 문서 파일 커밋 금지. ProjectSettings / Packages 변경 금지. Resources/Services.prefab, 00_Bootstrap.unity 수정 금지(SM 합의 전)
[완료 기준 / 검증]
- 지시서의 확인 항목 1~10 통과 (Instance 유지·중복 방지·재시작 초기화, Bootstrap 시작이 MorningNest/03, StartRaid, EndRaid 3종, 취침 이벤트 순서와 날짜 +1, 잘못된 단계 호출 전부 거부(상태·씬·이벤트 불변), 2일 순환, 직접 재생 동기화, 프리팹·씬 불변과 AdvancePhase, 마을 기존 기능 유지·콘솔 깨끗)
- Unity MCP 로 00_Bootstrap 재생 후 코드 실행으로 GameManager.Instance API 를 호출해 순서를 재현하고, 단계마다 활성 씬·단계·날짜·이벤트 로그를 보고서에 첨부(API 호출 검증임을 명시, 실제 취침·이정표 버튼 경로는 W3-2). 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/Nest 커밋·push
- PR 설명에 새 공통 API 시그니처(StartRaid / EndRaid / RequestSleep / RaidEndReason / Instance)를 명시
- 완료 후 result-template.md 양식 보고서를 Issue #75 댓글에 올림. 미검증 항목 명시.
```