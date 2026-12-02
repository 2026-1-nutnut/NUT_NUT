# 작업 지시서 (Kiro → Codex) — 병현 3주차 W3-2: 전체 씬 연결 (마을 쪽)

## Issue 번호 / 목표
- Issue: 미발행 (발행 후 번호를 적는다)
- 목표: W3-1에서 만든 `GameManager`의 하루 흐름을 **마을(`03_Settlement`)에 실제로 연결**한다.
  - 하루 흐름: **낮의 마을**(MorningNest)에서 이정표로 출발 → **밤의 집**(`02_HouseRaid`, NightRaid) → 돌아오면 **야밤의 마을**(EveningSort) → 둥지에서 취침 → 다음 날 **낮의 마을**(MorningNest, 둥지 안에서 기상).
  - (보류) 가방(`PlayerInventory`)을 상시 서비스 `Resources/Services`로 옮기는 일은 이번 단계에서 하지 않는다. 총명님의 `InventoryUI` 수정이 먼저 필요하다(아래 "보류" 참조).
  - 이정표 [출발] → `GameManager.StartRaid(zoneId)`, 취침 → `GameManager.RequestSleep()`, 날짜 → 상점 `SetDay`로 연결하고 `TownDayLoop_TEMP`를 지운다.
  - 마을에 들어올 때의 위치(광장 / 다리 / 둥지)와 낮·밤 조명을 단계에 맞춘다.
  - F1 디버그 패널에 "단계 넘기기" 버튼을 넣어 마을만으로 하루 흐름을 확인할 수 있게 한다.
  - 총명님이 만든 `ShopCatalog_Main`을 상점에 연결한다(develop에 있을 때).
