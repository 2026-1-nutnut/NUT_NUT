# 작업 지시서 (Kiro → Codex) — 병현 3주차 W3-5: 전체 씬 연결 (가방 Services 이전, 약탈구역 이동, 디버그 약탈 완료)

## Issue 번호 / 목표
- Issue: #124
- 목표: 마을(`03_Settlement`)과 약탈(`02_HouseRaid`)이 **하나의 가방을 공유**하게 하고, 마을 이정표에서 약탈지를 선택하면 **진짜 약탈 씬으로 넘어가 플레이**할 수 있게 하며, 약탈이 끝나면 마을로 돌아온다. 약탈 종료 지점(탈출 지점)은 아직 없으므로 **디버그 약탈 완료** 버튼으로 돌아오는 경로를 확인한다.
  - 지금 상태: 마을에는 `PlayerInventory_TEMP`, 약탈에는 `Inventory_TEMP`와 `InventoryCanvas_TEMP`가 따로 있어서 약탈을 다녀오면 마을 가방이 초기화된다. `Services.prefab`에는 `GameManager`, `SceneLoader`만 있다.
  - 이정표 출발은 이미 `TownDayFlow` → `GameManager.StartRaid(zoneId)` → `SceneLoader`로 `02_HouseRaid`를 로드한다(W3-2, 병합됨). 이 단계는 그 위에서 가방과 약탈 씬 쪽 연결을 마무리한다.
