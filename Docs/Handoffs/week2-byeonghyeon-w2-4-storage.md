# 작업 지시서 (Kiro → Codex) — 병현 2주차 W2-4: 창고 그리드와 화면, 클릭 이동

## Issue 번호 / 목표
- Issue: #83
- 목표: 둥지의 **창고**를 실제로 쓸 수 있게 한다. **가로 10칸 그리드 창고**(기본 5행, 창고 확장 1단계마다 2행 추가, 최대 9행)를 만들고, 창고 화면에서 **클릭으로 가방과 창고 사이에 물건을 넣고 뺄 수 있게** 한다. 드래그 이동은 W2-5다.
  - 창고 화면: 위에 창고 그리드, 아래에 가방. 최대로 확장해도(9행) 한 화면에 다 보이고 스크롤이 필요 없다.
  - 창고의 기본 크기는 **10 × 5**다. 가방은 **총명의 설계를 그대로 쓴다**(가로 5칸 고정, 세로는 가방마다 다름). 가방 크기를 바꾸지 않는다(총명 담당, 병현이 총명에게 전달함).
- **강화 연출 조정(W2-3 후속, 작은 수정):** 업그레이드 구매에 성공하면 강화창(개조 화면)이 닫히고, **1초 멈춘 뒤** 연기가 피어오르게 한다(아래 "3. 강화 연출 조정").
- 창고 그리드는 총명의 `GridInventory`와 **별개의 독립 구현**이다. 총명의 그리드가 개편되면 쉽게 갈아 끼울 수 있도록 **인터페이스 뒤에 두고**, 화면과 컨트롤러는 인터페이스만 쓴다.
- 이 단계에서 창고 보관의 효과(약탈 방어 등)는 만들지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영). **W2-1(Issue #46), W2-2, W2-3이 병합된 뒤에 시작한다.**

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/Nest/Storage/` (신규): 창고 그리드, 인터페이스, 화면, 컨트롤러, 에디터 셋업 메뉴
  - `Scripts/Settlement/Nest/Renovation/NestAppearanceController.cs` (**"3. 강화 연출 조정"의 작은 수정만 허용**)
  - 그 외 `Scripts/Settlement/Nest/Renovation/`, W2-1 파일, `Scripts/Settlement/NestRoom/`은 **읽기만** 한다.
- 데이터: 없음(문구는 인스펙터 필드). W2-1의 `storage_expand` 에셋은 읽기만 한다.
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가: `InteractPoint_Storage`(`Storage_TEMP`의 자식), `StorageCanvas_TEMP`와 창고 화면, `StorageController`
  - 기존 오브젝트는 수정·삭제하지 않는다. 임시 인벤토리 `PlayerInventory_TEMP`와 총명의 `PlayerInventory.cs`, 프리팹도 건드리지 않는다.
- 프리팹: 새로 만들지 않는다.

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Scripts/Core/Inventory/IInventory.cs`: `CanAdd`, `TryAdd`, `Remove`, `GetItems`, `OnInventoryChanged`
  - `Scripts/Core/Items/ItemData.cs`: `iconSize`(여러 칸 물건), `icon`, `displayName`
- 선행 작업(의존): W2-1(`NestStateProvider`, `NestUpgradeData`, `NestUpgradeIds.StorageExpand`), W2-3(`Storage_TEMP`의 새 계층: 크기 1인 루트 + `Visuals`), Step 3(`TownInputLock`, `TownInteractable`), Step 5(F1 디버그 패널)
- 가방은 `InventoryProvider.Current`(`IInventory`)로만 접근한다. `PlayerInventory`·`GridInventory`를 직접 참조하지 않는다.
- 규칙: `AGENTS.md` 6장. 씬 전환 금지.
- **알려진 한계(의도된 것):** `IInventory`는 가방 칸 위치를 알려주지 않고 `GetItems()` 목록만 준다. 그래서 창고 화면 아래의 가방은 **가방 열 수에 맞춰 자동 배치해 보여주는 표시**이며, 총명의 실제 가방 칸 위치와 다를 수 있다. 가방의 열 수는 총명 코드(`BagData.ColumnCount`, 현재 5)에 맞추되 **그 코드를 참조하지 않고** `StorageController`의 인스펙터 값 `bagColumns`(기본 5)로 둔다. 총명이 가방 가로를 바꾸면 이 값만 바꾼다. 가방 크기는 이 단계에서 바꾸지 않는다.
- **가방 아이템:** 총명의 가방 개편(PR #87)으로 장착한 가방도 `GetItems()` 목록에 아이템으로 들어 있고, 장착 중인 마지막 가방은 `IInventory.Remove`가 거부한다. 목록에서 숨기지 않고 보여주되, 옮기려 하면 "옮길 수 없어."만 띄우고 아무것도 바꾸지 않는다(아래 이동 규칙).

## 구현 범위

### 해야 할 것

#### 1. 창고 그리드 — `Scripts/Settlement/Nest/Storage/`
- `StoredItem` (구조체): `ItemData item`, `Vector2Int origin`(왼쪽 위 칸, 열 x와 행 y).
- `IStorageContainer` (인터페이스): 화면과 컨트롤러는 이것만 안다.
  - `int Columns`, `int Rows`, `IReadOnlyList<StoredItem> Items`
  - `bool CanPlace(ItemData item, Vector2Int origin)`: 범위 안이고 `item.iconSize`가 차지하는 칸이 모두 비어 있으면 true
  - `bool CanAdd(ItemData item)`, `bool TryAdd(ItemData item)`: 왼쪽 위부터 가로로 훑어 처음 들어가는 자리에 자동 배치
  - `bool TryPlace(ItemData item, Vector2Int origin)`: 지정한 칸에 배치
  - `bool RemoveAt(Vector2Int cell)`: 그 칸을 차지한 물건 하나를 꺼냄(물건의 어느 칸이든 가능). `bool Remove(ItemData item)`: 같은 `ItemData` 하나를 꺼냄(위쪽·왼쪽 우선)
  - `event Action OnChanged`: 성공한 변경 뒤에만 발생
- `NestStorage` (일반 C# 클래스, `IStorageContainer` 구현): 가로 **10칸 고정**. 행 수는 `BaseRows`(5) + 추가 행. `SetExtraRows(int)`로 추가 행만 늘린다(줄이지 않는다, 기존 물건 위치는 그대로). 물건은 `iconSize` 크기의 칸을 차지하며 회전은 없다. 겹침·범위 밖 배치는 거부한다.
- `NestStorageProvider` (정적 클래스, 네임스페이스 없음): `IStorageContainer Current`를 제공한다. 첫 접근 때 만들고 `SubsystemRegistration`에서 초기화한다(`NestStateProvider`와 같은 방식). 씬을 다시 로드해도 내용은 유지되고 Play를 다시 시작하면 비워진다. `MonoBehaviour`/`DontDestroyOnLoad`를 쓰지 않는다. 열 수 `Columns`와 `BaseRows`는 이 클래스의 상수로 둔다.
- 행 수 반영: `StorageController`가 `NestUpgradeData`(창고 확장 에셋, 인스펙터 참조)와 `NestStateProvider.Current`의 레벨로 `ApplyExtraRows((int)upgrade.GetEffect(level))`을 `OnEnable`, 화면을 열 때, `OnUpgradeLevelChanged`(id가 `storage_expand`)마다 호출한다. `ApplyExtraRows`는 `NestStorageProvider`가 노출하는 작은 정적 메서드다. 결과 행 수는 레벨 0/1/2에서 5/7/9다. 컨트롤러는 `NestStorage`가 아니라 `IStorageContainer`로 받는다.

#### 2. 창고 화면 — `StorageController` + `IStorageView` + `StorageView_TEMP` (UGUI는 뷰에서만)
- **열기:** `InteractPoint_Storage`의 E, 또는 디버그 **V 키**(`Keyboard.current.vKey`). **닫기:** V, Esc, [닫기]. 열릴 때 `TownInputLock.Lock()`, 닫힐 때 `Unlock()`을 정확히 한 번씩(누수 없음). 다른 화면 때문에 이미 잠겨 있으면 V로 열지 않는다. 디버그 패널(F1)이 열려 있으면 Esc는 디버그 패널이 먼저 처리한다.
- `InteractPoint_Storage`: `Storage_TEMP` **루트의 자식**(앞쪽 약 1.8m, `Visuals`의 자식이 아니다), `TownInteractable`(라벨 `Storage`), `SphereCollider`(Is Trigger, 반지름 1.5), `interactRadius` 1.5 명시. 창고가 커져도 지점은 커지지 않고, 창고 0~2단계 모두에서 플레이어가 닿을 수 있어야 한다.
- **화면(`StorageCanvas_TEMP`, Screen Space Overlay, `CanvasScaler` 1920×1080, 상점과 같은 폰트와 패널 스타일):**
  - 위쪽에 **창고** 그리드(제목 "창고"), 아래쪽에 **가방** 그리드(제목 "가방"), 오른쪽 위에 [닫기]. 칸은 고정 크기 정사각형이며 크기는 **9행 창고와 가방(기본 3행 이상)이 1920×1080에 함께 들어가도록** 정한다(12행 이상 + 제목·여백). 창고 그리드에는 스크롤을 쓰지 않는다. 행이 5/7/9로 늘어나면 창고 영역이 아래로 자라고 가방 영역은 그 아래에 따라 내려간다(9행에서도 두 그리드가 모두 보인다).
  - 빈 칸은 테두리 있는 어두운 사각형이다. 물건은 `iconSize`만큼 칸을 덮는 사각형 하나로 그린다(`ItemData.icon`이 있으면 이미지, 없으면 이름이 적힌 임시 색 사각형).
  - **가방 표시:** `IInventory.GetItems()`를 순서대로 `bagColumns`(기본 5)열 규칙(창고와 같은 자동 배치)으로 배치해 그린다. 가방이 비어도 3행 크기의 영역을 보여주고, 물건이 많으면 필요한 행만큼 늘린다. 화면 높이를 넘으면 가방 영역에 한해 스크롤을 허용한다(창고 그리드는 스크롤 금지). 가방 그리드는 창고 그리드 아래에 가로 가운데 또는 왼쪽 정렬로 둔다. 볼주머니는 표시하지 않고 이동하지도 않는다. `OnInventoryChanged`와 `IStorageContainer.OnChanged`로 갱신한다.
- **조작(좌클릭만, 우클릭·가운데 클릭은 반응 없음):**
  - 가방의 물건을 **클릭** → 창고에 자동 배치로 1개 이동.
  - 창고의 물건을 **클릭** → 가방에 1개 이동(`IInventory.TryAdd`).
  - 드래그는 이 단계에 없다(W2-5). 물건을 눌러 끌어도 클릭 이동만 일어나거나 무시되어야 하고 오류가 없다.
- **이동 규칙(전부 성공하거나 아무것도 바뀌지 않는다, 물건이 사라지거나 복제되지 않는다):**
  - 가방 → 창고: 먼저 창고에 놓을 수 있는지 확인 → 창고에 넣기 → `IInventory.Remove(item)`. `Remove`가 `false`를 돌려주면(장착 중인 마지막 가방 아이템 등) 창고에 넣은 것을 되돌리고 아무것도 바꾸지 않으며 "옮길 수 없어."를 띄운다.
  - 창고 → 가방: 먼저 `IInventory.CanAdd(item)` 확인 → `IInventory.TryAdd(item)` → 창고에서 꺼내기. 꺼내기가 예상 밖으로 실패하면 가방에 넣은 것을 `Remove`로 되돌린다.
- **상태 줄(화면 안의 문구, 병현 말투, 약 2초 뒤 사라짐, 시스템 토스트 아님). 문구는 `StorageController`의 인스펙터 문자열 필드(초안):**
  - 창고에 들어갈 자리가 없을 때: "창고가 가득 찼어."
  - 가방에 들어갈 자리가 없을 때: "가방이 가득 찼어."
  - 옮길 수 없는 물건(`IInventory.Remove`가 거부하는 장착 중인 마지막 가방 아이템 등)을 눌렀을 때: "옮길 수 없어."
  - 성공했을 때는 문구 없이 목록만 바뀐다.
- 씬 구성은 Editor 메뉴(`NutNut > Town > Setup Storage (TEMP)`)로 만든다. 여러 번 실행해도 결과가 같다.

#### 3. 강화 연출 조정 (W2-3 후속, `NestAppearanceController`만 수정)
- 업그레이드 구매 성공 뒤의 연출 순서를 이렇게 만든다(W2-3의 `closeScreenOnUpgrade`가 켜져 있고 개조 화면이 열려 있던 경우):
  1. 구매 성공 대사를 `closeDelay`(W2-2·W2-3의 값, 기본 0.5초) 동안 보여준다(W2-3과 같다).
  2. **강화창(개조 화면)이 닫힌다.**
  3. **1초 멈춘다.** 새 인스펙터 값 `smokeDelayAfterClose`(기본 1.0초, 최소 0). 이 1초 동안 연기도 크기 변화도 일어나지 않는다.
  4. 연기가 피어오른다.
  5. `scaleDelay`(0.25초) 뒤 크기가 바뀐다(W2-3과 같다).
- **멈춤 동안 플레이어 조작은 잠긴다.** `NestAppearanceController`가 위 연출을 시작할 때(레벨 변경을 받은 즉시) `TownInputLock.Lock()`을 한 번 걸고, 크기가 바뀐 직후(연출 끝) 정확히 한 번 `Unlock()`한다. 개조 화면이 열려 있는 동안은 화면의 잠금과 겹쳐 count가 2가 되는 것이 정상이다. 연출 중 재구매 등으로 연출이 다시 시작돼도 잠금은 한 번만 걸린다. `OnDisable`·파괴 때 걸려 있으면 푼다(누수 없음).
- 개조 화면을 닫지 않는 설정(`closeScreenOnUpgrade` 꺼짐)이면 기존처럼 지연도 잠금도 없이 바로 연기를 시작한다.
- 씬 로드와 `TEMP: Set Levels`에서는 이 연출(지연, 잠금)이 없다.
- `RenovationController`는 바꾸지 않는다(닫는 시점은 W2-3 그대로). 새 값은 인스펙터 필드이고 문구·시간은 코드에 박지 않는다.

### 하지 말아야 할 것 (범위 밖)
- 드래그 이동, 창고 안 재배치, 물건 회전, 정렬·자동 정리(W2-5 또는 하지 않음)
- 창고 보관 효과(약탈 방어, 시세 대기), 저장·불러오기, 월세
- 총명의 `GridInventory`·`PlayerInventory.cs`·인벤토리 UI·프리팹 변경, `IInventory` 변경, `Scripts/Core/` 수정
- 업그레이드 구매 화면·외형 변경(W2-2, W2-3. 위 "3. 강화 연출 조정" 제외), 취침 이벤트, `GameManager` 연동, `01_Nest.unity`
- `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **열기/닫기:** `InteractPoint_Storage`에서 E로 열리고 V 키로도 열린다. V·Esc·[닫기]로 닫힌다. 열려 있는 동안 이동과 E가 막히고, 여러 번 열고 닫은 뒤 `TownInputLock.IsLocked`가 false다. 다른 화면이 열려 있으면 V로 열리지 않는다.
  3. **크기별 행 수:** 업그레이드 레벨 0/1/2에서 창고 그리드가 10열 × 5/7/9행이다(레벨은 W2-2의 개조 화면에서 실제 구매로 올린다). 세 경우 모두 1920×1080에서 창고와 가방이 스크롤 없이 한 화면에 다 보인다(창고 그리드에 `ScrollRect`가 없다. 칸 사각형의 화면 좌표로 확인해 보고서에 적는다).
  4. **가방 표시:** 가방 표시가 `bagColumns`(5)열이고 가방이 비어도 3행 영역이 보인다. `PlayerInventory_TEMP`, 총명의 `PlayerInventory.cs`·`BagData.cs`·프리팹은 변경되지 않았다(diff로 확인).
  5. **클릭 이동(자동 배치):** F1 패널로 가방에 물건을 넣고 클릭하면 1개씩 창고의 왼쪽 위부터 가로로 채워진다. `iconSize`가 1×1이 아닌 물건은 정확한 칸 수를 차지하고 겹치지 않는다. 가방과 창고의 총 개수는 이동 전후 같다(물건이 사라지거나 복제되지 않는다).
  6. **창고 → 가방:** 창고 물건을 클릭하면 가방으로 1개 돌아오고, 개수가 보존된다.
  7. **가득 찬 경우:** 창고가 가득이면 가방 물건을 눌러도 "창고가 가득 찼어."가 뜨고 아무것도 변하지 않는다. 가방이 가득이면 창고 물건을 눌러도 "가방이 가득 찼어."가 뜨고 아무것도 변하지 않는다(가방 가득은 F1 패널로 채워 만든다). 장착 중인 가방 아이템(목록에 보인다)을 눌러도 "옮길 수 없어."가 뜨고 가방·창고 모두 변하지 않는다(창고에 임시로 넣었다가 되돌려도 창고 내용은 최종적으로 이전과 같다).
  8. **입력 구분:** 우클릭·가운데 클릭은 반응이 없다. 드래그 동작에서도 오류가 없다.
  9. **행 확장:** 창고에 물건을 둔 상태로 창고 확장을 구매하면 행이 늘어나고 기존 물건의 위치는 그대로다.
  10. **상태 유지:** Play 중 `03_Settlement`를 다시 로드(MCP)해도 창고 내용이 유지된다. Play를 다시 시작하면 비어 있다.
  11. **교체 가능성:** `StorageController`, `StorageView_TEMP`가 `NestStorage` 구현 클래스를 직접 참조하지 않고 `IStorageContainer`만 쓴다(검색으로 확인). 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`·`GridInventory` 직접 참조가 없다. `UnityEngine.UI`는 뷰 파일에만 있다.
  12. **연결 유지:** 창고가 0~2단계로 커져도 `InteractPoint_Storage` 크기는 1이고 닿을 수 있다. W2-2의 개조 화면, 취침, 이동이 그대로 동작한다. W2-1·W2-2 파일, `NestAppearanceController.cs` 외의 W2-3 파일, 총명·재웅 파일이 변경되지 않았다(diff로 확인).
  13. **강화 연출:** 구매 성공 → 대사 `closeDelay` 뒤 화면이 닫히고 → 화면이 닫힌 시점으로부터 `smokeDelayAfterClose`(1.0초, 로그 시각 차이로 확인) 뒤 연기가 시작되고 → `scaleDelay`(0.25초) 뒤 크기가 바뀐다. 그 사이(화면이 닫히고 크기가 바뀔 때까지) 이동과 E가 막혀 있고 크기가 바뀐 직후 풀린다(`TownInputLock.IsLocked`와 count로 확인). `closeScreenOnUpgrade`를 끄면 지연·잠금 없이 바로 연기가 나온다. 연속 구매로 연출이 다시 시작돼도 잠금 count가 최종적으로 0이다(누수·중복 해제 없음). 씬 재로드와 `TEMP: Set Levels`에서는 지연·잠금·연기가 없다. 실패 구매는 화면도 닫지 않고 연출도 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, F1 디버그 패널로 물건과 도토리·재료를 넣어 위 항목을 실제로 조작한다(씬 변경은 저장하지 않는다). 상태 줄 문구는 화면에 나온 그대로 적고, 칸 좌표·개수는 MCP로 읽은 값을 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (창고는 병현이 마을 범위로 이번 주에 구현하기로 했다. 가방 크기는 총명이 정하며 이 단계는 바꾸지 않는다(가로 5칸, 병현이 총명에게 전달함). 총명의 그리드와 합칠 때는 `IStorageContainer`를 구현한 클래스로 `NestStorageProvider`가 만드는 대상을 바꾼다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. UGUI 기본 요소로 만든다. 이름에 TEMP를 표시한다(`StorageView_TEMP`, `StorageCanvas_TEMP`). 아이콘이 없는 물건은 이름이 적힌 임시 색 사각형으로 그린다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 2주차 W2-4(창고 그리드와 화면, 클릭 이동) 작업을 진행해줘. W2-1(Issue #46), W2-2, W2-3이 develop 에 병합된 뒤에 시작한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #83 본문과 최신 댓글
- Docs/Handoffs/week2-byeonghyeon-w2-4-storage.md
- Docs/Handoffs/week2-byeonghyeon-w2-1-nest-upgrade.md, week2-byeonghyeon-w2-3-appearance.md, week2-dev-roadmap.md
- 참고 구현: Scripts/Settlement/Shop/(ShopView_TEMP 의 UGUI 구성, 입력 잠금, Esc 처리), Scripts/Core/Inventory/IInventory.cs, Scripts/Core/Items/ItemData.cs(iconSize)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Settlement/Nest/Storage/: StoredItem(item, origin), IStorageContainer(Columns, Rows, Items, CanPlace, CanAdd, TryAdd(자동 배치: 왼쪽 위부터 가로로 처음 들어가는 자리), TryPlace(origin), RemoveAt(cell), Remove(item), OnChanged), NestStorage(가로 10칸 고정, BaseRows 5 + 추가 행, SetExtraRows 는 늘리기만, iconSize 만큼 칸 차지, 회전 없음, 겹침·범위 밖 거부), NestStorageProvider(정적, SubsystemRegistration 초기화, Current 는 IStorageContainer, ApplyExtraRows 정적 메서드, Columns·BaseRows 상수). 총명의 GridInventory 와 별개의 독립 구현이고 화면·컨트롤러는 IStorageContainer 만 쓴다(나중에 총명 그리드로 교체하기 쉽게).
- 행 수: StorageController 가 창고 확장 NestUpgradeData(인스펙터 참조)와 NestStateProvider 레벨로 OnEnable·열 때·OnUpgradeLevelChanged(storage_expand)마다 추가 행 = (int)GetEffect(level) 적용 → 레벨 0/1/2 에서 5/7/9행.
- 창고 화면(StorageController + IStorageView + StorageView_TEMP, UGUI 는 뷰에서만, StorageCanvas_TEMP): 위에 창고 그리드, 아래에 가방, 오른쪽 위 [닫기]. 열기 InteractPoint_Storage(Storage_TEMP 루트의 자식, 크기 1, interactRadius 1.5)의 E 또는 V 키, 닫기 V·Esc·[닫기], TownInputLock Lock/Unlock 정확히 한 번씩, 다른 화면이 잠그고 있으면 V 로 열지 않음, F1 패널이 열려 있으면 Esc 는 패널이 먼저. 9행 창고(10열) + 가방(기본 3행 이상)이 1920×1080 에 스크롤 없이 한 화면에 들어가는 고정 칸 크기. 창고 그리드에 ScrollRect 금지. 가방은 GetItems() 를 순서대로 StorageController 인스펙터 값 bagColumns(기본 5, 총명의 BagData.ColumnCount 에 맞춤. 총명 코드는 참조하지 않는다)열 규칙으로 자동 배치해 표시(비어도 3행 영역, 많으면 필요한 만큼 늘리고 화면을 넘으면 가방 영역만 스크롤, 볼주머니 제외).
- 가방 크기는 총명 설계(가로 5칸 고정) 그대로 쓰고 바꾸지 않는다. PlayerInventory_TEMP, PlayerInventory.cs, BagData.cs, 프리팹을 수정하지 않는다. 장착 중인 가방도 GetItems() 목록에 아이템으로 보이고 마지막 장착 가방은 IInventory.Remove 가 거부한다: 목록에서 숨기지 말고, 옮기려 하면 "옮길 수 없어."만 띄우고 무변화.
- 조작(좌클릭만): 가방 물건 클릭 → 창고에 자동 배치로 1개. 창고 물건 클릭 → 가방으로 1개(IInventory.TryAdd). 드래그는 이 단계에서 만들지 않는다(W2-5).
- 이동은 전부 성공 또는 무변화(가방→창고: 창고에 넣을 수 있는지 확인 → 넣기 → IInventory.Remove, Remove 가 false 면 창고에서 되돌리고 "옮길 수 없어." / 창고→가방: CanAdd 확인 → TryAdd → 창고에서 꺼내기, 실패 시 가방에서 Remove 로 되돌림). 물건이 사라지거나 복제되지 않는다.
- 상태 줄(화면 안, 약 2초, 인스펙터 문자열): "창고가 가득 찼어." / "가방이 가득 찼어." / "옮길 수 없어."
- Editor 셋업 메뉴 NutNut > Town > Setup Storage (TEMP): 여러 번 실행해도 결과가 같다.
- 강화 연출 조정(NestAppearanceController 만 수정): 구매 성공 → 대사를 closeDelay 동안 보여주고 개조 화면이 닫힌 뒤 → smokeDelayAfterClose(새 인스펙터 값, 기본 1.0초, 이 동안 연기·크기 변화 없음) 멈춤 → 연기 → scaleDelay(0.25초) 뒤 크기 변경. 레벨 변경을 받은 즉시 TownInputLock.Lock() 을 한 번 걸고 크기 변경 직후 정확히 한 번 Unlock()(재시작해도 한 번만 걸림, OnDisable 에서 해제). closeScreenOnUpgrade 가 꺼져 있으면 지연·잠금 없이 바로 연기. 씬 로드와 TEMP: Set Levels 에서는 연출 없음. RenovationController 는 바꾸지 않는다.
- 가방은 InventoryProvider.Current(IInventory)로만. PlayerInventory/GridInventory 직접 참조 금지.

[범위 밖]
- 드래그 이동, 창고 안 재배치, 회전, 정렬, 창고 보관 효과, 저장·불러오기, 업그레이드 구매 화면·외형(W2-2, W2-3, 위 강화 연출 조정 제외), 취침 이벤트, GameManager 연동, 01_Nest 수정
- Scripts/Core, IInventory, 총명 파일·프리팹(PlayerInventory.cs 포함), ProjectSettings, Packages, W2-1·W2-2 파일과 NestAppearanceController.cs 외의 W2-3 파일 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~13 통과 (열기/닫기와 잠금 누수 없음 / 레벨 0·1·2 에서 10×5·7·9 행과 한 화면 / 가방 표시 5열과 총명 파일·PlayerInventory_TEMP 무변경 / 클릭 자동 배치와 여러 칸 물건, 개수 보존 / 창고→가방 / 가득 찬 경우와 장착 가방 "옮길 수 없어." 문구와 무변화 / 우클릭·드래그 오류 없음 / 행 확장 시 기존 위치 유지 / 씬 재로드 유지·Play 재시작 초기화 / IStorageContainer 만 사용(검색) / 연결 유지와 파일 무변경 / 강화 연출: 화면 닫힘 → 1.0초 멈춤 → 연기 → +0.25초 크기 변경, 그 사이 잠금과 해제, 옵션 off 와 재구매·재로드 동작)
- Unity MCP 로 03_Settlement 를 Play 하고 F1 디버그 패널로 물건을 넣어 실제로 조작, 칸 좌표·개수·문구를 보고서에 첨부. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #83 댓글에 올림. 미검증 항목 명시.
```
