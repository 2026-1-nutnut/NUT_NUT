# 작업 지시서 (Kiro → Codex) — 총명 1주차 Step 2: 인벤토리 UI 기본 틀

## Issue 번호 / 목표
- Issue: #35
- 목표: Step 1에서 만든 `GridInventory`/`PlayerInventory` 코어 위에 인벤토리 UI 기본 틀을 만든다. 가방 그리드 UI, 볼주머니 슬롯, 도토리 표시, I 키 토글을 구현하고, `PlayerInventory`를 `InventoryProvider`에 등록/해제한다. UI는 샌드박스에서 Play로 검증한다. 슬롯 선택·hover·드래그·회전·정렬 등 Step 3 이후 기능은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: `dev/Inventory`
- 기준 커밋(base): `origin/develop` @ `09f98e1` (PR #34 병합, 재웅 Step 2 카메라 포함)
- Step 1 커밋: `0db6e8219fd14bf177fbbf1ef212d240399a9669` (이미 dev/Inventory에 존재)

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Inventory/` (기존 Step 1 파일 포함)
  - `Assets/_Project/Scripts/UI/Inventory/` (신규)
- 씬:
  - `Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity` (기존, 확인용)
- 프리팹:
  - `Assets/_Project/Prefabs/UI/InventoryPanel.prefab` (신규)
  - `Assets/_Project/Prefabs/UI/BagSlot.prefab` (신규)

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
  - `Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs`
  - `Assets/_Project/Scripts/Core/Items/ItemData.cs`
- 선행 작업(의존):
  - 총명 Step 1 (Issue #15, 커밋 `0db6e82`): `GridInventory`, `PlayerInventory`, `InventoryPlacement` — dev/Inventory에 이미 있음. develop 병합 전이므로 Step 1 코드가 없으면 작업하지 말고 보고한다.
  - SM-2 InventoryProvider (PR #26, develop 병합 완료): `InventoryProvider.Register` / `Unregister` / `OnCurrentChanged`
  - **develop 반영 후 아래 파일이 없으면 작업 시작하지 말고 Issue 댓글로 보고한다:**
    - `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
    - `Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs`
    - `Assets/_Project/Scripts/Inventory/GridInventory.cs`
    - `Assets/_Project/Scripts/Inventory/PlayerInventory.cs`

## 구현 범위

### 해야 할 것

#### 1. PlayerInventory — InventoryProvider 등록/해제 연결
- `PlayerInventory.Awake()`에서 `InventoryProvider.Register(this)` 호출.
- `PlayerInventory.OnDestroy()`에서 `InventoryProvider.Unregister(this)` 호출.
- 씬 간 유지(`DontDestroyOnLoad`)는 SM-3에서 처리한다. 이 단계에서는 추가하지 않는다.

#### 2. UI 스크립트 — `Assets/_Project/Scripts/UI/Inventory/`
- **`InventoryUI`** (`MonoBehaviour`):
  - 인스펙터 참조: `PlayerInventory playerInventory` (씬의 PlayerInventory 직접 할당. InventoryProvider.OnCurrentChanged를 통한 동적 연결은 Step 3 이후 씬 통합 때 한다).
  - `OnEnable` / `OnDisable`에서 `playerInventory.OnInventoryChanged` 구독/해제.
  - `Refresh()`: 가방 그리드, 볼주머니, 도토리 표시를 현재 인벤토리 상태로 갱신.
  - 초기화 시 `Refresh()` 호출.
- **`BagGridUI`** (`MonoBehaviour`):
  - `PlayerInventory.BagWidth`, `BagHeight`로 격자 크기를 결정한다 (하드코딩 금지).
  - `PlayerInventory.Placements`를 순회해 각 슬롯 이미지를 점유 여부에 따라 색상 구분.
  - 점유된 칸은 `ItemData.name`을 슬롯에 텍스트로 표시(1차 구현, 아이콘은 Step 3 이후).
  - 슬롯 프리팹(`BagSlot.prefab`)을 그리드에 동적 생성. 씬 로드마다 재생성한다.
- **`PouchSlotUI`** (`MonoBehaviour`):
  - `PlayerInventory.GetPouch()`가 null이면 빈 슬롯 표시, 아이템이 있으면 `ItemData.name` 텍스트 표시.
- **`AcornDisplayUI`** (`MonoBehaviour`):
  - `PlayerInventory.Acorns` 값을 텍스트로 표시. 포맷: `"🌰 {0}"`
- **`InventoryToggle`** (`MonoBehaviour`):
  - 새 Input System(`InputSystem_Actions.inputactions`)의 기존 액션을 사용한다. 별도 InputAction 파일 추가 금지. 적합한 기존 액션이 없으면 **SM과 합의 후** 추가하며 이 단계에서는 하드코딩 대신 코드에 TODO 주석을 남긴다.
  - 실용적 대안: `Keyboard.current.iKey.wasPressedThisFrame`으로 임시 구현하고 TODO 표시. 새 Input System API를 쓰므로 `UnityEngine.Input` 사용 금지.
  - I 키를 누르면 `InventoryPanel` GameObject를 토글(`SetActive`).
  - 게임 시작 시 인벤토리 패널은 비활성 상태로 시작한다.

#### 3. 프리팹
- **`InventoryPanel.prefab`** (`Assets/_Project/Prefabs/UI/`):
  - Canvas 하위에 배치(씬의 World Space 또는 Screen Space Overlay — 1차 구현은 Screen Space Overlay).
  - BagGridUI, PouchSlotUI, AcornDisplayUI, InventoryToggle 컴포넌트를 갖는다.
  - 1차 구현은 Unity UI 기본 요소(Panel, Text, Image)로 만든다. 임시 UI 요소 이름에 `TEMP` 표시.
- **`BagSlot.prefab`** (`Assets/_Project/Prefabs/UI/`):
  - Image(배경) + Text(아이템 이름) 구조.

#### 4. Sandbox 씬 배치
- `Sandbox_Inventory.unity`에 `InventoryPanel` 프리팹 인스턴스를 배치하고 `InventoryUI.playerInventory`에 씬의 `PlayerInventory`를 연결한다.
- 기존 Step 1 오브젝트(PlayerInventory 3개, InventoryDebugHarness_TEMP)는 그대로 유지한다.
- 씬에 EventSystem이 없으면 공용 프리팹 `Prefabs/Common/EventSystem`을 추가한다.

### 하지 말아야 할 것 (범위 밖)
- 슬롯 선택, 클릭, hover 세부정보, 드래그, 아이템 회전, 정렬 (Step 3+)
- 아이템 아이콘 표시 (Step 3+)
- 저장/불러오기, 씬 간 지속(DontDestroyOnLoad)
- `InventoryProvider.OnCurrentChanged` 기반의 동적 인벤토리 교체 (씬 통합 후)
- `Assets/_Project/Scripts/Core/` 수정 (IInventory, InventoryProvider 시그니처 변경 포함)
- 다른 담당 폴더/씬(`02_HouseRaid`, `03_Settlement`, Scripts/Player, Scripts/Settlement 등) 수정
- `Assets/InputSystem_Actions.inputactions`, `ProjectSettings`, `Packages/manifest.json` 변경
- 문서 파일 커밋 (Kiro 담당)

## 완료 기준 / 검증 방법
- 완료 기준:
  1. `Sandbox_Inventory.unity`에서 Play 시 InventoryPanel이 비활성 상태로 시작한다.
  2. I 키를 누르면 InventoryPanel이 표시되고 다시 누르면 숨겨진다.
  3. 가방 그리드가 `PlayerInventory.BagWidth × BagHeight` 크기로 렌더링된다.
  4. `InventoryDebugHarness_TEMP`로 아이템 추가 후 그리드 슬롯에 반영된다(Refresh 호출 또는 이벤트 연동 확인).
  5. 볼주머니 슬롯이 비어있을 때 빈 표시, 아이템 추가 후 이름 표시.
  6. 도토리 UI가 `Acorns` 값을 올바르게 표시한다.
  7. `InventoryProvider.Current`가 Play 시작 시 PlayerInventory 인스턴스와 같다.
  8. `PlayerInventory.OnDestroy` 시 `InventoryProvider.Current`가 null이 된다(에디터에서 Stop 후 확인).
  9. 콘솔에 오류·경고가 없다(외부 패키지 Unity 검색 인덱스 예외 등 Step 1에서 이미 관찰된 Unity 환경 이슈 제외).

- 검증 방법:
  - `Sandbox_Inventory.unity`에서 에디터 Play. CLI 컴파일만으로 동작 검증 보고 금지.
  - 완료 기준 1~9를 각각 확인하고 결과 로그 또는 스크린샷을 보고서에 첨부한다.
  - `InventoryProvider.Current` 확인은 MCP `execute_code` 또는 콘솔 로그로 검증한다.

## SM 결정이 필요한 항목
- 토글 키 InputAction 바인딩: `InputSystem_Actions.inputactions`에 "Inventory" 액션을 추가해야 하는 경우 SM 합의 필요. 합의 전에는 `Keyboard.current.iKey.wasPressedThisFrame` 임시 구현 + TODO 주석으로 진행한다.
- UI 레이아웃 세부 디자인은 Step 3 이후 결정 예정. 1차 구현은 기능 확인에 집중한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 UI 요소(Panel, Text, Image, 기본 Sprite)로 만든다.
- 임시 UI 오브젝트 이름에 TEMP 표시 (예: `AcornDisplay_TEMP_Text`).
- 외형(비주얼) 오브젝트를 로직 GameObject의 자식으로 분리해 나중에 교체 가능하게 한다.
- 아이템 아이콘은 Step 3 이후에 추가하므로 이 단계에서는 텍스트만 사용한다.
- 실제 UI 아트(스프라이트, 폰트 등) 추가는 별도 작업으로 분리한다.

## Step 1 PR 관계 및 Step 2 시작 전제
- Step 1(`dev/Inventory` @ `0db6e82`)은 **develop에 미병합** 상태다. Step 2 PR도 develop 대상으로 만들되, SM이 Step 1 PR을 먼저 검토·병합한 뒤 Step 2 PR을 병합하는 순서로 진행한다.
- Codex는 `dev/Inventory`에서 Step 1 코드 위에 바로 이어서 작업한다. 별도 브랜치 분기 없이 `dev/Inventory` 계속 사용.
- develop 최신을 `dev/Inventory`에 merge한 뒤 Step 1 파일이 있는지 확인하고 시작한다. 없으면 Issue 댓글로 보고한다.
- Step 2 PR은 develop 대상으로 만든다. SM이 Step 1 PR → Step 2 PR 순서로 병합한다.

---

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 총명 1주차 Step 2(인벤토리 UI 기본 틀) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #35 본문과 최신 댓글
- Docs/Handoffs/week1-chongmyeong-step2-inventory-ui.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- 병합 후 아래 파일이 있는지 확인. 하나라도 없으면 작업하지 말고 Issue #35 댓글로 보고한다:
  - Assets/_Project/Scripts/Core/Inventory/IInventory.cs
  - Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs
  - Assets/_Project/Scripts/Inventory/GridInventory.cs
  - Assets/_Project/Scripts/Inventory/PlayerInventory.cs

[할 일]

1. PlayerInventory.cs 수정 — InventoryProvider 등록/해제 추가:
   - Awake(): InventoryProvider.Register(this) 추가
   - OnDestroy() 신규: InventoryProvider.Unregister(this)
   - DontDestroyOnLoad는 추가하지 않는다 (SM-3 담당)

2. Assets/_Project/Scripts/UI/Inventory/ 에 신규 스크립트 작성:
   - InventoryUI: playerInventory 인스펙터 참조, OnInventoryChanged 구독/해제, Refresh() 구현
   - BagGridUI: BagWidth×BagHeight 격자, Placements 순회해 점유 칸 색상+이름 표시, BagSlot.prefab 동적 생성
   - PouchSlotUI: GetPouch() null 여부로 빈/이름 표시
   - AcornDisplayUI: Acorns 값 "🌰 {0}" 포맷 텍스트
   - InventoryToggle: I 키 누를 때 InventoryPanel SetActive 토글.
     입력은 Keyboard.current.iKey.wasPressedThisFrame 사용(새 Input System).
     UnityEngine.Input 사용 금지. 기존 InputAction과 연결할 기회가 생기면 TODO 주석 남김.
     게임 시작 시 패널 비활성.

3. 프리팹 생성:
   - Assets/_Project/Prefabs/UI/InventoryPanel.prefab:
     Canvas(Screen Space Overlay) 하위, InventoryUI + BagGridUI + PouchSlotUI + AcornDisplayUI + InventoryToggle 컴포넌트
   - Assets/_Project/Prefabs/UI/BagSlot.prefab:
     Image(배경) + Text(아이템 이름) 구조

4. Sandbox_Inventory.unity 배치:
   - InventoryPanel 프리팹 인스턴스 추가
   - InventoryUI.playerInventory에 씬의 PlayerInventory 연결
   - EventSystem 없으면 Prefabs/Common/EventSystem 공용 프리팹 추가
   - 기존 Step 1 오브젝트(PlayerInventory 3개, InventoryDebugHarness_TEMP) 유지

[범위 밖]
- 슬롯 선택/클릭/hover/드래그/회전/정렬/아이콘 (Step 3+)
- 저장/불러오기, DontDestroyOnLoad (SM-3)
- InventoryProvider.OnCurrentChanged 기반 동적 교체 (씬 통합 후)
- Core 수정 금지 (IInventory, InventoryProvider 시그니처 변경 포함)
- 다른 담당 폴더/씬(Player, Settlement, 02_HouseRaid, 03_Settlement) 수정 금지
- InputSystem_Actions.inputactions, ProjectSettings, Packages 변경 금지
- 문서 파일 커밋 금지 (Kiro 담당)

[완료 기준 / 검증]
- Sandbox_Inventory.unity에서 에디터 Play로 아래 항목 모두 확인:
  1. Play 시작 시 InventoryPanel 비활성
  2. I 키 누르면 토글(표시/숨김)
  3. 가방 그리드가 BagWidth×BagHeight 크기로 렌더링됨
  4. InventoryDebugHarness_TEMP로 아이템 추가 후 그리드 반영 확인
  5. 볼주머니: 비어있을 때 빈 표시, 아이템 설정 후 이름 표시
  6. 도토리 UI가 Acorns 값을 올바르게 표시
  7. InventoryProvider.Current == PlayerInventory 인스턴스 (Play 중)
  8. Play Stop 후 InventoryProvider.Current == null
  9. 콘솔 오류·경고 없음 (Unity 환경 외부 이슈 제외)
- CLI 컴파일만으로 동작 검증 보고 금지. 실제 에디터 Play 결과를 로그/스크린샷으로 첨부.

[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #35 댓글에 올림. 미검증 항목 명시.
- 외부에서 연결해야 할 참조(씬 통합 시 InventoryProvider 동적 교체 등)도 보고서에 기록.
- PR은 develop 대상으로 생성. Step 1 PR 먼저 병합 후 이 PR 병합 순서임을 PR 설명에 명시.
```
