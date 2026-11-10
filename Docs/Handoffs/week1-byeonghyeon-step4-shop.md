# 작업 지시서 (Kiro → Codex) — 병현 1주차 Step 4: 상점 (독립 시스템, 두더지 대사, 판매·구매·재고)

## Issue 번호 / 목표
- Issue: #59
- 목표: 마을에서 **상점이 실제로 돌아가는지** 확인할 수 있는 독립 시스템을 만든다.
  - 마을에서 상점 지점과 E로 상호작용하거나, 디버그로 P 키를 누르면 상점 화면이 열린다.
  - 상점 화면 왼쪽에 두더지(임시 상자)가 있고, 모든 안내를 두더지 대사로 전한다.
  - [매입] 카테고리에서 가방과 볼주머니의 아이템을 하나씩 골라 판다. [구입] 카테고리에서 약탈 아이템과 둥지 강화물품을 산다.
  - 가격은 Step 2의 계산(`SettlementShop`)을 쓴다.
- 총명님의 인벤토리 UI와는 연결하지 않는다. 상점 화면은 자체 간이 UI이며, 나중에 덮어쓰거나 지우고 교체할 수 있게 **로직과 표시를 분리**한다.
- 전체 단계표와 확정된 설계 결정: `Docs/Handoffs/week1-dev-roadmap.md` ("병현 마을·상점 설계 결정")

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: `dev/Nest`
- 기준 커밋(base): `origin/develop` (시작 시 최신 반영)
- **시작 조건:** Step 3(Issue #53)의 03 씬 배치가 `dev/Nest`에 커밋되어 있어야 한다. 확인 방법: `03_Settlement.unity`에 `TownPlayer_TEMP`, `TownPromptHud_TEMP`가 있고 `InteractPoint_Shop`에 `TownInteractable`이 붙어 있다. **없으면 작업하지 말고 Issue #59에 보고한다.**

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/Shop/` (신규)
  - `Assets/_Project/Scripts/Settlement/SettlementShop.cs` (Step 2 파일. Day를 `ShopState`와 동기화하는 변경만 허용)
- 데이터: `Assets/_Project/Data/Shop/` (TEMP 아이템, 대사 세트, 카탈로그 갱신)
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가하는 것: `ShopController`, `ShopCanvas_TEMP`(상점 화면 포함), `InventoryCanvas`(총명님의 `InventoryPanel` 프리팹 **인스턴스**), `EventSystem`(공용 프리팹 인스턴스), `PlayerInventory_TEMP`, `ShopDebugGrant_TEMP`
  - 옮기는 것: `Shop_TEMP`, `Nest_TEMP` 인스턴스와 `InteractPoint_Shop`, `InteractPoint_Nest` (아래 "건물 배치")
  - 그 외 기존 오브젝트는 수정·삭제하지 않는다.
- 프리팹: 새로 만들지 않는다. 상점 화면은 씬 오브젝트로 만든다.

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지): `Core/Inventory/IInventory.cs`, `Core/Inventory/InventoryProvider.cs`, `Core/Items/ItemData.cs`, `Core/Items/ItemCategory.cs`
- 다른 담당 자산(읽기만, 프리팹은 **인스턴스 배치만** 허용하고 프리팹 자체와 스크립트는 수정 금지):
  - `Prefabs/UI/InventoryPanel.prefab` (총명). 이 프리팹에는 Canvas가 없으므로 씬의 Canvas 아래에 배치한다. 배치와 연결 방식은 `Scenes/Sandbox/Sandbox_Inventory.unity`를 참고한다.
  - `Prefabs/Common/EventSystem.prefab` (SM)
  - `Scripts/Inventory/PlayerInventory.cs` (총명). 씬에 임시로 올려서 쓴다.
- 선행 작업(의존): Step 2(`SettlementShop`, `ScrapPricing`, `ShopCatalog`, 병합 완료), Step 3(`TownInputLock`, `TownInteractable`, 씬 배치), 총명 Step 1·2(병합 완료)
- 규칙: `AGENTS.md` 6장. 인벤토리는 `InventoryProvider.Current`(`IInventory`)로만 접근한다. 씬 전환을 하지 않는다.

## 구현 범위

### 해야 할 것

#### 1. 로직과 표시를 분리한 구조 — `Scripts/Settlement/Shop/` (전역 네임스페이스)
- **표시 계층(교체 대상):** `ShopView_TEMP`만 `UnityEngine.UI`를 쓴다. 나머지 로직 클래스는 `UnityEngine.UI`에 의존하지 않는다.
  - `IShopView`: 로직이 표시를 부르는 인터페이스. 예: `ShowRows(rows)`, `ShowAcorns(int)`, `ShowDay(int, PriceTrend?)`, `ShowDialogue(string)`, `ShowToast(string)`, `SetOpen(bool)`, `SetActiveCategory(...)`와 선택 상태 표시. 이벤트: 카테고리·하위 탭 변경, 행 선택, [판매]/[구매] 클릭, 구입 행의 아이템 이미지 클릭, Day -/+ 클릭, 닫기.
  - `ShopView_TEMP : MonoBehaviour, IShopView`: 간이 uGUI 구현. 이것을 지우고 다른 구현을 끼워도 로직이 컴파일되고 동작해야 한다.
- **로직 계층:**
  - `ShopController : MonoBehaviour`: 열기/닫기, 탭 상태, 목록 만들기, 거래 호출, 대사 선택, 뷰 갱신을 맡는다. `SettlementShop`, `ShopDialogueSet`, `IShopView`(인스펙터 참조는 `ShopView_TEMP`를 받되 인터페이스로 쓴다), `TownInteractable`(상점 지점)을 인스펙터로 받는다.
  - `ShopTransactions`: 판매·구매를 처리하고 결과(`ShopOutcome`)를 돌려주는 순수 C#. `UnityEngine.UI`와 `MonoBehaviour`를 쓰지 않는다.
  - `ShopState`: 정적 상태. Day와 오늘 구매 수량을 보관한다.
  - `ShopDialogueSet`: `ScriptableObject`. 대사 데이터.
  - `ShopGrouping`: 목록에서 같은 아이템을 묶을지 정하는 한 곳. 지금은 항상 묶는다(`static bool CanGroup(ItemData item) => true`). 묶지 않을 아이템은 아이템 기획이 정해진 뒤 여기만 고친다.

#### 2. 열기와 닫기, 이동 잠금
- 열리는 방법 두 가지: ① `InteractPoint_Shop`의 `TownInteractable.OnInteracted` 구독(E 상호작용) ② 디버그 **P 키**(`Keyboard.current.pKey`, 새 Input System만). P 키는 어디서든 열고 닫는다.
- 닫는 방법: P 키, Esc 키, 화면의 [닫기] 버튼.
- 열릴 때 `TownInputLock.Lock()`, 닫힐 때 `Unlock()`을 **정확히 한 번씩** 호출한다. 이미 열려 있는데 다시 열기를 요청해도 잠금이 중복되지 않는다. 컴포넌트가 비활성화되거나 파괴될 때 열려 있었다면 잠금을 푼다.
- 열려 있는 동안 캡슐 이동과 E 상호작용은 막힌다(Step 3의 잠금이 처리). 총명님의 인벤토리 패널(I 키)은 잠금을 걸지 않는다. 걸어 다니면서 열 수 있다.

#### 3. 상점 화면 구성 (`ShopView_TEMP`, 대충 만들어도 된다)
- 위치: 03 씬의 `ShopCanvas_TEMP`(Screen Space Overlay, `CanvasScaler` 1920×1080 기준, `GraphicRaycaster`). UI 텍스트는 총명님의 UI가 쓰는 `UnityEngine.UI.Text` 방식을 따른다. **한글이 깨지면 보고서에 적는다.**
- 왼쪽: **두더지.** 임시 상자 이미지에 이름 "두더지"가 보이게 하고, 그 옆 또는 위에 말풍선 텍스트를 둔다. 안내는 전부 여기로 전한다.
- 오른쪽 위에 도토리 표시(`IInventory.Acorns`)와 Day 표시. Day 옆에 **TEMP 버튼 Day -/+**(`SettlementShop.SetDay`)와 오늘 시세 추세 문구(오름 ▲ / 내림 ▼ / 유지 －)를 둔다.
- 카테고리 버튼은 오른쪽 영역 **좌측 상단**에 둔다: **[매입]**, **[구입]**. [구입]을 고르면 하위 탭 **[약탈 아이템]**(`ShopTab.Gear`)과 **[둥지 강화물품]**(`ShopTab.Material`)이 나온다.
- 목록 영역: 스크롤 가능한 행 목록. 아래쪽에 선택한 항목의 이름·가격과 [판매] 버튼(매입 카테고리에서만).
- 상점을 열면 [매입] 카테고리로 시작하고 선택과 말풍선은 비운다. 닫으면 선택과 말풍선을 초기화한다.

#### 4. [매입] (판매) 동작
- 목록 원본은 `InventoryProvider.Current`: 가방은 `GetItems()`, 볼주머니는 `GetPouch()`. 볼주머니는 가방과 **별도 행**이고 이름 앞에 `[볼주머니]`를 붙인다.
- 같은 아이템은 `ShopGrouping.CanGroup`이 true면 한 행으로 묶고 개수를 표시한다(예: `TEMP_TestFood x3`). 가방과 볼주머니는 서로 묶지 않는다.
- 행에는 아이템 이름, 개수, 오늘 판매가(`SettlementShop.GetSellPrice`)를 보여준다.
- **판매 불가**(`!SettlementShop.IsSellable`)인 행은 회색으로 표시하고 `판매 불가` 작은 표시를 붙인다. 그 행을 누르면 선택되지 않고 두더지가 "이 물건은 받지 않아"라고 말한다. [판매]는 비활성이다.
- 판매 가능한 행을 누르면 선택되고, 아래에 가격과 [판매]가 활성화된다. **[판매]를 누르면 하나만** 판다: 가방이면 `Remove(item)`, 볼주머니면 `ClearPouch()`, 그리고 `AddAcorns(판매가)`. 목록·도토리·개수를 갱신하고, 같은 행이 아직 남아 있으면 선택을 유지한다.
- 당일 시세는 고정이다. 판 뒤에도 시세는 변하지 않는다.

#### 5. [구입] (구매) 동작
- 목록 원본은 `SettlementShop.GetEntries(tab)`. 행에는 아이템 이미지(`ItemData.icon`, 없으면 임시 색 사각형), 아이템 이름, **당일 구매가**(`GetBuyPrice`), 원가 대비 증감(`▲14%`, `▼5%`, `－`; 오르면 빨강 계열, 내리면 파랑 계열 등 색 구분), 남은 재고(`dailyStock`이 0이 아니면 `남은 수량 n`, 0이면 표시 안 함)를 보여준다. 재고가 0이 된 행은 `품절`로 표시한다.
- **구매하는 방법은 두 가지이고, 둘 다 한 번에 1개를 산다. 확인 팝업은 없다.**
  - 행의 **아이템 이미지를 누른다.**
  - 행 위에 **마우스를 올렸을 때만 나타나는 [구매] 버튼**을 누른다. [구매] 버튼은 기본적으로 보이지 않고, 마우스가 행에서 벗어나면 다시 숨는다.
- 품절 행에서도 이미지 클릭과 [구매] 버튼은 동작하며, 이때는 두더지가 재고 소진 대사를 한다.
- 확인 순서(앞에서 걸리면 거기서 멈추고 아무것도 바꾸지 않는다): ① 재고 ② 도토리 ③ 가방 공간(`CanAdd`).
- 성공 시: `SpendAcorns(구매가)` → `TryAdd(item)` → 오늘 구매 수량 +1. `TryAdd`가 예상 밖으로 실패하면 도토리를 `AddAcorns`로 되돌리고 실패(가방 가득)로 처리한다. 구매한 물건은 **바로 인벤토리에 들어온다.**
- 둥지 강화물품도 같은 방식으로 인벤토리에 들어온다(소모는 이후 단계).
- 약탈 아이템(`dailyStock` 0)은 재고 무제한이다.

#### 6. 두더지 대사와 메시지
- **모든 안내는 두더지 대사로 전한다.** 예외는 가방이 가득 찼을 때의 시스템 메시지 하나뿐이다.
- `ShopDialogueSet`(`ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Shop/Dialogue Set")]`):
  - 상황 `ShopSituation`: `Opening`, `SellNormal`, `SellMid`, `SellHigh`, `Buy`, `NotEnoughAcorns`, `OutOfStock`, `NotSellable`, `BagFull`
  - 상황별 대사 목록(`string[]`). 여러 개면 그중 무작위 하나(`UnityEngine.Random`을 써도 된다. 대사 연출용이다).
  - `int midSellThreshold = 300`, `int highSellThreshold = 500`
  - **물건별 대사 확장용:** `ItemLineOverride[] itemOverrides { ItemData item; ShopSituation situation; string line }`. 대사를 고를 때 해당 아이템·상황의 항목이 있으면 그것을 먼저 쓰고, 없으면 상황별 기본 대사를 쓴다. 지금은 비워 둔다.
  - `string Pick(ShopSituation situation, ItemData item)`
- 초기 대사(그대로 입력한다):

| 상황 | 대사 |
| --- | --- |
| Opening | (비워 둔다. 상점을 열면 말풍선을 숨긴다) |
| SellNormal | "잘 받았어", "다른 건 없어?" 중 무작위 |
| SellMid | "그래 이런 물건을 들고 오라고" |
| SellHigh | "이건 좀 희귀한건데.." |
| Buy | "보는 눈이 있는걸?" |
| NotEnoughAcorns | "너 도토리가 부족한 것 같은데?" |
| OutOfStock | "그 물건은 재고가 다 떨어졌어" |
| NotSellable | "이 물건은 받지 않아" |
| BagFull | "물건 들 공간은 있고?" |

- 판매 성공 대사는 **판 아이템의 원가**(`ItemData.baseValue`, 시세와 무관한 기본 시세)로 고른다. 시세가 오르든 내리든 같은 아이템이면 같은 대사다. 원가 ≥ `highSellThreshold`(500)이면 `SellHigh`, 아니면 ≥ `midSellThreshold`(300)이면 `SellMid`, 그 외는 `SellNormal`. 경계값은 포함이다(300은 `SellMid`, 500은 `SellHigh`).
- **가방이 가득 찼을 때:** 두더지가 `BagFull` 대사를 하고, 동시에 시스템 메시지 **"가방이 가득 찼습니다!"**를 화면 **가로 중앙, 아래쪽 절반 영역**에 띄운다(세로로는 화면 높이의 아래에서 약 25% 지점). 약 2초 뒤 사라진다. 다른 어떤 경우에도 시스템 메시지를 띄우지 않는다.

#### 7. 정적 상태 — `ShopState`
- 보관하는 값: 현재 Day, 오늘 구매 수량(아이템 키별. 키는 `SettlementShop.GetItemKey(item)`).
- Day가 바뀌면 구매 수량을 비운다(재고 리필).
- 정적 상태이므로 `03_Settlement` 씬을 다시 로드해도 유지된다. Play를 시작할 때마다 초기화되도록 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`로 리셋한다.
- `SettlementShop`은 `Awake`에서 `ShopState`에 저장된 Day가 있으면 그 Day로 맞추고, `SetDay`가 호출되면 `ShopState`에도 반영한다. 외부(나중에 SM의 `GameManager` 연결)가 `SetDay`를 호출해도 같은 결과가 나와야 한다. `SettlementShop`의 다른 동작은 바꾸지 않는다.

#### 8. 03 씬에 인벤토리 공급과 I 키
- `PlayerInventory_TEMP`: 총명님의 `PlayerInventory` 컴포넌트를 올린 임시 오브젝트. 상점 코드는 `InventoryProvider.Current`로만 접근한다(`PlayerInventory` 타입을 참조하지 않는다. 디버그 지급 도구도 마찬가지). 통합 단계에서 SM이 상시 서비스에 `PlayerInventory`를 편입하면 이 오브젝트는 지운다.
- `InventoryCanvas`(Screen Space Overlay) 아래에 총명님의 `InventoryPanel` 프리팹 인스턴스를 놓고 `InventoryUI.playerInventory`에 `PlayerInventory_TEMP`를 연결한다. **마을에서도 I 키로 가방이 열린다.** `EventSystem` 공용 프리팹 인스턴스도 놓는다(UI 클릭에 필요).
- `ShopDebugGrant_TEMP`: **G 키**를 누르면 `InventoryProvider.Current`에 샘플 아이템을 `TryAdd`하고 도토리 100을 `AddAcorns`한다. 볼주머니가 비어 있으면 첫 샘플 아이템을 `TrySetPouch`로 넣는다. 인스펙터에 `ItemData[] sampleItems`와 `int acornsPerPress = 100`을 둔다. 이름과 주석에 TEMP를 표시한다.

#### 9. 데이터 — `Assets/_Project/Data/Shop/`
- TEMP 아이템 7개를 추가한다(모두 이름에 TEMP, id 고유):

| 에셋 | 카테고리 | baseValue | 용도 |
| --- | --- | --- | --- |
| `TEMP_ShopGear_B` | Gear | 30 | 구입 목록(약탈 아이템) |
| `TEMP_ShopGear_C` | Gear | 20 | 구입 목록(약탈 아이템) |
| `TEMP_ShopMaterial_B` | Material | 15 | 구입 목록(둥지 강화물품, `dailyStock` 2) |
| `TEMP_ShopMaterial_C` | Material | 10 | 구입 목록(둥지 강화물품, `dailyStock` 1) |
| `TEMP_LootMid` | Luxury | 350 | 판매 대사 확인(원가 350 → `SellMid`) |
| `TEMP_LootHigh` | Luxury | 550 | 판매 대사 확인(원가 550 → `SellHigh`) |
| `TEMP_UnsellableGear` | Gear | 40 | 카탈로그에 없는 장비 → 판매 불가 확인 |

- `ShopCatalog_TEMP`를 갱신해 구입 목록을 6개로 만든다: 기존 `TEMP_ShopGear`(원가 100, 재고 무제한)와 `TEMP_TestMaterial`(원가 40, `dailyStock` 3)에 `TEMP_ShopGear_B`(원가 60, 무제한), `TEMP_ShopGear_C`(원가 45, 무제한), `TEMP_ShopMaterial_B`(원가 30, `dailyStock` 2), `TEMP_ShopMaterial_C`(원가 20, `dailyStock` 1)를 추가한다. `TEMP_UnsellableGear`는 카탈로그에 **넣지 않는다.**
- `ShopDialogueSet_TEMP.asset`: 위 대사 표 그대로.
- `ShopDebugGrant_TEMP.sampleItems`: `TEMP_TestFood`, `TEMP_TestLuxury`, `TEMP_TestMaterial`, `TEMP_ShopGear`, `TEMP_LootMid`, `TEMP_LootHigh`, `TEMP_UnsellableGear`.
- 아이템 아이콘은 비워도 된다. 실제 아이템 데이터는 총명님의 아이템 기획 이후 교체한다.

#### 10. 건물 배치 (땅 기준)
- 마을 땅을 위에서 본 기준으로 **둥지는 왼쪽 위, 상점은 오른쪽 위**에 둔다. 월드 좌표 기준이며 위쪽 = +Z, 오른쪽 = +X이다. (카메라 yaw를 바꾸면 화면에서 보이는 방향은 달라진다.)
- Step 1 값에서 좌우만 바꾼다. 현재 값은 `Shop_TEMP`(-6, 0, 3), `Nest_TEMP`(6, 0, 3), `InteractPoint_Shop`(-6, 0, 0.5), `InteractPoint_Nest`(6, 0, 0.5)이다. **변경 후:** `Shop_TEMP`(6, 0, 3), `Nest_TEMP`(-6, 0, 3), `InteractPoint_Shop`(6, 0, 0.5), `InteractPoint_Nest`(-6, 0, 0.5). 실제 값은 씬에서 읽어 확인하고, 다르면 같은 방식으로 좌우만 바꾼다.
- `PlayerSpawn`, `RentPoint_TEMP`, `InteractPoint_Rent`는 그대로 둔다. `PlayerSpawn`에서 각 상호작용 지점까지 거리가 10m 안인 것은 유지된다.

### 하지 말아야 할 것 (범위 밖)
- 총명님의 인벤토리 UI와의 연동(상점 판매 목록을 `InventoryPanel`로 보여주기, 드래그 판매). `InventoryPanel` 프리팹과 `Scripts/UI/Inventory/`, `Scripts/Inventory/` 수정
- 재웅의 플레이어 코드 수정, `Scripts/Core/`, `ProjectSettings`, `Packages`, 공용 `*.inputactions` 변경
- `GameManager` 연동, 씬 전환(`SceneManager.LoadScene` 금지)
- 둥지 내부, 침대, 창고, 취침, 이정표, 약탈 구역 선택, 월세(집세) 납부
- 날씨 보정, 시세 저장·불러오기, 실제 UI 아트·사운드·애니메이션
- 아이템 묶기 예외 규칙의 실제 내용(`ShopGrouping`은 항상 true), 물건별 대사의 실제 문구(`itemOverrides`는 비워 둠)
- 상점이 아닌 상황에서의 시스템 메시지(가방 가득 외에는 만들지 않는다)
- `Data/Items/` 수정(SM 소유)
- 문서 파일 커밋 (Kiro 담당)

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다.
  2. **건물 배치:** `Shop_TEMP`가 오른쪽 위(+X), `Nest_TEMP`가 왼쪽 위(-X)에 있고, 각 `InteractPoint`가 건물 앞에 따라가 있다. `PlayerSpawn`에서 각 지점까지 10m 안이다.
  3. **열기/닫기:** P 키로 열리고 다시 P 또는 Esc 또는 [닫기]로 닫힌다. 캡슐로 `InteractPoint_Shop` 반경에 들어가 E를 누르면 열린다. 열려 있는 동안 WASD 이동과 E 상호작용이 막히고, 닫으면 풀린다. 열고 닫기를 여러 번 반복해도 `TownInputLock.IsLocked`가 닫힌 뒤 false다(잠금 중복·누수 없음).
  4. **화면 구성:** 왼쪽에 "두더지" 상자가 보이고, [매입]/[구입] 카테고리 버튼이 좌측 상단에 있으며, [구입] 안에 [약탈 아이템]/[둥지 강화물품] 하위 탭이 있다. 도토리, Day, 오늘 시세 추세, Day -/+ 버튼이 보인다. 상점을 열면 말풍선이 비어 있다.
  5. **인벤토리/지급:** I 키로 마을에서도 총명님의 인벤토리가 열린다. G 키를 누르면 샘플 아이템과 도토리 100이 들어오고(가방이 가득 차면 일부만 들어와도 오류가 없다), 볼주머니가 비어 있으면 볼주머니에도 들어간다. 상점 코드가 `PlayerInventory`·`GridInventory`를 직접 참조하지 않는다(검색으로 확인).
  6. **판매:** [매입]에 가방과 볼주머니 아이템이 보이고 같은 아이템은 개수와 함께 묶인다. 볼주머니 행은 별도다. 행을 눌러 선택하고 [판매]를 누르면 **1개**만 팔리고, 도토리가 오늘 판매가만큼 늘고, 인벤토리(I 키)와 목록이 갱신된다.
  7. **판매 대사:** 원가 550인 `TEMP_LootHigh`를 팔면 "이건 좀 희귀한건데..", 원가 350인 `TEMP_LootMid`는 "그래 이런 물건을 들고 오라고"(Day를 바꿔 시세가 달라져도 같다). 원가 300 미만(예: `TEMP_TestFood`)은 "잘 받았어"/"다른 건 없어?" 중 하나. 경계(정확히 300, 500)는 각각 `SellMid`, `SellHigh`가 되는지 `ShopDialogueSet`의 임계값을 바꿔 확인한다.
  8. **판매 불가:** `TEMP_UnsellableGear` 행은 회색이고 `판매 불가` 표시가 있다. 누르면 선택되지 않고 두더지가 "이 물건은 받지 않아"라고 말한다. [판매]는 비활성이다. 카탈로그에 있는 장비(`TEMP_ShopGear`)는 원가의 60%에 팔린다.
  9. **구매:** [구입]에서 가격이 `GetBuyPrice`와 같고 원가 대비 증감 표시가 정확하다. 행에 마우스를 올리지 않으면 [구매] 버튼이 보이지 않고, 올리면 나타나며 벗어나면 다시 숨는다. [구매] 버튼을 누르거나 아이템 이미지를 누르면 각각 1개가 인벤토리에 들어오고 도토리가 표시 가격만큼 줄며 두더지가 "보는 눈이 있는걸?"이라고 말한다. 둥지 강화물품도 인벤토리에 들어온다.
  10. **구매 실패:** 도토리가 모자라면 두더지가 "너 도토리가 부족한 것 같은데?"라고 하고 도토리·재고·가방이 변하지 않는다. 재고가 있는 물건(`TEMP_ShopMaterial_C`, 재고 1)을 두 번 사면 두 번째에 "그 물건은 재고가 다 떨어졌어"라고 하고 `품절`로 바뀐다. 가방이 가득 찬 상태에서 사면 두더지가 "물건 들 공간은 있고?"라고 하고, 화면 가로 중앙·아래쪽 절반에 "가방이 가득 찼습니다!"가 약 2초 뜨며 도토리와 재고는 변하지 않는다. 확인 순서는 재고 → 도토리 → 가방이다.
  11. **시스템 메시지:** 위 가방 가득 외에는 화면에 시스템 메시지가 뜨지 않는다(모두 두더지 대사).
  12. **Day와 재고 리필:** Day -/+ 버튼으로 Day를 바꾸면 매입가와 구매가와 시세 추세 문구가 Step 2의 계산대로 바뀌고, 오늘 구매 수량이 비워져 품절이 풀린다. 같은 Day에서는 판 뒤에도 매입가가 그대로다.
  13. **정적 상태:** Play 중 `03_Settlement`를 다시 로드(MCP로 확인)해도 Day와 오늘 구매 수량이 유지된다. Play를 다시 시작하면 초기화된다.
  14. **교체 가능성:** `ShopController`, `ShopTransactions`, `ShopState`, `ShopDialogueSet`, `ShopGrouping`에 `UnityEngine.UI` 참조가 없다(검색으로 확인). `ShopView_TEMP` 외의 로직 파일을 고치지 않고도 다른 `IShopView` 구현으로 바꿀 수 있는 구조임을 보고서에 설명한다.
  15. 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`·`GridInventory` 직접 참조(디버그 포함)가 없다. 총명님 파일과 `Prefabs/UI/InventoryPanel.prefab`이 변경되지 않았다(diff로 확인). `03_Settlement.unity`의 기존 오브젝트는 "수정 가능한 범위"에 적은 것만 바뀌었다.
- 검증 방법:
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, 위 항목을 실제로 조작해 결과(화면 확인, 콘솔 로그, 수치)를 보고서에 붙인다. 두더지 대사는 말풍선에 나온 문구를 그대로 적는다.
  - **CLI 컴파일만으로 동작 검증을 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. 다만 아래를 보고서의 "외부에서 연결해야 할 참조"에 적는다.
  - `PlayerInventory_TEMP`는 SM이 `PlayerInventory`를 상시 서비스에 편입하는 시점에 지운다.
  - 총명님의 `InventoryPanel` 프리팹과 `EventSystem` 공용 프리팹은 **인스턴스를 배치만** 했다(수정 없음).
  - `GameManager`의 Day를 `SettlementShop.SetDay`로 전달하는 연결(통합 단계, SM).

## 에셋(모델·텍스처·머티리얼) 처리
- 두더지와 UI는 단색 이미지·텍스트 등 기본 UI 요소로 만든다. 이름에 TEMP를 표시한다(`ShopView_TEMP`, `ShopCanvas_TEMP` 등).
- 두더지는 나중에 스프라이트로 교체할 수 있도록 별도 `Image` 오브젝트로 분리한다.
- 대사 문구, 임계값, 재고, 가격은 코드가 아니라 에셋과 인스펙터에 둔다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 1주차 Step 4(상점: 독립 시스템, 두더지 대사, 판매·구매·재고) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #59 본문과 최신 댓글
- Docs/Handoffs/week1-byeonghyeon-step4-shop.md
- Docs/Handoffs/week1-dev-roadmap.md ("병현 마을·상점 설계 결정")
- Docs/Handoffs/week1-byeonghyeon-step3-town-foundation.md (TownInputLock, TownInteractable)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- 시작 조건: 03_Settlement.unity 에 TownPlayer_TEMP, TownPromptHud_TEMP 가 있고 InteractPoint_Shop 에 TownInteractable 이 붙어 있어야 한다. 없으면 작업하지 말고 Issue #59 에 보고한다.
- Packages/manifest.json, packages-lock.json, Assets/Settings, ProjectSettings 의 로컬 변경분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Assets/_Project/Scripts/Settlement/Shop/ (전역 네임스페이스). 표시와 로직을 분리한다. UnityEngine.UI 는 ShopView_TEMP 에서만 쓴다.
  - IShopView(로직이 표시를 부르는 인터페이스 + 사용자 입력 이벤트), ShopView_TEMP(간이 uGUI 구현, 교체/삭제 가능)
  - ShopController(MonoBehaviour: 열기/닫기, 탭, 목록 만들기, 거래 호출, 대사 선택, 뷰 갱신. SettlementShop, ShopDialogueSet, 뷰, 상점 지점의 TownInteractable 을 인스펙터로 받음)
  - ShopTransactions(순수 C#, ShopOutcome 결과 반환), ShopState(정적: 현재 Day, 오늘 구매 수량, Day 가 바뀌면 수량 초기화, SubsystemRegistration 리셋), ShopDialogueSet(ScriptableObject), ShopGrouping(CanGroup 은 지금 항상 true)
- 열기: InteractPoint_Shop 의 TownInteractable.OnInteracted(E) 또는 디버그 P 키. 닫기: P, Esc, [닫기] 버튼. 열릴 때 TownInputLock.Lock(), 닫힐 때 Unlock() 을 정확히 한 번씩(중복·누수 금지, 비활성/파괴 시 해제). I 키 인벤토리는 잠금을 걸지 않는다.
- 화면: 왼쪽에 "두더지" 임시 상자와 말풍선. 오른쪽 위에 도토리/Day 표시와 TEMP 버튼 Day -/+(SettlementShop.SetDay), 오늘 시세 추세(▲오름 ▼내림 －유지). 오른쪽 영역 좌측 상단에 [매입] [구입] 카테고리, [구입] 안에 [약탈 아이템](ShopTab.Gear) [둥지 강화물품](ShopTab.Material) 하위 탭. 열면 [매입]으로 시작하고 말풍선은 비움.
- [매입]: InventoryProvider.Current 의 가방(GetItems)과 볼주머니(GetPouch, 별도 행, 이름 앞 [볼주머니]). 같은 아이템은 묶어서 개수 표시(가방/볼주머니끼리는 묶지 않음). 행 선택 후 [판매] 로 1개만 판매(가방 Remove / 볼주머니 ClearPouch, AddAcorns(판매가)). 판매가는 SettlementShop.GetSellPrice. 판매 불가(!IsSellable)는 회색 + "판매 불가" 표시, 누르면 선택되지 않고 두더지 "이 물건은 받지 않아". 판 뒤에도 시세는 그대로.
- [구입]: SettlementShop.GetEntries(tab). 행에 이름, 당일 구매가(GetBuyPrice), 원가 대비 ▲n% ▼n% －(색 구분), 남은 재고(dailyStock 0 아니면 표시, 0 이 되면 품절). 행에 아이템 이미지(ItemData.icon, 없으면 임시 색 사각형)가 있고 이미지를 누르면 1개 구매. [구매] 버튼은 기본적으로 숨기고 마우스를 행에 올렸을 때만 보이며 누르면 1개 구매(마우스가 벗어나면 다시 숨김). 확인 팝업 없음. 품절 행도 클릭은 동작하고 재고 소진 대사를 한다. 확인 순서: 재고 → 도토리 → 가방 공간(CanAdd). 성공: SpendAcorns → TryAdd → 오늘 구매 수량 +1(TryAdd 가 예상 밖으로 실패하면 AddAcorns 로 환불하고 BagFull 처리). 구매한 물건은 바로 인벤토리로.
- 모든 안내는 두더지 대사. 시스템 메시지는 가방이 가득 찼을 때 "가방이 가득 찼습니다!" 하나만: 화면 가로 중앙, 아래쪽 절반 영역(아래에서 약 25% 지점), 약 2초. ShopDialogueSet 에 상황별 대사 목록(무작위 선택), midSellThreshold=300, highSellThreshold=500, itemOverrides(ItemData, 상황, 대사 — 지금은 비움, 있으면 우선), Pick(situation, item).
  대사: SellNormal "잘 받았어"/"다른 건 없어?" 중 무작위, SellMid "그래 이런 물건을 들고 오라고", SellHigh "이건 좀 희귀한건데..", Buy "보는 눈이 있는걸?", NotEnoughAcorns "너 도토리가 부족한 것 같은데?", OutOfStock "그 물건은 재고가 다 떨어졌어", NotSellable "이 물건은 받지 않아", BagFull "물건 들 공간은 있고?", Opening 은 비움.
  판매 대사는 판 아이템의 원가(ItemData.baseValue, 시세와 무관)로 고른다: >=500 SellHigh, >=300 SellMid, 그 외 SellNormal (경계 포함).
- SettlementShop.cs: Awake 에서 ShopState 에 저장된 Day 가 있으면 맞추고, SetDay 가 ShopState 에도 반영. 그 외 동작은 바꾸지 않는다.
- 03_Settlement.unity: ShopController, ShopCanvas_TEMP(Screen Space Overlay, CanvasScaler 1920x1080, GraphicRaycaster, 상점 화면 포함), InventoryCanvas + 총명 InventoryPanel 프리팹 인스턴스(Sandbox_Inventory 를 참고해 InventoryUI.playerInventory 연결, 프리팹 자체는 수정 금지), EventSystem 공용 프리팹 인스턴스, PlayerInventory_TEMP(총명 PlayerInventory 컴포넌트 임시 오브젝트), ShopDebugGrant_TEMP(G 키: sampleItems 를 InventoryProvider.Current 에 TryAdd + 도토리 100 AddAcorns, 볼주머니가 비면 첫 아이템을 TrySetPouch. PlayerInventory 타입은 참조하지 말고 IInventory 만 사용).
- 건물 배치(땅 기준, 위=+Z 오른쪽=+X): 둥지 왼쪽 위, 상점 오른쪽 위. Shop_TEMP(-6,0,3)→(6,0,3), Nest_TEMP(6,0,3)→(-6,0,3), InteractPoint_Shop(-6,0,0.5)→(6,0,0.5), InteractPoint_Nest(6,0,0.5)→(-6,0,0.5). 실제 값을 씬에서 읽고 좌우만 바꾼다. PlayerSpawn 등은 그대로.
- Data/Shop/: TEMP 아이템 7개(TEMP_ShopGear_B Gear 30 / TEMP_ShopGear_C Gear 20 / TEMP_ShopMaterial_B Material 15 / TEMP_ShopMaterial_C Material 10 / TEMP_LootMid Luxury 350 / TEMP_LootHigh Luxury 550 / TEMP_UnsellableGear Gear 40, id 고유). ShopCatalog_TEMP 를 6개로: 기존 TEMP_ShopGear(100, 무제한), TEMP_TestMaterial(40, 재고 3) + TEMP_ShopGear_B(60, 무제한), TEMP_ShopGear_C(45, 무제한), TEMP_ShopMaterial_B(30, 재고 2), TEMP_ShopMaterial_C(20, 재고 1). TEMP_UnsellableGear 는 카탈로그에 넣지 않음. ShopDialogueSet_TEMP.asset. ShopDebugGrant_TEMP.sampleItems = TEMP_TestFood, TEMP_TestLuxury, TEMP_TestMaterial, TEMP_ShopGear, TEMP_LootMid, TEMP_LootHigh, TEMP_UnsellableGear.

[범위 밖]
- 총명 인벤토리 UI 연동, InventoryPanel 프리팹/Scripts/UI/Inventory/Scripts/Inventory 수정
- 재웅 플레이어 코드, Scripts/Core, ProjectSettings, Packages, 공용 inputactions 변경
- GameManager 연동, SceneManager.LoadScene
- 둥지 내부/침대/창고/취침, 이정표, 월세 납부
- 날씨 보정, 저장/불러오기, 실제 UI 아트·사운드, 묶기 예외의 실제 규칙, 물건별 대사 문구
- 가방 가득 외의 시스템 메시지, Data/Items 수정, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 완료 기준 1~15 통과: 오류·경고 없음 / 건물 배치와 10m 이내 / P·E 열기, P·Esc·[닫기] 닫기, 이동·E 잠금과 누수 없음 / 화면 구성 / I 키 인벤토리와 G 지급 / 판매(묶기, 볼주머니 별도, 1개 판매) / 판매 대사 임계값(경계 포함) / 판매 불가 회색 + 대사 / 구매(가격·증감 표시·1개·바로 인벤토리) / 구매 실패(도토리·재고·가방, 순서 재고→도토리→가방, 변화 없음) / 가방 가득 외 시스템 메시지 없음 / Day -/+ 와 재고 리필 / 씬 재로드 후 정적 상태 유지 / UnityEngine.UI 분리(검색) / 금지 API·직접 참조 없음과 총명 파일 무변경
- 03_Settlement.unity 를 에디터에서 Play 하고 실제로 조작한 결과(말풍선 문구 그대로, 콘솔, 수치)를 보고서에 첨부. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (develop/main 에 직접 push 금지)
- PR 은 develop 대상.
- 완료 후 result-template.md 양식 보고서를 Issue #59 댓글에 올림. 미검증 항목 명시. 한글 폰트가 깨지면 보고서에 적는다.
- 외부 연결 참조(PlayerInventory_TEMP 제거 시점, InventoryPanel/EventSystem 인스턴스 배치만 했음, GameManager 의 Day 를 SetDay 로 전달하는 SM 연결)를 보고서에 기록.
```