- 선행: 병현 W3-1(#75, PR #104) 병합 완료. 총명 W3-2(#72)의 `ShopCatalog_Main.asset` 생성(병현 승인 댓글 완료, 생성은 총명님 후속 커밋, 6번은 develop에 있을 때만 연결).
- **알려진 한계:** 가방 이동을 미뤘으므로 가방은 당분간 `03_Settlement`의 `PlayerInventory_TEMP`에 남는다. 따라서 약탈 씬으로 갔다 오면 마을의 가방 내용이 초기화된다(씬이 바뀌며 오브젝트가 사라짐). 이번 단계의 확인은 이를 전제로 한다.
- 씬(`03_Settlement.unity`)은 W3-3(마을 에셋), W3-4(창고 뭉치기)와 같은 파일이므로 **같은 `dev/Nest`에서 순서대로** 진행하고 동시에 작업하지 않는다.

## 병현 결정 (이 지시서의 근거)
- 약탈은 **밤**에 한다. 출발은 낮의 마을에서 하고, 출발하면 바로 밤의 집으로 넘어간다(해가 지는 로딩 화면이나 야행성 설정은 **보류**). 돌아오면 마을은 **야밤**이다.
- `PlayerInventory`를 `Resources/Services` 프리팹으로 옮기는 것은 **뒤로 미룬다**. 총명님이 `InventoryUI`를 `InventoryProvider.Current`로 찾게 고친 뒤 별도 단계로 한다. 마을 부분은 병현이 결정하기로 SM과 합의했다.
- 단계별 상호작용 제한(아침에는 취침 불가, 저녁에는 출발 불가 등의 안내)은 **이번에 하지 않는다**. 잘못된 단계에서의 호출은 `GameManager`가 거부하고 경고 로그만 남긴다.
- 스폰: 마을에 들어오면 **중앙 광장**, 취침 후에는 **둥지 안**(지금처럼), 약탈에서 돌아오면 **다리 위**. 다리는 W3-3에서 생기므로 지금은 다리 지점을 광장 근처에 임시로 둔다. 다리에는 나중에 약탈지 이정표가 놓인다(이번에는 이정표를 옮기지 않는다).
- 날짜는 `GameManager.OnDayChanged` → `SettlementShop.SetDay`로 연결하고 `TownDayLoop_TEMP`를 지운다.
- 상점 판매가 60%는 데이터로만 맞춘다(`GetSellPrice` 코드 변경 없음).
- `GameManager.startPhase` 기본값(`NightRaid`)은 **바꾸지 않는다**(보류. 재웅 W3-10 이후 결정).

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/` (신규 파일, `NestRoom/`·`Signpost/`·`DebugTools/`·`Shop/Editor/`의 병현 파일 수정, `NestRoom/TownDayLoop_TEMP.cs` 삭제).
- 프리팹: 수정하지 않는다(`Resources/Services.prefab` 포함).
- 씬: `Assets/_Project/Scenes/03_Settlement.unity` — 아래 "해야 할 것"에 적은 오브젝트(`TownDayLoop_TEMP` 삭제, 새 연결 오브젝트·스폰 지점 추가, `ShopLogic`의 카탈로그, `DebugPanel_TEMP`)만 바꾼다. `PlayerInventory_TEMP`와 `InventoryPanel`은 그대로 둔다. 그 밖의 기존 오브젝트는 수정·삭제하지 않는다.
- **수정 금지:** `Scripts/Core/`(`GameManager`, `SceneLoader`, `DayPhase`, `IInventory` 포함 — 이번 단계는 API를 쓰기만 한다), 총명님 영역(`Scripts/Inventory/`, `Scripts/UI/Inventory/`, `Data/Items/`, `Data/Bags/`, `Prefabs/UI/`), 재웅님 영역(`02_HouseRaid`, `Scripts/Player/`, `Scripts/Raid/`), `00_Bootstrap.unity`, `ProjectSettings`, `Packages`, `Data/Shop/`의 기존 에셋.

## 관련 API / 선행 작업
- `GameManager.Instance`(`Scripts/Core/GameManager.cs`, 읽기 전용): `CurrentDay`, `CurrentPhase`, `LastRaidResult`, `StartRaid(string)`, `RequestSleep()`, `AdvancePhase()`, 이벤트 `OnPhaseChanged`, `OnDayChanged`. 잘못된 단계 호출은 상태를 바꾸지 않고 `false`와 경고를 돌려준다.
  - 흐름: `StartRaid` → NightRaid, `02_HouseRaid` 요청 / `EndRaid` → EveningSort, `03_Settlement` 요청 / `RequestSleep` → `OnPhaseChanged(Sleep)` → `OnDayChanged(day+1)` → `OnPhaseChanged(MorningNest)`, **씬 요청 없음**(같은 마을 씬에서 이어진다).
  - `03_Settlement`를 직접 재생하면 MorningNest로 시작한다. 타이틀(`BeginFromTitle`)도 MorningNest → `03_Settlement`.
- `GameManager`는 `Services`에 있으므로 **인스펙터로 참조하지 않고** `GameManager.Instance`로 접근한다(`AGENTS.md` 6장). 씬 로드 순서 때문에 `Instance`가 `null`일 수 있는 시점(`Awake`)을 피하고, `OnEnable`/`Start`에서 구독하며 `null`이면 경고 후 건너뛴다.
- 인벤토리는 `InventoryProvider.Current`로만 접근한다.
- 병현 기존 코드: `NestSleepController.OnSleepRequested`(암전이 끝까지 진행된 뒤 발생, 직후 `NestRoomController.EnterNest()`로 둥지 안 `NestSpawn`으로 이동), `RaidSignpostController.OnRaidZoneSelected(id)`, `SettlementShop.SetDay(int)`(같은 날이면 재고를 리필하지 않는다), `TownPlayerTemp.Teleport(position, rotation)`, `TownCamera.Snap()`, `NestRoomController`의 `standHeight` 이동 방식.

## 보류 — 가방을 상시 서비스로 옮기기 (이번 단계에서 하지 않음)
- 이유: `03_Settlement`의 `InventoryPanel`(총명님 `Prefabs/UI/InventoryPanel.prefab`)은 `InventoryUI.playerInventory`를 씬의 `PlayerInventory_TEMP`로 **인스펙터 참조**하고, `InventoryUI`는 `InventoryProvider.Current`로 찾지 않는다. `PlayerInventory`를 `Services`로 옮기면 인벤토리 패널(I 키)이 빈 화면이 된다.
- 선행 조건: 총명님이 `Scripts/UI/Inventory/InventoryUI.cs`를 고쳐 `playerInventory`가 비어 있으면 `InventoryProvider.Current`(`PlayerInventory`)를 쓰게 하고, 등록이 늦으면 다시 찾게 한다(총명님에게 요청 중).
- 그 뒤 별도 단계(예: W3-2b)로 한다: `Services.prefab`에 `PlayerInventory` 추가(`startingBag = Bag_Starter`), `PlayerInventory_TEMP` 삭제와 `InventoryPanel` 오버라이드 정리, `ShopSceneSetup_TEMP`가 `PlayerInventory_TEMP`를 다시 만들지 않게 수정. 재웅 W3-5(약탈 씬 인벤토리 연결)가 이를 기다린다.
- **이번 단계의 Codex는 이 일을 하지 않는다.** `Services.prefab`, `PlayerInventory_TEMP`, `InventoryPanel`을 수정하지 않는다.

## 구현 범위

### 해야 할 것

번호는 1번 없이 2번부터 시작한다(가방 이동이 빠진 자리).

#### 2. 마을 하루 흐름 연결 — 신규 `TownDayFlow` (`Scripts/Settlement/`)
- `03_Settlement`에 오브젝트 하나(`TownDayFlow`)를 두고 같은 씬의 `NestSleepController`, `RaidSignpostController`, `SettlementShop`(`ShopLogic`)을 인스펙터로 연결한다(같은 씬 안 참조는 허용).
- `RaidSignpostController.OnRaidZoneSelected(id)` → `GameManager.Instance.StartRaid(id)`. 성공하면 `GameManager`가 `02_HouseRaid`를 요청한다. 실패(MorningNest가 아님)하면 경고 로그만 남는다(안내 UI 없음).
- `NestSleepController.OnSleepRequested` → `GameManager.Instance.RequestSleep()`. 실패(EveningSort가 아님)하면 경고 로그만 남고, 취침 연출(암전 → 둥지 기상)은 지금처럼 진행된다.
- 날짜: `GameManager.OnDayChanged(day)` → `SettlementShop.SetDay(day)`. 마을 씬이 열릴 때(`Start`, `SettlementShop` 초기화 뒤) `SetDay(GameManager.Instance.CurrentDay)`로 맞춘다. 같은 날 마을에 다시 들어와도 재고는 리필되지 않는다(`SetDay` 기존 동작).
- `TownDayLoop_TEMP.cs`와 씬의 `TownDayLoop_TEMP` 오브젝트를 지운다. `NestSleepController`, `RaidSignpostController`, `SettlementShop`의 주석 중 "통합 단계에서 SM이 연결" 문장을 실제 연결(`TownDayFlow`)로 고친다.
- 모든 구독은 `OnEnable`/`OnDisable`(또는 `OnDestroy`)에서 짝을 맞춘다. 씬 전환 뒤 이전 씬의 핸들러가 `GameManager` 이벤트에 남지 않는다.

#### 3. 마을에 들어올 때의 위치 — `TownDayFlow`
- 스폰 지점(빈 오브젝트, 바닥 높이)을 `03_Settlement`에 추가한다.
  - `PlazaSpawn`: 마을 중앙 광장. 위치는 Codex가 현재 그레이박스에서 광장 중앙을 골라 보고서에 좌표를 적는다(기존 `PlayerSpawn`이 광장이면 그 위치를 쓴다. 기존 `PlayerSpawn` 오브젝트는 지우지 않는다).
  - `BridgeSpawn`: 약탈에서 돌아왔을 때의 위치. 다리가 아직 없으므로 **광장 근처 임시 위치**에 두고 이름 그대로 둔다(W3-3에서 다리 위로 옮긴다).
  - 둥지 안 기상 위치는 기존 `NestSpawn`(바꾸지 않는다).
- 마을 씬이 열릴 때(`Start`) `GameManager.Instance.CurrentPhase`가
  - `EveningSort`(약탈에서 돌아옴) → `BridgeSpawn`
  - 그 밖(MorningNest: 타이틀 시작, 직접 재생) → `PlazaSpawn`
  - 으로 `TownPlayerTemp.Teleport` + `TownCamera.Snap()`으로 옮긴다(`NestRoomController`와 같은 `standHeight` 방식). `GameManager.Instance`가 없으면 `PlazaSpawn`.
- 취침 후 기상은 같은 씬에서 일어나므로 지금처럼 `NestSleepController` → `NestRoomController.EnterNest()`(둥지 안)를 그대로 쓴다.

#### 4. 낮·밤 마을 — 신규 `TownLighting` (`Scripts/Settlement/`)
- 단계에 따라 마을 조명을 바꾼다: `MorningNest` = 낮, `EveningSort` = 야밤. (`Sleep`은 암전 중이고 같은 프레임에 MorningNest가 되므로 따로 다루지 않는다.)
- 낮·밤 값은 인스펙터의 프리셋 두 개로 둔다: `Directional Light`의 색·세기·회전, `RenderSettings`의 환경광(ambient) 색, 카메라 배경색(스카이박스를 쓰지 않으면). 낮 프리셋은 **지금 씬의 값 그대로** 넣는다.
- 마을 씬이 열릴 때 현재 단계로 즉시 적용하고, `OnPhaseChanged`를 받아 바꾼다. 취침 때는 암전 중에 MorningNest가 되므로 화면이 밝아질 때 이미 낮이다(별도 전환 연출 없음).
- 밤 프리셋 시작값(**Kiro가 정한 값, 병현이 플레이하며 조정**): 빛 세기 0.15, 빛 색 (0.55, 0.62, 0.85), 환경광 (0.08, 0.10, 0.18), 카메라 배경 (0.03, 0.04, 0.08). 상호작용 지점과 플레이어가 화면에서 구분되는 정도인지 보고서에 스크린샷으로 남긴다.
- `03_Settlement`의 `Directional Light`와 메인 카메라만 대상으로 한다. 다른 씬은 건드리지 않는다.

#### 5. 디버그 "단계 넘기기" — `DebugPanel_TEMP`
- F1 디버그 패널에 [단계 넘기기] 버튼을 추가한다. 누르면 `GameManager.Instance.AdvancePhase()`를 부른다(MorningNest → `StartRaid("debug")` → 약탈 씬, EveningSort → 취침과 같은 처리 → MorningNest).
- 패널에 현재 `Day N / Phase` 표시를 추가하고 단계·날짜가 바뀌면 갱신한다.
- 약탈 씬(`02_HouseRaid`)에는 이 패널이 없다. 약탈 씬에서 마을로 돌아오는 확인은 `Services` 오브젝트의 `GameManager` 컨텍스트 메뉴 "Advance Phase"(W3-1에 있음) 또는 MCP의 API 호출로 한다(재웅 W3-10 전까지).
- EveningSort에서 [단계 넘기기]를 누르면 취침 연출 없이 바로 날짜가 넘어간다(디버그 전용). 둥지 이동 없이 그 자리에서 낮이 된다.

#### 6. 상점 카탈로그 연결 — `ShopLogic`
- 작업 시작 시 develop에 `Data/Shop/ShopCatalog_Main.asset`이 있으면 `03_Settlement`의 `ShopLogic`(`SettlementShop.catalog`)을 `ShopCatalog_Main`으로 바꾼다. `ShopCatalog_TEMP` 에셋은 지우지 않는다.
- 없으면 `ShopCatalog_TEMP`를 유지하고 보고서에 "미연결(총명 카탈로그 미병합)"으로 적는다. 카탈로그를 직접 만들지 않는다.

#### 7. 정리
- `GameManager`가 없을 때(이론상 없음, `Services`가 자동 생성) 마을 코드가 예외 없이 경고만 남기게 한다.
- 새·수정 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`이 없다. 씬 전환은 `GameManager` API만 부른다.

### 하지 말아야 할 것 (범위 밖)
- 단계별 상호작용 제한과 안내 문구(보류), 해가 지는 로딩 화면, 다람쥐 야행성 설정(보류)
- `GameManager`·`SceneLoader`·`DayPhase` 수정, `startPhase` 기본값 변경(보류)
- 약탈 씬(`02_HouseRaid`)의 밤 연출, 약탈 종료·마을 복귀 트리거(재웅 W3-10), 약탈 씬 인벤토리 UI(재웅 W3-5)
- 이정표를 다리로 옮기기, 다리 만들기, 마을 에셋 배치(W3-3), 창고 뭉치기(W3-4), 월세·청솔모, 마을 카메라 변경
- 가방을 `Services`로 옮기기(`Services.prefab`, `PlayerInventory_TEMP`, `InventoryPanel` 수정 — 보류), 총명님 파일 수정(`InventoryUI` 포함 — 총명님이 한다), `ShopCatalog_Main` 생성, `GetSellPrice` 변경
- `00_Bootstrap.unity`, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그와 의도한 거부 경고 제외, 보고서에 구분).
  2. **가방 회귀 없음:** 가방 이동을 미뤘으므로 가방은 `PlayerInventory_TEMP` 그대로다. `03_Settlement` 재생에서 F1 패널로 넣은 물건·도토리가 인벤토리 패널(I 키)과 상점·창고에서 이전처럼 보이고 동작한다. 약탈 씬을 다녀오면 가방이 초기화되는 것은 알려진 한계로 보고서에 확인만 적는다(결함이 아님).
  3. **이정표 출발:** MorningNest에서 이정표를 열고 구역을 골라 [출발]하면 `Raid started: zone '<id>'` 로그와 함께 `02_HouseRaid`가 열린다. EveningSort에서 [출발]하면 거부 경고만 남고 씬이 바뀌지 않는다.
  4. **취침:** EveningSort에서 침대 → [자기]하면 암전 중에 `Sleep` → `Day changed: N+1` → `Morning`이 되고, 둥지 안에서 깨어나며, 상점 Day가 N+1이고 재고가 리필된다. MorningNest에서 [자기]하면 거부 경고만 남고 날짜가 그대로다(연출은 진행).
  5. **날짜 재진입:** 약탈 후 같은 날 마을에 돌아오면 상점 Day는 그대로이고 그날 산 수량이 유지된다(리필되지 않는다).
  6. **스폰:** 직접 재생·타이틀 시작 → `PlazaSpawn`, 약탈에서 돌아옴(EveningSort) → `BridgeSpawn`, 취침 후 → `NestSpawn`. 각 경우 플레이어 좌표를 보고서에 적는다.
  7. **낮·밤:** MorningNest에서 낮 프리셋, EveningSort에서 밤 프리셋이 적용된다(빛 세기·색·환경광 값을 읽어 적는다). 취침 후 화면이 밝아질 때 낮이다. 스크린샷 두 장(낮, 밤).
  8. **디버그 버튼:** [단계 넘기기]가 MorningNest → 약탈 씬, EveningSort → 다음 날 MorningNest로 진행하고, 패널의 `Day / Phase` 표시가 바뀐다.
  9. **카탈로그:** `ShopCatalog_Main`이 있으면 상점 목록이 그 7종(장비 3, 재료 4)이다. 없으면 TEMP 유지와 그 사유를 적는다.
  10. **하루 한 바퀴:** `00_Bootstrap`에서 타이틀 → 게임 시작 → 마을(광장, 낮) → 출발 → 약탈 씬 → (Advance Phase) → 마을(다리, 밤) → 취침 → 둥지(낮, Day 2) → 출발이 끊기지 않고 이어진다. 로그를 첨부한다.
  11. **구조:** `TownDayLoop_TEMP`(파일·오브젝트)가 없다. 마을 코드가 `GameManager`를 인스펙터로 참조하지 않는다(`Instance`만). 새·수정 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`이 없다. `Scripts/Core/`, 총명·재웅 파일, `00_Bootstrap`, `02_HouseRaid`, `Services.prefab`이 변경되지 않았다(diff). `PlayerInventory_TEMP`와 `InventoryPanel`은 그대로다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement` 직접 재생과 `00_Bootstrap` 재생 두 경로로 확인한다. 이정표·침대·디버그 버튼은 가상 마우스·키보드로 실제 경로를 누른다. 약탈 씬에서 돌아오는 것만 `GameManager` "Advance Phase"(컨텍스트 메뉴 또는 MCP API 호출)로 하고, 그렇게 했다고 보고서에 적는다. 씬 변경은 의도한 것만 저장한다.
  - 밤 조명의 분위기와 가독성, 스폰 위치가 자연스러운지는 **"사람 확인 필요(미검증)"** 으로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.** push한 최종 커밋 기준으로 검증한다.

