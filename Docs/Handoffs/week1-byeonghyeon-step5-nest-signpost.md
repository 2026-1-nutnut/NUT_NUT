# 작업 지시서 (Kiro → Codex) — 병현 1주차 Step 5: 둥지 취침과 이정표 (약탈 구역 선택)

## Issue 번호 / 목표
- Issue: #61
- 목표: 마을에서 **하루를 마치고(취침) 다음 날로 넘어가는 흐름**과 **약탈 구역을 고르는 흐름**이 돌아가는지 확인한다.
  - 마을 땅 바깥에 지붕 있는 둥근 둥지 내부(침대와 창고가 서로 마주 봄)를 만들고, 디버그 N 키와 E 상호작용으로 마을과 둥지를 오간다.
  - 침대에서 E → 확인 팝업 → 암전 → 하루 +1(시세·상점 재고 갱신) → 둥지에서 다시 시작.
  - 마을의 이정표(표지판)에서 M 키 또는 E로 구역 목록을 열고, 가정집을 골라 [출발]을 누르면 선택 이벤트가 발생한다.
- **먼저 할 것(5-0):** 담당자가 직접 테스트할 수 있도록 ① 상점의 [매입] 카테고리를 [판매]로 바꾸고, ② 구입 목록의 [구매] 버튼을 없애 "마우스를 올리면 그 물건이 커지고 좌클릭으로 구매"로 바꾸고, ③ 아이템과 도토리를 추가하는 디버그 패널(F1)을 만든다. 아래 "구현 범위"의 5-0절이다. 5-0을 끝내고 확인한 뒤 둥지와 이정표를 만든다.
- 이 단계의 이벤트(`OnSleepRequested`, `OnRaidZoneSelected`)를 `GameManager`와 씬 전환에 연결하는 일은 **SM이 통합 단계에서** 한다. 이 단계에서는 이벤트와 마을 안의 임시 처리까지만 만든다.
- 전체 단계표와 확정된 설계 결정: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: `dev/Nest`
- 기준 커밋(base): `origin/develop` (시작 시 최신 반영)
- **시작 조건:** Step 4(Issue #59)가 `dev/Nest`에 반영되어 있어야 한다. 확인 방법: `03_Settlement.unity`에 `ShopController`, `EventSystem`이 있고 `Scripts/Settlement/Shop/`이 있다. **없으면 작업하지 말고 Issue #61에 보고한다.**

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/NestRoom/` (신규): 둥지 이동, 취침, 지붕 숨김, 임시 날짜 처리
  - `Assets/_Project/Scripts/Settlement/DebugTools/` (신규): 디버그 패널(5-0)
  - `Assets/_Project/Scripts/Settlement/Shop/` (**5-0의 수정만 허용**): `ShopView_TEMP`, `ShopRowHover_TEMP`, `IShopView`(주석), `ShopRowData`, `Editor/ShopSceneSetup_TEMP`, 그리고 이를 위해 필요한 `ShopController`의 작은 수정. 거래 규칙, 대사, 재고, 가격 로직은 바꾸지 않는다.
  - `Assets/_Project/Scripts/Settlement/Signpost/` (신규): 이정표와 구역 선택
  - 기존 파일의 **작은 추가만** 허용: `Scripts/Settlement/Town/TownCamera.cs`(순간 이동용 `Snap()`), `Scripts/Settlement/Town/TownPlayerTemp.cs`(순간 이동용 `Teleport(...)`)
- 데이터: `Assets/_Project/Data/Signpost/` (신규): 구역 데이터 4개
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가: `NestInterior_TEMP`(둥지 내부 전체), `NestReturnPoint`, `RaidSignpost_TEMP`와 `InteractPoint_Signpost`, `NestRoomController`, `SignpostCanvas_TEMP`, `SleepCanvas_TEMP`(확인 팝업과 암전), `DebugCanvas_TEMP`와 `DebugPanel_TEMP`(5-0). 5-0에서 상점 화면의 [매입] 문구와 구입 행 구성도 씬에서 고친다
  - 기존 `InteractPoint_Nest`에 둥지 진입용 연결만 추가한다(`TownInteractable.OnInteracted` 구독). 그 외 기존 오브젝트는 수정·삭제하지 않는다.
- 프리팹: 새로 만들지 않는다(씬 오브젝트).
- `Scripts/Settlement/Nest/`는 2주차 W2-1(Issue #46)의 폴더이므로 **쓰지 않는다.**

## 관련 API / 선행 작업
- 관련 공통 API: 사용하지 않는다(`GameManager`, `InventoryProvider`도 사용하지 않는다).
- 선행 작업(의존): Step 3(`TownInputLock`, `TownInteractable`, `TownPlayerTemp`, `TownCamera`), Step 4(`SettlementShop.SetDay` + `ShopState` 동기화, `EventSystem`)
- 규칙: `AGENTS.md` 6장. 씬 전환을 하지 않는다. 둥지 내부는 같은 `03_Settlement` 씬 안의 별도 공간이다.

## 구현 범위

### 해야 할 것

#### 0. 먼저 할 것 (5-0) — 상점 후속 수정과 디버그 패널
담당자가 둥지·이정표를 만들기 전에 상점과 인벤토리를 직접 테스트할 수 있게 한다. 이 절을 **별도 커밋**으로 먼저 끝내고 보고서에 따로 적는다.

**0-1. [매입]을 [판매]로 바꾼다.**
- 상점 화면의 카테고리 버튼 문구를 "매입"에서 "판매"로 바꾼다. 씬에 배치된 버튼 텍스트, `ShopView_TEMP`, `Editor/ShopSceneSetup_TEMP`의 문구를 모두 찾아 고친다(`ShopCategory.Sell` 등 코드 식별자는 그대로 둔다).
- 화면에 보이는 문구에 "매입"이 남아 있지 않아야 한다(주석, 기존 지시서, 로드맵은 제외). 판매 흐름(행을 눌러 선택하고 [판매]로 1개 판매)은 바꾸지 않는다.

**0-2. 구입 행: [구매] 버튼을 없애고 "올리면 커지고 좌클릭으로 구매"로 바꾼다.**
- 구입 행의 [구매] 버튼(hover 때 나타나던 것)과 아이템 이미지 전용 클릭 구매를 **없앤다.**
- 구입 행(약탈 아이템, 둥지 강화물품 모두)에 마우스를 올리면 그 행의 내용(이미지, 이름, 가격)이 **커진다.** 확대 배율은 `hoverScale`(기본 1.15), 확대·복귀는 짧게 부드럽게(기본 0.1초, `unscaledDeltaTime`) 인스펙터 값으로 둔다. 마우스가 벗어나면 원래 크기로 돌아온다.
- **좌클릭**으로 1개를 산다(`PointerEventData.InputButton.Left`만). 우클릭, 가운데 클릭은 반응이 없다. 확인 팝업은 없다.
- 품절, 도토리 부족, 가방 가득 상황에서도 좌클릭은 동작하고 기존대로 두더지 대사와(가방 가득이면) 시스템 메시지가 나온다. 이 행들도 올리면 커진다.
- 확대는 행의 **보이는 부분(자식 요소)에만** 적용하고 클릭을 받는 영역은 원래 크기로 둔다. 확대 때문에 이웃 행의 hover가 번갈아 켜져 깜빡이지 않아야 한다.
- 구매한 뒤 목록이 갱신돼도 마우스가 아직 그 행 위에 있으면 **확대가 유지**되어 연속으로 좌클릭할 수 있다(행을 지우고 다시 만들더라도 hover 상태를 다시 판단한다).
- 마우스 휠 스크롤이 계속 동작한다(`EventTrigger`로 스크롤 이벤트를 가로채지 않는다).
- 판매 목록(판매 카테고리)의 행은 확대하지 않는다. 지금처럼 선택 표시만 한다.
- 바꿀 곳: `ShopView_TEMP`(행 구성에서 [구매] 버튼 제거), `ShopRowHover_TEMP`(hover 전달 유지), `IShopView`/`ShopRowData`의 주석("hover [구매] 버튼"을 "행 좌클릭"으로). 이벤트 이름과 시그니처(`BuyClicked(int)`)는 그대로 둔다.

**0-3. 디버그 패널 — 아이템과 도토리 추가 (`DebugPanel_TEMP`, `Scripts/Settlement/DebugTools/`)**
- **F1 키**(`Keyboard.current.f1Key`)로 열고 닫는다. 닫기: F1, Esc, [닫기]. 열려 있는 동안 `TownInputLock`을 건다(정확히 한 번씩, 누수 없음).
- 상점이나 이정표가 열려 있어도 열 수 있다(아이템을 넣고 바로 팔아 보려는 용도). 이때 Esc는 **디버그 패널을 먼저** 닫는다(상점의 Esc 처리는 디버그 패널이 열려 있으면 무시한다).
- **도토리:** 현재 도토리를 보여주고 [+10], [+100], [+1000] 버튼으로 `IInventory.AddAcorns`를 호출한다. [0으로] 버튼은 `SpendAcorns(Acorns)`로 0까지 줄인다(도토리 부족 상황을 만들기 위한 것).
- **아이템:** 스크롤 목록에 아이템마다 한 줄(이름, 카테고리, 원가(`baseValue`), [+1] 버튼, [주머니] 버튼)을 둔다.
  - [+1]은 `TryAdd`이다. 가방에 공간이 없으면 패널 안의 상태 문구에 "가방 공간 없음"을 보여준다(상점의 시스템 메시지가 아니라 디버그 패널의 상태 줄이다).
  - [주머니]는 볼주머니가 비어 있을 때만 `TrySetPouch`로 넣고, 차 있으면 상태 문구로 알린다.
  - 목록은 `ItemData[] items`로 인스펙터에 두고, **Editor 메뉴가 `Data/Items/`와 `Data/Shop/`의 모든 `ItemData` 에셋을 찾아 채운다**(`NutNut > Town > Setup Debug Panel (TEMP)`, 여러 번 실행해도 결과가 같다). 런타임에는 `AssetDatabase`를 쓰지 않는다. 아이템 에셋이 늘면 메뉴를 다시 실행한다.
- 인벤토리 접근은 `InventoryProvider.Current`(`IInventory`)만 쓴다. `PlayerInventory`·`GridInventory` 타입을 참조하지 않는다. 인벤토리가 없으면 상태 문구로 알리고 오류를 내지 않는다.
- 릴리스 빌드 보호: `Awake`에서 `Debug.isDebugBuild`가 false이면 패널 컴포넌트를 비활성화한다.
- 기존 G 키 지급(`ShopDebugGrant_TEMP`)은 그대로 둔다.
- 디버그 패널은 UGUI 기본 요소로 만들고 `DebugCanvas_TEMP`(Screen Space Overlay, 상점·인벤토리 캔버스보다 위)에 둔다. `EventSystem`은 이미 씬에 있다. 이름과 주석에 TEMP를 표시한다.
- 디버그 패널은 위 두 가지(아이템 추가, 도토리 추가) 외의 기능으로 키우지 않는다.

#### 1. 둥지 내부 공간 — `NestInterior_TEMP` (씬 오브젝트, 기본 프리미티브)
- 위치: 마을 땅(30×30m) **바깥**, 예: 월드 (0, 0, 60). 마을과 겹치지 않고 마을 건물이 보이지 않을 만큼 떨어뜨린다.
- 구성(전부 TEMP 프리미티브, 이름에 TEMP):
  - 둥근 바닥(원통을 납작하게, 반지름 약 6m)과 원형 벽(바닥 둘레에 세운 벽 조각들, 높이 약 1.5m, 충돌체 포함). 캡슐이 벽 밖으로 나가지 못한다. 카메라에 가려져 안이 보이지 않으면 벽을 낮추고 보고서에 적는다.
  - **지붕**(`Roof_TEMP`): 둥근 집 위를 덮는 원뿔이나 반구 등. 충돌체는 없다.
  - **침대**(`Bed_TEMP`)와 **창고**(`Storage_TEMP`): 방 중심을 사이에 두고 **서로 마주 보게** 둔다. 예: 중심에서 침대는 -X로 3m, 창고는 +X로 3m. 각자의 `transform.forward`가 서로를 향한다(침대 정면이 창고를, 창고 정면이 침대를 향함). 정면을 알아볼 수 있게 작은 표시(작은 큐브 등)를 자식으로 붙인다.
  - `NestSpawn`: 침대 근처 빈 바닥의 시작 위치(취침 후 일어나는 곳, 둥지 진입 위치).
  - `InteractPoint_Bed`(침대 앞)와 `InteractPoint_NestExit`(출구 쪽): 각각 `TownInteractable`과 `SphereCollider`(Is Trigger, 반지름 1.5). 라벨은 `Sleep`과 `Exit`.
  - 창고에는 상호작용을 붙이지 않는다. 오브젝트만 둔다(창고 기능은 이후 단계).
- **지붕 숨김:** `RoofHideZone_TEMP`(`MonoBehaviour`). 인스펙터: `Transform playerRef`, `GameObject roof`, `Transform zoneCenter`, `float radius`. 매 프레임 플레이어의 XZ 거리가 반지름 안이면 지붕을 비활성화하고, 밖이면 활성화한다. 즉 **집 안에서는 지붕이 보이지 않는다.**
- 캡슐이 올라서도 되는 높이/바닥 충돌이 마을 땅과 겹치지 않게 한다(바닥 충돌체 포함).

#### 2. 마을 ↔ 둥지 이동 — `NestRoomController` (`MonoBehaviour`)
- 인스펙터: `TownPlayerTemp player`, `TownCamera townCamera`, `Transform nestSpawn`, `Transform townReturnPoint`, `TownInteractable townNestInteractable`(마을의 `InteractPoint_Nest`), `TownInteractable exitInteractable`(`InteractPoint_NestExit`).
- `NestReturnPoint`는 마을의 `InteractPoint_Nest` 바로 앞 땅 위의 빈 오브젝트다. 지금 배치 기준으로 `InteractPoint_Nest`가 (-6, 0, 0.5)이면 (-6, 0, -1) 근처로 한다(실제 값은 씬에서 읽는다). 둥지에서 나올 때 여기로 돌아온다.
- `EnterNest()`: 플레이어를 `nestSpawn`으로 옮긴다. `ExitNest()`: `townReturnPoint`로 옮긴다. `bool IsInsideNest`를 공개한다.
- 이동 수단 세 가지: ① 디버그 **N 키**(`Keyboard.current.nKey`)로 마을 ↔ 둥지 **토글**, ② 마을의 `InteractPoint_Nest`에서 E → 진입, ③ 둥지의 `InteractPoint_NestExit`에서 E → 마을로 복귀.
- N 키는 `TownInputLock`이 잠겨 있을 때(패널이 열려 있거나 취침 중) **무시한다.**
- 순간 이동은 `CharacterController` 때문에 그냥 `transform.position`을 바꾸면 되돌아가는 문제가 생길 수 있다. `TownPlayerTemp`에 `Teleport(Vector3 position, Quaternion rotation)`를 추가해 컨트롤러를 잠시 끄고 위치를 바꾼 뒤 다시 켜고 낙하 속도를 0으로 만든다. `TownCamera`에는 `Snap()`을 추가해 이동 직후 카메라가 보간 없이 대상으로 순간 이동하게 한다(먼 거리를 훑으며 이동하지 않게). 두 변경은 기존 동작을 바꾸지 않는다.

#### 3. 취침 — `NestSleepController` (`MonoBehaviour`)와 확인 팝업·암전
- `InteractPoint_Bed`의 `TownInteractable.OnInteracted`를 구독한다. E를 누르면 **확인 팝업**이 뜬다: 문구 "잘까요?", 버튼 [자기] [취소]. 팝업이 열려 있는 동안 `TownInputLock`을 건다. [취소]/Esc는 닫기만 한다.
- [자기]를 누르면 순서대로 진행한다(잠금 유지): 암전(검은 전체 화면 이미지 알파 0 → 1, 기본 0.4초) → 짧은 유지(기본 0.3초) → `event Action OnSleepRequested` 발생 → 플레이어를 `NestSpawn`으로 옮김(둥지에서 다시 시작) → 암전 해제(알파 1 → 0, 기본 0.4초) → 잠금 해제. 시간 값은 인스펙터 필드다. 암전 중에는 `Time.unscaledDeltaTime`을 써도 된다.
- 팝업, 암전 이미지, 확인 버튼은 UGUI 기본 요소로 만든다(`SleepCanvas_TEMP`, 암전은 가장 위에 그린다). 암전 이미지는 투명할 때 입력을 막지 않는다(`raycastTarget` 끔).
- 날짜 진행은 `OnSleepRequested`를 받는 **임시 처리** `TownDayLoop_TEMP`(`MonoBehaviour`)가 한다: `SettlementShop.SetDay(Day + 1)`을 호출하고 로그를 남긴다. 통합 단계에서 SM이 `GameManager`로 대체하므로 이 컴포넌트와 연결은 지운다. `SettlementShop`을 인스펙터로 받는다(같은 씬의 `ShopLogic`).
- 취침 중 중복 실행을 막는다(진행 중에 E나 버튼을 또 눌러도 한 번만 실행).

#### 4. 이정표와 약탈 구역 선택 — `Scripts/Settlement/Signpost/`
- `RaidZoneData` (`ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Signpost/Raid Zone")]`): `string id`, `string displayName`, `RaidDifficulty difficulty`(enum: 쉬움 `Easy` / 보통 `Normal` / 어려움 `Hard`), `RaidProfit profit`(enum: 낮음 `Low` / 보통 `Normal` / 높음 `High`), `bool unlocked`. 화면에 보여줄 한글 문구를 돌려주는 도우미(예: `DifficultyLabel`, `ProfitLabel`)를 둔다.
- 구역 에셋 4개(`Data/Signpost/`): 
  - `RaidZone_House` — id `house_01`, "가정집", 쉬움, 낮음, **해금**
  - `RaidZone_Shop` — id `shop_01`, "상점", 보통, 보통, 잠금
  - `RaidZone_Antique` — id `antique_01`, "골동품 상점", 어려움, 높음, 잠금
  - `RaidZone_Mansion` — id `mansion_01`, "화려한 집", 어려움, 높음, 잠금
- 오브젝트: 마을 안 `RaidSignpost_TEMP`(막대와 판자 모양 프리미티브)를 `PlayerSpawn` 근처 빈 땅에 둔다(예: (-4, 0, -2)). 앞에 `InteractPoint_Signpost`(`TownInteractable`, 라벨 `Raid`, `SphereCollider` Is Trigger 반지름 1.5)를 둔다. 건물·`PlayerSpawn`과 겹치지 않게 한다.
- `RaidSignpostController` (`MonoBehaviour`): 구역 목록(`RaidZoneData[]`), 뷰, 이정표의 `TownInteractable`을 인스펙터로 받는다. 열기: `InteractPoint_Signpost`의 E 또는 디버그 **M 키**(`Keyboard.current.mKey`). 닫기: M, Esc, [닫기]. 열릴 때 `TownInputLock.Lock()`, 닫힐 때 `Unlock()`을 정확히 한 번씩(중복·누수 없음). `public event Action<string> OnRaidZoneSelected`(구역 id).
- 로직과 표시를 분리한다(상점과 같은 방식): `IRaidSignpostView`와 `RaidSignpostView_TEMP`(UGUI 간이 구현)로 나누고, `UnityEngine.UI`는 뷰에서만 쓴다.
- 화면: 제목 "약탈 구역", 구역 4줄, 아래에 [출발]과 [닫기].
  - **해금된 구역**(가정집)은 이름, `난이도 쉬움`, `수익 낮음`을 보여주고 누르면 선택 표시가 된다.
  - **잠긴 구역**은 이름, 난이도, 수익을 **보여주지 않고** `잠금` 표시만 한다(회색). 누를 수 없고 아무 반응도 없다.
  - 구역을 선택하면 [출발]이 활성화된다. 선택이 없으면 비활성이다.
  - [출발]을 누르면 `OnRaidZoneSelected(id)`가 한 번 발생하고 `[Signpost] Raid zone selected: house_01` 로그를 남기며 화면이 닫힌다. 이 단계에서는 씬 전환 등 다른 동작을 하지 않는다.
  - 개통 비용(진입 비용)은 만들지 않는다.
- 이 화면은 Step 4가 만든 `EventSystem`을 쓴다.

### 하지 말아야 할 것 (범위 밖)
- `GameManager` 연동, `GameManager`의 단계 흐름(취침, 아침) 구현, 씬 전환(`SceneManager.LoadScene` 금지), 선택한 구역을 약탈 씬으로 전달하는 일
- 창고 기능(넣고 빼기), 취침 이벤트(비 새기, 서리 등), 둥지 업그레이드, 가구, 결혼
- 월세(집세) 납부, 약탈 구역 개통 비용, 구역 난이도·수익의 실제 효과
- `01_Nest.unity` 수정, `Scripts/Settlement/Nest/`와 `Data/Nest/`(2주차 W2-1 소유 폴더)
- 5-0 범위 밖: 판매 흐름(선택 후 [판매])·거래 규칙·두더지 대사·재고·가격 계산 변경, 판매 목록 행 확대, 디버그 패널의 다른 기능(Day 변경, 아이템 삭제 등)
- 재웅의 플레이어 코드, `Scripts/Core/`, `ProjectSettings`, `Packages`, 공용 `*.inputactions` 변경
- 총명님 파일과 프리팹 수정
- `Scripts/Settlement/Town/`의 기존 동작 변경(`Snap()`과 `Teleport(...)` 추가 외)
- 실제 모델·텍스처·사운드, 문서 파일 커밋 (Kiro 담당)

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다.
  2. **둥지 내부 구성:** 마을 땅 바깥에 `NestInterior_TEMP`가 있고 둥근 바닥, 둥근 벽, 지붕, 침대, 창고가 있다. 침대와 창고는 서로 마주 본다: 두 오브젝트의 `forward`가 각각 상대를 향하며, 중심을 지나는 한 직선 위에 놓이고 거리가 5m 이상이다(`Vector3.Dot`으로 확인해 값을 보고서에 적는다).
  3. **지붕 숨김:** 플레이어가 둥지 내부 반경 안에 있을 때 지붕이 보이지 않는다. 반경 밖으로 옮기면(MCP로 위치 이동) 지붕이 보이고, 다시 안으로 들어오면 사라진다.
  4. **이동:** N 키로 마을 → 둥지(`NestSpawn`) → 마을(`NestReturnPoint`)이 토글된다. `InteractPoint_Nest`에서 E로 진입하고 `InteractPoint_NestExit`에서 E로 복귀한다. 이동 직후 카메라가 보간 없이 따라와 먼 거리를 훑지 않는다. 벽 밖으로 나가지 못하고 바닥 아래로 떨어지지 않는다.
  5. **N 키 제한:** 상점 화면이나 이정표 화면이 열려 있을 때, 취침 진행 중에는 N 키가 무시된다.
  6. **취침 정상 흐름:** 침대 앞 `InteractPoint_Bed`에서 E → "잘까요?" 팝업 → [자기] → 암전 → `OnSleepRequested` 1회 → `SettlementShop.Day`가 정확히 +1 → 플레이어가 `NestSpawn`에서 일어남 → 암전 해제 → 이동·상호작용이 다시 된다. 끝난 뒤 `TownInputLock.IsLocked`가 false다.
  7. **취침 취소·중복:** [취소]나 Esc는 아무것도 바꾸지 않는다. 취침 진행 중 E나 버튼을 연타해도 Day는 +1만 된다. 취침을 3번 반복하면 Day가 +3이고, 그때마다 상점의 시세 추세와 재고(Step 4)가 갱신된다.
  8. **창고:** 창고는 오브젝트만 있고 상호작용이 없다(E를 눌러도 반응 없음, 안내 문구 없음).
  9. **이정표 열기/닫기:** 마을에 이정표가 있고, `InteractPoint_Signpost`에서 E 또는 M 키로 열린다. M, Esc, [닫기]로 닫힌다. 열려 있는 동안 이동과 E 상호작용이 막히고, 닫으면 풀린다. 여러 번 열고 닫아도 `TownInputLock.IsLocked`가 닫힌 뒤 false다.
  10. **구역 표시:** 4줄이 보인다. 가정집은 이름, `난이도 쉬움`, `수익 낮음`이 보이고, 나머지 3줄은 `잠금`만 보이며 이름·난이도·수익이 보이지 않는다. 잠긴 줄은 눌러도 반응이 없다.
  11. **출발:** 가정집을 선택하면 [출발]이 활성화된다(선택 전에는 비활성). [출발]을 누르면 `OnRaidZoneSelected("house_01")`이 정확히 한 번 발생하고 로그가 찍히며 화면이 닫힌다. 씬 전환 등 다른 일은 일어나지 않는다.
  12. **회귀:** Step 3(이동, 카메라, 상호작용, 잠금)과 Step 4(P 키 상점, 판매·구매, I 키 인벤토리)가 계속 동작한다. 상점과 이정표가 동시에 열리지 않는다(한쪽이 열려 있으면 다른 쪽 열기는 무시되거나 닫고 연다. 어느 쪽이든 잠금 누수가 없다).
  13. 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`가 없다(상점과 디버그 패널의 `InventoryProvider` 사용은 제외). `UnityEngine.UI`는 뷰 스크립트(`RaidSignpostView_TEMP`, 기존 `ShopView_TEMP`), 취침 팝업, 디버그 패널 스크립트에서만 쓴다. 총명님·재웅 파일과 `Scripts/Settlement/Nest/`가 변경되지 않았다(diff로 확인). `03_Settlement.unity`의 기존 오브젝트는 "수정 가능한 범위"에 적은 것만 바뀌었다.
  14. **(5-0) 판매 문구:** 상점 화면의 카테고리 버튼이 "판매"이고, 화면에 보이는 문구(씬 텍스트, `ShopView_TEMP`, `ShopSceneSetup_TEMP`)에 "매입"이 남아 있지 않다(검색으로 확인). 판매 흐름(선택 후 [판매]로 1개 판매)은 그대로 동작한다.
  15. **(5-0) 구입 행 확대와 좌클릭 구매:** 구입 행에 [구매] 버튼이 없다. 마우스를 올리면 그 행이 `hoverScale`만큼 커지고 벗어나면 원래 크기로 돌아온다. 좌클릭 한 번에 1개가 구매되고(도토리 차감, 인벤토리 반영, 두더지 "보는 눈이 있는걸?"), 우클릭과 가운데 클릭은 반응이 없다.
  16. **(5-0) 연속 구매와 경계:** 구매 후 마우스가 행 위에 있으면 확대가 유지되어 연속으로 좌클릭할 수 있다. 행 경계에서 확대가 깜빡이지 않는다. 품절·도토리 부족·가방 가득 행도 올리면 커지고 좌클릭 시 기존 대사(가방 가득이면 시스템 메시지 포함)가 나온다. 마우스 휠로 목록이 스크롤된다. 판매 목록 행은 확대되지 않는다.
  17. **(5-0) 디버그 패널 열기/닫기:** F1로 열리고 F1, Esc, [닫기]로 닫힌다. 열려 있는 동안 이동과 E 상호작용이 막히고 닫으면 풀린다. 여러 번 열고 닫아도 `TownInputLock.IsLocked`가 닫힌 뒤 false다. 상점이 열려 있을 때도 F1로 열 수 있고 이때 Esc는 디버그 패널만 닫으며(상점은 그대로), 한 번 더 누르면 상점이 닫힌다.
  18. **(5-0) 도토리 추가:** [+10], [+100], [+1000]이 `IInventory.Acorns`를 정확히 그만큼 늘리고, 상점과 인벤토리(I 키)의 도토리 표시가 갱신된다. [0으로]를 누르면 도토리가 0이 되고 이 상태에서 구매하면 두더지가 "너 도토리가 부족한 것 같은데?"라고 한다.
  19. **(5-0) 아이템 추가:** 목록에 `Data/Items/`와 `Data/Shop/`의 모든 `ItemData`가 있다(개수를 에셋 개수와 대조해 보고서에 적는다). [+1]을 누르면 가방에 들어가 I 키 인벤토리와 상점 판매 목록에 나타난다. 가방이 가득하면 패널 상태 줄에 "가방 공간 없음"이 보이고 오류가 없다. [주머니]는 볼주머니가 비어 있을 때만 넣어지고 차 있으면 상태 줄로 알린다. Editor 메뉴를 다시 실행해도 목록이 중복되지 않는다.
  20. **(5-0) 보호와 구조:** `Debug.isDebugBuild`가 false이면 디버그 패널이 비활성화된다(코드로 확인). 디버그 패널이 `PlayerInventory`·`GridInventory`를 직접 참조하지 않는다. 5-0 변경이 판매 거래 규칙, 대사 문구, 재고, 가격 계산을 바꾸지 않았다(변경 파일 목록과 diff로 확인).
- 검증 방법:
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고 위 항목을 실제로 조작해 결과(화면, 콘솔 로그, 수치)를 보고서에 붙인다. 팝업·이정표 문구는 화면에 나온 그대로 적는다.
  - **CLI 컴파일만으로 동작 검증을 보고하지 않는다.**

## SM 결정이 필요한 항목
- 코드 변경은 없다. 보고서의 "외부에서 연결해야 할 참조"에 아래를 적는다(병현이 SM에게 전달한다).
  - **2주차 W2-2(`01_Nest` 씬 상호작용)와 범위가 겹친다.** 이 단계는 둥지 내부를 `03_Settlement` 안에 만든다.
  - `OnSleepRequested`를 `GameManager`에 연결하는 방법과 단계 흐름: 지금 `GameManager`는 `Sleep`/`MorningNest`가 TODO이고 저녁 정리에서 곧바로 다음 날 약탈로 넘어간다. 취침 후 "다시 둥지에서 시작"하려면 단계 흐름 정의가 필요하다. `TownDayLoop_TEMP`는 그때 지운다.
  - `OnRaidZoneSelected`의 구역 id를 약탈 씬(`02_HouseRaid`)에 전달하는 방법(`Scripts/Core/` 영역이므로 SM 승인 필요).

## 에셋(모델·텍스처·머티리얼) 처리
- 모든 오브젝트는 Unity 기본 프리미티브와 기본 UI 요소로 만들고 이름에 TEMP를 표시한다. 외형은 로직 오브젝트의 자식으로 분리해 나중에 교체할 수 있게 한다.
- 문구(팝업 문구, 구역 이름·등급), 시간 값(암전), 반지름은 코드가 아니라 에셋과 인스펙터 필드에 둔다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 1주차 Step 5(둥지 취침과 이정표: 약탈 구역 선택) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #61 본문과 최신 댓글
- Docs/Handoffs/week1-byeonghyeon-step5-nest-signpost.md
- Docs/Handoffs/week1-dev-roadmap.md ("병현 마을·상점 설계 결정")
- Docs/Handoffs/week1-byeonghyeon-step3-town-foundation.md, week1-byeonghyeon-step4-shop.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- 시작 조건: Step 4(Issue #59)가 반영되어 있어야 한다(03_Settlement.unity 에 ShopController 와 EventSystem 이 있고 Scripts/Settlement/Shop/ 이 있음). 없으면 작업하지 말고 Issue #61 에 보고한다.
- Packages/manifest.json, packages-lock.json, Assets/Settings, ProjectSettings 의 로컬 변경분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- [먼저, 5-0 — 별도 커밋] 상점 후속 수정과 디버그 패널:
  - 상점 화면의 [매입] 문구를 [판매]로 바꾼다(씬 텍스트, ShopView_TEMP, Editor/ShopSceneSetup_TEMP. 코드 식별자 ShopCategory.Sell 은 유지). 판매 흐름(선택 후 [판매]로 1개)은 그대로.
  - 구입 행의 hover [구매] 버튼과 이미지 단독 클릭 구매를 없앤다. 구입 행에 마우스를 올리면 그 행의 내용(이미지·이름·가격)이 hoverScale(기본 1.15)만큼 커지고(짧게 부드럽게 0.1초, unscaledDeltaTime) 벗어나면 돌아온다. 좌클릭(PointerEventData.InputButton.Left)만 1개 구매, 우클릭/가운데 클릭은 무시. 품절·도토리 부족·가방 가득 행도 커지고 좌클릭 시 기존 대사/메시지. 확대는 행의 보이는 자식 요소에만 적용하고 클릭 영역은 원래 크기 유지(경계 깜빡임 방지). 구매 후 목록이 갱신돼도 마우스가 행 위에 있으면 확대 유지(연속 구매). 휠 스크롤 유지(EventTrigger 금지). 판매 목록 행은 확대하지 않는다. IShopView/ShopRowData 주석을 새 동작에 맞게 고치고 BuyClicked(int) 시그니처는 유지.
  - DebugPanel_TEMP(Scripts/Settlement/DebugTools/): F1 로 열기/닫기(F1, Esc, [닫기]), 열려 있는 동안 TownInputLock 정확히 한 번씩. 상점/이정표가 열려 있어도 열 수 있고 이때 Esc 는 디버그 패널을 먼저 닫는다(상점 Esc 처리는 디버그 패널이 열려 있으면 무시). 도토리: 현재 값 표시, [+10] [+100] [+1000] 은 IInventory.AddAcorns, [0으로] 는 SpendAcorns(Acorns). 아이템: 스크롤 목록(이름, 카테고리, 원가, [+1]=TryAdd, [주머니]=볼주머니가 비었을 때만 TrySetPouch). 가방이 가득하면 패널 상태 줄에 "가방 공간 없음"(상점 시스템 메시지 아님). 목록은 ItemData[] items 인스펙터 필드이고 Editor 메뉴 NutNut > Town > Setup Debug Panel (TEMP) 가 Data/Items 와 Data/Shop 의 모든 ItemData 를 채운다(재실행해도 중복 없음, 런타임에 AssetDatabase 금지). InventoryProvider.Current(IInventory)만 사용하고 PlayerInventory/GridInventory 참조 금지, 인벤토리가 없으면 상태 줄로 알림. Awake 에서 Debug.isDebugBuild 가 false 면 비활성화. DebugCanvas_TEMP(Overlay, 다른 캔버스보다 위). 기존 G 키 지급은 유지. 아이템 추가·도토리 추가 외 기능으로 키우지 않는다. 판매 거래 규칙, 두더지 대사, 재고, 가격 계산은 바꾸지 않는다.
- 03_Settlement.unity 에 NestInterior_TEMP(마을 땅 30x30m 바깥, 예: 월드 (0,0,60)): 둥근 바닥(반지름 약 6m), 원형 벽(높이 약 1.5m, 충돌체, 카메라에 가려지면 낮추고 보고), 지붕 Roof_TEMP(충돌체 없음), 침대 Bed_TEMP 와 창고 Storage_TEMP 를 방 중심을 사이에 두고 서로 마주 보게 배치(forward 가 서로를 향함, 한 직선 위, 5m 이상, 정면 표시용 작은 자식 큐브), NestSpawn(침대 근처), InteractPoint_Bed(라벨 Sleep)와 InteractPoint_NestExit(라벨 Exit) 각각 TownInteractable + SphereCollider(Is Trigger, 반지름 1.5). 창고에는 상호작용을 붙이지 않는다.
- RoofHideZone_TEMP(MonoBehaviour: playerRef, roof, zoneCenter, radius): 플레이어 XZ 거리가 반지름 안이면 지붕 비활성, 밖이면 활성.
- Scripts/Settlement/NestRoom/ (전역 네임스페이스): NestRoomController(EnterNest/ExitNest, IsInsideNest, 디버그 N 키 토글 — TownInputLock 이 잠겨 있으면 무시, 마을 InteractPoint_Nest 의 E 로 진입, InteractPoint_NestExit 의 E 로 복귀. 복귀 위치 NestReturnPoint 는 마을 InteractPoint_Nest 바로 앞 땅 위, 지금 배치 기준 (-6,0,-1) 근처, 실제 값은 씬에서 읽는다), NestSleepController(InteractPoint_Bed 의 E → 확인 팝업 "잘까요?" [자기][취소] → 잠금 유지한 채 암전(알파 0→1, 기본 0.4초) → 유지 0.3초 → event Action OnSleepRequested → 플레이어를 NestSpawn 으로 이동 → 암전 해제(1→0, 0.4초) → 잠금 해제. 팝업 중에도 TownInputLock. 취소/Esc 는 닫기만. 중복 실행 방지. 시간 값은 인스펙터), TownDayLoop_TEMP(OnSleepRequested 를 받아 SettlementShop.SetDay(Day+1) 호출 + 로그. 통합 시 SM 이 GameManager 로 대체하고 이것을 지운다).
- 기존 코드에 작은 추가만 허용: TownPlayerTemp.Teleport(Vector3, Quaternion)(CharacterController 를 잠시 끄고 위치 변경 후 켜고 낙하 속도 0), TownCamera.Snap()(보간 없이 대상으로 순간 이동). 기존 동작은 바꾸지 않는다.
- SleepCanvas_TEMP(확인 팝업과 최상단 암전 이미지, 암전 이미지는 투명할 때 입력을 막지 않음 raycastTarget 끔). Step 4 의 EventSystem 사용.
- Scripts/Settlement/Signpost/: RaidZoneData(ScriptableObject: id, displayName, RaidDifficulty{Easy 쉬움/Normal 보통/Hard 어려움}, RaidProfit{Low 낮음/Normal 보통/High 높음}, unlocked, 한글 라벨 도우미), RaidSignpostController(구역 목록, 뷰, 이정표 TownInteractable 인스펙터 참조. E 또는 디버그 M 키로 열기, M/Esc/[닫기]로 닫기, Lock/Unlock 정확히 한 번씩, event Action<string> OnRaidZoneSelected), IRaidSignpostView + RaidSignpostView_TEMP(UGUI 간이 구현, UnityEngine.UI 는 뷰에서만).
  화면: 제목 "약탈 구역", 구역 4줄, [출발] [닫기]. 해금(가정집)은 이름, "난이도 쉬움", "수익 낮음" 표시하고 선택 가능. 잠금 구역은 이름·난이도·수익을 보여주지 않고 "잠금"만 회색으로 표시, 눌러도 반응 없음. 선택해야 [출발] 활성. [출발] → OnRaidZoneSelected(id) 한 번 + 로그 "[Signpost] Raid zone selected: house_01" + 화면 닫힘. 다른 동작(씬 전환 등) 없음. 개통 비용은 만들지 않는다.
- Data/Signpost/: RaidZone_House(house_01, 가정집, 쉬움, 낮음, 해금), RaidZone_Shop(shop_01, 상점, 보통, 보통, 잠금), RaidZone_Antique(antique_01, 골동품 상점, 어려움, 높음, 잠금), RaidZone_Mansion(mansion_01, 화려한 집, 어려움, 높음, 잠금).
- 마을에 RaidSignpost_TEMP(막대+판자 프리미티브)를 PlayerSpawn 근처 빈 땅(예: (-4,0,-2))에 두고 앞에 InteractPoint_Signpost(TownInteractable 라벨 Raid, SphereCollider Is Trigger 반지름 1.5). 건물·PlayerSpawn 과 겹치지 않게.

[범위 밖]
- GameManager 연동, 단계 흐름 구현, 씬 전환(SceneManager.LoadScene 금지), 선택 구역을 약탈 씬으로 전달
- 창고 기능, 취침 이벤트, 둥지 업그레이드, 월세, 개통 비용, 난이도·수익의 실제 효과
- 01_Nest.unity 수정, Scripts/Settlement/Nest/ 와 Data/Nest/(2주차 소유 폴더)
- 재웅 플레이어 코드, Scripts/Core, ProjectSettings, Packages, 공용 inputactions, 총명 파일/프리팹 변경
- 위에 적은 Snap()/Teleport() 추가 외의 Scripts/Settlement/Town 동작 변경
- 실제 모델·텍스처·사운드, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 완료 기준 1~20 통과. 5-0(14~20): 화면에 "매입" 문구 없음·판매 흐름 유지 / 구입 행 확대·좌클릭 구매·우클릭 무시·연속 구매·경계 깜빡임 없음·휠 스크롤·판매 행 불변 / F1 열기·닫기·잠금 누수 없음·Esc 순서 / 도토리 +10 +100 +1000 0으로 / 아이템 목록이 에셋 개수와 일치·[+1]·[주머니]·중복 없음 / isDebugBuild 보호·직접 참조 없음·거래 규칙 불변. 나머지(1~13): 오류·경고 없음 / 둥지 내부 구성과 마주 보기(Dot 값 보고) / 안에서 지붕 숨김·밖에서 보임 / N·E 이동과 카메라 Snap / 잠금 중 N 무시 / 취침 정상 흐름(Day 정확히 +1, 잠금 해제) / 취소·연타·3회 반복 / 창고 상호작용 없음 / 이정표 열기·닫기와 잠금 누수 없음 / 구역 표시(해금은 정보, 잠금은 '잠금'만) / [출발] 이벤트 한 번 / Step 3·4 회귀 / 금지 API·소유 범위 확인
- 03_Settlement.unity 를 에디터에서 Play 하고 실제로 조작한 결과(화면 문구 그대로, 콘솔, 수치)를 보고서에 첨부. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- 5-0 을 먼저 끝내고 별도 커밋으로 남긴다. 보고서에도 5-0 과 나머지(둥지·이정표)를 나눠 적는다. 5-0 이 끝나면 Issue #61 에 짧게 알린 뒤 이어서 진행한다.
- dev/Nest 커밋·push (develop/main 에 직접 push 금지)
- PR 은 develop 대상.
- 완료 후 result-template.md 양식 보고서를 Issue #61 댓글에 올림. 미검증 항목 명시.
- 외부 연결 참조를 보고서에 기록: 2주차 W2-2(01_Nest)와 범위 중복, OnSleepRequested 를 GameManager 에 연결하는 방법과 단계 흐름(SM), OnRaidZoneSelected 의 구역 id 전달(SM, Core), TownDayLoop_TEMP 제거 시점.
```