- 선행: **총명 Issue #111**(`InventoryUI`가 `InventoryProvider.Current`로 가방 찾기). 총명 PR이 `develop`에 병합된 뒤에 시작한다(병현이 확인 후 시작). 그 전에는 `InventoryUI`가 씬의 `PlayerInventory`를 직접 참조해 TEMP 가방을 지울 수 없다. 재웅 PR #120(`02_HouseRaid`에 `Sandbox_Player` 구성 복제)은 병합됨.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/` 아래(신규 디버그 스크립트 포함), `Assets/_Project/Resources/Services.prefab`.
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`(`PlayerInventory_TEMP` 제거, 필요한 참조 정리), `Assets/_Project/Scenes/02_HouseRaid.unity`(**최소 범위만**: `Inventory_TEMP`·`InventoryCanvas_TEMP`를 공유 가방으로 바꾸는 정리, 디버그 오브젝트 추가. 그 밖의 약탈 씬 오브젝트(NPC, 아이템, AI, 레이아웃)는 수정·삭제하지 않는다).
- **수정 금지:** 총명 영역(`Scripts/Inventory/`, `Scripts/UI/Inventory/`, `Data/Items/`, `Data/Bags/`, `Prefabs/UI/`)의 코드와 데이터, 재웅 영역(`Scripts/Player/`, `Scripts/Raid/`, `Prefabs/Characters/`, `Prefabs/Items/`), `Scripts/Core/`의 API(`GameManager`, `SceneLoader`, `DayPhase`, `IInventory`, `InventoryProvider`).
  - `Services.prefab`에는 **컴포넌트를 추가하는 것만** 한다(기존 `GameManager`, `SceneLoader` 값은 바꾸지 않는다).

## 관련 API / 선행 작업
- `GameManager.Instance`: `StartRaid(zoneId)`, `EndRaid(RaidEndReason)`, `CurrentPhase`, 이벤트 `OnRaidStarted`, `OnRaidEnded`. `EndRaid`는 `NightRaid` 단계에서만 성공하고 `EveningSort`로 바꾼 뒤 마을 씬 전환을 요청한다. 씬 전환은 `SceneLoader`만 한다(`SceneManager.LoadScene` 직접 호출 금지).
- `InventoryProvider.Current`(`IInventory`): `PlayerInventory`가 `OnEnable`에서 `Register`하고 `OnDisable`에서 `Unregister`한다. 가방은 이 경로로만 접근한다. `PlayerInventory`·`GridInventory`·`BagData`를 새 코드에서 직접 참조하지 않는다(단, `Services.prefab`에 `PlayerInventory` 컴포넌트를 올리는 것은 예외).
- `ServicesBootstrapper`가 게임 시작 시 `Resources/Services`를 만들고 `DontDestroyOnLoad`로 유지한다. 어느 씬에서 Play해도 자동 생성된다. 규칙: `AGENTS.md` 6장.
- 기존 디버그: `DebugPanel_TEMP`(마을 F1, 단계 넘기기는 `StartRaid("debug")` 후 곧바로 `EndRaid(Extracted)`).

## 구현 범위

### 해야 할 것

#### 1. 가방을 상시 서비스로 — `Services.prefab`, 두 씬
- `Resources/Services.prefab`에 `PlayerInventory` 컴포넌트를 추가한다. 시작 가방, 시작 도토리·아이템 같은 직렬화 값은 지금 `03_Settlement`의 `PlayerInventory_TEMP` 값을 그대로 옮긴다(값을 바꾸지 않는다. 옮긴 값을 보고서에 적는다).
- `03_Settlement`의 `PlayerInventory_TEMP`와 `02_HouseRaid`의 `Inventory_TEMP`를 **삭제**한다. 두 씬에는 `PlayerInventory`가 하나도 남지 않는다(`Services`에 있는 것 하나만).
- 두 씬이 가방을 직접 참조하던 곳(상점 `ShopLogic`, `NestUpgradeService`, 창고 `StorageController`, 약탈 씬의 줍기·인벤토리 UI 등)을 확인하고, 씬 오브젝트 참조가 끊긴 곳은 `InventoryProvider.Current`로 얻게 한다. 병현 폴더 코드는 이미 `InventoryProvider.Current`를 쓰는지 확인하고 보고한다. 총명 `InventoryUI`는 #111 병합본이 `InventoryProvider.Current`를 쓰는지 확인하고, 아직 직접 참조라면 **수정하지 말고** 보고서에 적는다.
- `Services` 프리팹이 중복 생성되지 않는다(어느 씬에서 Play해도, 씬을 오가도 `PlayerInventory`는 하나).

#### 2. 약탈 씬 UI 정리 — `02_HouseRaid`
- `InventoryCanvas_TEMP`(임시 인벤토리 캔버스)를 공유 가방으로 동작하게 한다. 총명 `InventoryUI`를 쓰는 구성이라면 그 프리팹(`Prefabs/UI/InventoryPanel`)을 마을과 같은 방식으로 쓴다. 새 UI를 만들지 않는다.
- 약탈 씬 자체 카메라·`AudioListener`·`EventSystem`이 하나씩만 있다(`AGENTS.md` 6장). 마을 씬 오브젝트를 참조하지 않는다.

#### 3. 이정표 출발 → 약탈 씬 — 확인과 보완
- 마을 이정표에서 지역을 고르고 [출발]을 누르면 `02_HouseRaid`가 로드되고 플레이어(재웅 `Sandbox_Player` 구성)가 정상 스폰된다. 카메라, 이동, 줍기, 인벤토리 열기가 동작한다. 약탈 씬에서 줍은 아이템이 가방에 들어간다.
- 이정표 지역 데이터(`RaidSignpostController`의 `zones`)가 **실제 약탈 씬을 가리키는지** 확인한다. 임시 값(예: `debug` 지역)이면 보고서에 적고 병현에게 결정을 묻는다(값을 임의로 정하지 않는다).
- 출발 때 마을의 `TownInputLock`이 풀리고, 마을 상시 오브젝트가 약탈 씬에 남지 않는다.

#### 4. 디버그 약탈 완료 — 신규 `RaidExitDebug_TEMP` (`Scripts/Settlement/DebugTools/`)
- 약탈 씬에서 **약탈 완료(탈출)** 를 누르면 `GameManager.Instance.EndRaid(RaidEndReason.Extracted)`를 호출하는 임시 디버그 입력을 만든다. 화면 한쪽의 작은 버튼 하나와 `F2` 키(Input System만 사용, `UnityEngine.Input` 금지)로 한다. 이름에 `TEMP`를 붙이고 `02_HouseRaid`에 오브젝트 하나로 둔다.
- `GameManager.Instance`가 없거나 `EndRaid`가 `false`(약탈 단계가 아님)이면 콘솔에 경고만 남기고 아무 일도 없다. 버튼은 개발 중에만 쓰는 임시 코드임을 파일 맨 위 주석에 적는다(탈출 지점은 재웅 W3-10에서 만든다).
- 이 단계에서 `GameManager` 코드는 고치지 않는다.

#### 5. 마을 복귀 — 확인과 보완
- `EndRaid(Extracted)` 후 `03_Settlement`가 로드되고 단계는 `EveningSort`(밤 마을, 이미 구현된 `TownDayFlow`, `TownLighting` 동작)다. 약탈 씬에서 줍은 아이템과 도토리가 **마을 가방(인벤토리 화면)에 그대로** 있다.
- 마을로 돌아온 뒤 상점·개조·창고가 그 가방 내용을 읽는다(예: 창고 화면 아래 가방 표시에 약탈 아이템이 보인다).
- 마을 → 약탈 → 마을을 **두 번 이상 반복해도** 가방이 중복·초기화되지 않고 콘솔에 오류가 없다.

### 하지 말아야 할 것 (범위 밖)
- 약탈 씬의 탈출 지점, 발각, 가방 압수, 기절(재웅 W3-9, W3-10)
- 가방 저장·불러오기, 가방 용량·시세·뭉치기 규칙 변경, 총명 코드·UI·프리팹·데이터 변경
- 마을 구조물 배치, 다리·`BridgeSpawn` 이동, 이정표 이동(W3-6), 밤 조명 변경
- 약탈 씬의 NPC·AI·아이템 배치·레이아웃 변경, 재웅 코드 변경
- `GameManager`, `SceneLoader`, `DayPhase`, `IInventory`, `InventoryProvider` 변경, `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (Unity에서 확인):
  1. 컴파일되고 `03_Settlement`, `02_HouseRaid` 각각 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **가방 단일화:** 두 씬 어디에도 `PlayerInventory_TEMP`, `Inventory_TEMP`가 없고, Play 중 `PlayerInventory` 컴포넌트가 `Services` 아래 하나뿐이다(씬을 오간 뒤에도).
  3. **마을에서 시작:** `03_Settlement`을 Play해 F1 디버그 패널로 아이템·도토리를 가방에 넣을 수 있고, 인벤토리 화면(I 키 등 기존 입력)에 보인다. 시작 가방 값이 이전(`PlayerInventory_TEMP`)과 같다.
  4. **이정표 → 약탈:** 이정표에서 지역을 고르고 [출발]하면 `02_HouseRaid`가 로드된다. 플레이어 스폰, 카메라, 이동, 인벤토리 열기가 동작하고, 마을에서 넣어 둔 아이템이 약탈 씬 인벤토리에 **그대로** 보인다.
  5. **약탈 씬 줍기:** 약탈 씬에서 아이템을 줍으면 가방에 들어간다(줍는 방식은 재웅·총명 구현 그대로).
  6. **디버그 약탈 완료:** 약탈 씬에서 버튼 또는 `F2`로 약탈 완료를 하면 `03_Settlement`로 돌아오고 단계가 `EveningSort`다. 약탈 단계가 아닐 때 누르면 경고만 나고 변화가 없다.
  7. **복귀 후 가방 유지:** 약탈 씬에서 줍은 아이템·도토리가 마을 가방에 있다. 창고 화면 아래 가방 표시와 상점·개조 화면이 그 내용을 읽는다.
  8. **반복:** 마을 → 약탈 → 마을을 2회 이상 반복해도 가방이 중복·초기화되지 않고 오류가 없다. `Services`가 하나만 존재한다.
  9. **구조:** 새·수정 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager` 내부 변경, `PlayerInventory`·`GridInventory`·`BagData` 직접 참조(`Services.prefab` 컴포넌트 제외)가 없다. 총명·재웅 파일, `Scripts/Core/`, 두 씬의 범위 밖 오브젝트가 변경되지 않았다(diff와 씬 블록 비교로 확인).
- 검증 방법:
  - Unity MCP 또는 에디터에서 두 씬을 Play하고, F1 디버그 패널로 물건을 넣은 뒤 이정표 → 약탈 → 디버그 약탈 완료 → 마을을 실제 입력 경로로 반복한다. 가방 내용(아이템 id와 개수, 도토리)은 읽은 값 그대로 보고서에 표로 적는다.
  - **스크린샷은 찍지 않는다(사용자 지시).** 값과 로그로 보고하고 "스크린샷 생략(사용자 지시)"라고 적는다. 화면 모양이 눈으로만 확인되는 항목은 **"사람 확인 필요(미검증)"** 으로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음(`Services.prefab`, `02_HouseRaid` 수정은 SM과 합의 완료로 본다). 이정표 지역 데이터가 임시 값이면 병현이 정한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 없음. 디버그 버튼은 UGUI 기본 요소로 코드에서 만든다(이름에 TEMP).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 3주차 W3-5(전체 씬 연결: 가방 Services 이전, 약탈구역 이동, 디버그 약탈 완료) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue(W3-5) 본문과 최신 댓글
- Docs/Handoffs/week3-byeonghyeon-w3-5-scene-link-inventory.md
- 참고(읽기만): Scripts/Core/GameManager.cs, SceneLoader.cs, ServicesBootstrapper.cs, Core/Inventory/InventoryProvider.cs, Scripts/Inventory/PlayerInventory.cs, Scripts/Settlement/TownDayFlow.cs, Settlement/DebugTools/DebugPanel_TEMP.cs

[선행 확인 - 시작 전]
- 총명 Issue #111(InventoryUI가 InventoryProvider.Current로 가방 찾기) 작업이 develop에 병합됐는지 확인한다. 병합 전이면 시작하지 말고 병현에게 알려라.

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- 커밋하지 않을 로컬 변경: Packages/*, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json, Assets/_Recovery/, Assets/LowPolyInteriors/ 아래 FBX .meta 전체, SoundTestButton_TEMP.tss.meta. git add 는 파일을 하나씩 지정한다(add . / commit -a 금지).
- 03_Settlement.unity 와 02_HouseRaid.unity 는 이 작업에서 최소 범위만 수정한다.

[할 일]
1. 가방 Services 이전: Resources/Services.prefab 에 PlayerInventory 컴포넌트 추가(기존 GameManager·SceneLoader 값은 건드리지 않는다). 시작 가방·도토리·아이템 직렬화 값은 03_Settlement 의 PlayerInventory_TEMP 값을 그대로 옮기고 보고서에 적는다. 03_Settlement 의 PlayerInventory_TEMP 와 02_HouseRaid 의 Inventory_TEMP 를 삭제한다. 가방을 씬 참조로 쓰던 곳은 InventoryProvider.Current 로 얻게 한다. 총명 InventoryUI 가 아직 직접 참조라면 수정하지 말고 보고한다. Services 중복 생성이 없어야 한다.
2. 약탈 씬 UI: 02_HouseRaid 의 InventoryCanvas_TEMP 가 공유 가방으로 동작하게 한다(총명 InventoryUI 프리팹을 마을과 같은 방식으로 사용, 새 UI 금지). 약탈 씬 자체 카메라·AudioListener·EventSystem 은 하나씩만 있고 마을 씬 오브젝트를 참조하지 않는다.
3. 이정표 출발 → 02_HouseRaid 로드, 플레이어 스폰·카메라·이동·줍기·인벤토리 열기 확인. RaidSignpostController 의 zones 가 실제 약탈 씬을 가리키는지 확인하고, 임시 값이면 값을 정하지 말고 보고한다.
4. 디버그 약탈 완료: Scripts/Settlement/DebugTools/RaidExitDebug_TEMP.cs 를 만들어 02_HouseRaid 에 오브젝트 하나로 둔다. 화면 한쪽 작은 버튼과 F2 키(Input System 만 사용)로 GameManager.Instance.EndRaid(RaidEndReason.Extracted) 를 호출한다. Instance 가 없거나 EndRaid 가 false 면 경고 로그만 남긴다. 파일 맨 위에 개발용 임시 코드임(탈출 지점은 재웅 W3-10)을 적는다. GameManager 는 고치지 않는다.
5. 마을 복귀: EndRaid(Extracted) 후 03_Settlement 로드, 단계 EveningSort. 약탈 씬에서 줍은 아이템·도토리가 마을 가방에 그대로 있고 상점·개조·창고가 그 내용을 읽는다. 마을 → 약탈 → 마을을 2회 이상 반복해도 가방 중복·초기화·오류가 없다.

[범위 밖]
- 탈출 지점·발각·압수·기절(재웅 W3-9, W3-10), 가방 저장·불러오기, 가방 규칙 변경, 총명·재웅 코드·UI·프리팹·데이터 변경
- 마을 구조물 배치, 다리·BridgeSpawn, 이정표 이동, 밤 조명 변경, 약탈 씬 NPC·AI·아이템·레이아웃 변경
- GameManager·SceneLoader·DayPhase·IInventory·InventoryProvider 변경, ProjectSettings·Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (컴파일·콘솔 / 가방 단일화(PlayerInventory 가 Services 아래 하나) / 마을에서 아이템 추가 / 이정표→약탈 시 아이템 유지 / 약탈 씬 줍기 / 디버그 약탈 완료와 F2 / 복귀 후 가방 유지 / 2회 이상 반복 / 구조·파일 무변경)
- Unity MCP 로 두 씬을 Play 하고 F1 디버그 패널로 물건을 넣어 실제 입력 경로로 이정표→약탈→디버그 약탈 완료→마을을 반복한다. 가방 내용(id·개수·도토리)은 읽은 값 그대로 보고서에 표로 적는다.
- 스크린샷은 찍지 않는다(사용자 지시). 값과 로그로 보고하고 "스크린샷 생략(사용자 지시)"라고 적는다. 눈으로만 아는 항목은 "사람 확인 필요(미검증)"으로 적는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (push 한 최종 커밋 기준으로 검증)
- 완료 후 result-template.md 양식 보고서를 W3-5 Issue 댓글에 올림. 지시서와 달라진 점과 미검증 항목을 명시한다.
```