## SM 결정이 필요한 항목
- 없음. 마을 부분은 병현 결정(SM과 합의: 마을 부분은 병현이 결정).
- 보류한 가방 이동은 총명님의 `InventoryUI` 수정 뒤 별도 단계로 한다(위 "보류").

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. 스폰 지점은 빈 오브젝트, 디버그 UI는 UGUI 기본 요소.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 3주차 W3-2(전체 씬 연결, 마을 쪽) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue(W3-2) 본문과 최신 댓글
- Docs/Handoffs/week3-byeonghyeon-w3-2-scene-link.md
- Docs/Handoffs/week3-byeonghyeon-w3-1-game-manager.md, week3-dev-roadmap.md
- 읽기만: Scripts/Core/GameManager.cs, SceneLoader.cs, ServicesBootstrapper.cs

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
- 03_Settlement.unity 는 W3-3, W3-4 와 같은 파일이므로 다른 단계와 동시에 작업하지 않는다.

[보류된 것 - 하지 않는다]
- PlayerInventory 를 Services 프리팹으로 옮기는 일(Services.prefab, PlayerInventory_TEMP 삭제, InventoryPanel 오버라이드 정리)은 이번에 하지 않는다. 총명의 InventoryUI 수정이 먼저 필요하다. 그래서 약탈 씬을 다녀오면 마을 가방이 초기화되는 것은 알려진 한계다(결함으로 보고하지 않고 확인만 적는다). 그 3개는 수정하지 않는다.

[할 일] (번호는 1번이 빠진 자리라 2번부터)
2. TownDayFlow(신규, Scripts/Settlement/, 03 에 오브젝트 하나): 같은 씬의 NestSleepController, RaidSignpostController, SettlementShop(ShopLogic) 을 인스펙터로 연결. OnRaidZoneSelected(id) → GameManager.Instance.StartRaid(id). OnSleepRequested → GameManager.Instance.RequestSleep() (실패 시 경고만, 연출은 그대로). OnDayChanged(day) → SettlementShop.SetDay(day), 씬이 열릴 때 SettlementShop 초기화 뒤 SetDay(CurrentDay). GameManager 는 Instance 로만 접근(인스펙터 참조 금지), OnEnable/Start 에서 구독하고 OnDisable 에서 해제, null 이면 경고 후 건너뜀. TownDayLoop_TEMP.cs 와 씬 오브젝트 삭제. 관련 주석의 "통합 단계에서 SM이 연결" 문장을 실제 연결로 수정.
3. 스폰: 03 에 빈 오브젝트 PlazaSpawn(중앙 광장, 기존 PlayerSpawn 이 광장이면 그 위치, PlayerSpawn 은 지우지 않음)과 BridgeSpawn(다리가 없으므로 광장 근처 임시 위치) 추가. 마을 씬 Start 에서 CurrentPhase 가 EveningSort 면 BridgeSpawn, 그 밖이면 PlazaSpawn 으로 TownPlayerTemp.Teleport + TownCamera.Snap (NestRoomController 의 standHeight 방식). 취침 후 기상은 기존 NestSpawn 그대로.
4. TownLighting(신규, Scripts/Settlement/): MorningNest = 낮, EveningSort = 밤. 인스펙터 프리셋 두 개(Directional Light 색·세기·회전, RenderSettings 환경광 색, 카메라 배경색). 낮 프리셋은 현재 씬 값 그대로. 밤 시작값: 세기 0.15, 빛 색 (0.55,0.62,0.85), 환경광 (0.08,0.10,0.18), 카메라 배경 (0.03,0.04,0.08). 씬이 열릴 때 즉시 적용 + OnPhaseChanged 로 갱신. 03 의 Directional Light 와 메인 카메라만 대상.
5. DebugPanel_TEMP: [단계 넘기기] 버튼(GameManager.Instance.AdvancePhase()) 과 현재 "Day N / Phase" 표시 추가, 바뀌면 갱신.
6. ShopLogic 카탈로그: develop 에 Data/Shop/ShopCatalog_Main.asset 이 있으면 SettlementShop.catalog 를 그것으로 교체(ShopCatalog_TEMP 는 지우지 않음). 없으면 TEMP 유지하고 보고. 카탈로그를 직접 만들지 않는다.
7. 새·수정 코드에 UnityEngine.Input, SceneManager.LoadScene 금지. 씬 전환은 GameManager API 만.

[범위 밖]
- 단계별 상호작용 제한·안내 문구, 해 지는 로딩 화면, 야행성 설정
- Scripts/Core 수정(GameManager, SceneLoader, DayPhase, startPhase 기본값 포함)
- 02_HouseRaid 변경(밤 연출, 약탈 종료 트리거, 인벤토리 UI), 00_Bootstrap 변경
- 이정표 이동, 다리 제작, 마을 에셋, 창고 뭉치기, 월세·청솔모, 마을 카메라
- 가방을 Services 로 옮기기(보류), 총명 파일(InventoryUI 포함) 수정, ShopCatalog_Main 생성, GetSellPrice 변경, Data/Shop 기존 에셋 변경
- ProjectSettings, Packages, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (콘솔 / 가방 회귀 없음 / 이정표 출발과 거부 / 취침과 거부 / 같은 날 재진입 재고 유지 / 스폰 3종 좌표 / 낮·밤 값과 스크린샷 / 디버그 버튼 / 카탈로그 / Bootstrap 하루 한 바퀴 로그 / 구조와 파일 무변경)
- Unity MCP 로 03_Settlement 직접 재생과 00_Bootstrap 재생 두 경로 확인. 이정표·침대·디버그 버튼은 가상 마우스·키보드로 누른다. 약탈 씬에서 돌아오는 것만 GameManager "Advance Phase"(컨텍스트 메뉴 또는 API)로 하고 보고서에 그렇게 적는다. 밤 분위기·가독성·스폰 위치의 자연스러움은 "사람 확인 필요(미검증)". CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (push 한 최종 커밋 기준으로 검증)
- 완료 후 result-template.md 양식 보고서를 W3-2 Issue 댓글에 올림. 미검증 항목 명시.
```
