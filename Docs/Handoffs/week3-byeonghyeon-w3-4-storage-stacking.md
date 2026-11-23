# 작업 지시서 (Kiro → Codex) — 병현 3주차 W3-4: 창고 뭉치기와 수량 숫자, 가방 8열 맞춤

## Issue 번호 / 목표
- Issue: 미발행 (발행 후 번호를 적는다)
- 목표: 총명님이 인벤토리에 넣은 **뭉치기**(같은 아이템을 한 칸에 겹침, 오른쪽 아래 수량 숫자)에 맞춰 **창고도 뭉치고 숫자를 표시**한다. 창고 화면 아래 가방 표시도 같은 방식으로 뭉쳐 보이게 하고, 가방 열 수를 **5칸에서 8칸**으로 맞춘다.
  - 총명님 쪽(PR #97, 병합 완료): 솜·못·나사(1×1)가 한 칸에 **최대 5개** 겹치고, 오른쪽 아래에 배경·외곽선 없는 작은 볼드 숫자를 보여 준다. 헝겊(2×1)은 겹치지 않는다. 가방은 가로 **8칸** 고정(`BagData.ColumnCount = 8`), 세로는 가방마다 3 / 5 / 7이다.
  - 병현 쪽 영향: `IInventory.GetItems()`는 뭉친 개수만큼 풀어서 돌려준다. 그래서 W2-1 구매 로직과 상점은 그대로 동작하지만, **창고 화면의 가방 표시는 솜 8개를 8칸으로 보여 주고(실제는 2칸), 창고에는 뭉치기가 없다.**
- 이 단계로 지붕 수리(헝겊 4 + 솜 8)가 기본 가방(8×3)에서 실제로 구매 가능해지는지도 확인한다(코드 변경은 없고 확인 항목이다).
- 선행: 총명 PR #97 병합 완료(확인됨), W2-1~W2-5 병합 완료. 씬(`03_Settlement.unity`)은 W3-2(전체 씬 연결), W3-3(마을 에셋 배치)과 같은 파일이므로 **같은 `dev/Nest`에서 순서대로** 진행하고 동시에 작업하지 않는다.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/Nest/Storage/` (W2-4, W2-5 파일 수정과 신규 파일). 이 폴더 밖의 파일은 읽기만 한다.
- 데이터: 없음.
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`에서 `StorageController`의 직렬화 값(`bagColumns` 5 → 8)과, 숫자 표시에 필요하면 `StorageCanvas_TEMP` 안 오브젝트만 수정한다. 그 외 기존 오브젝트는 수정·삭제하지 않는다.
- 프리팹: 새로 만들지 않는다.
- **수정 금지:** 총명님 영역(`Scripts/Inventory/`, `Scripts/UI/Inventory/`, `Data/Items/`, `Data/Bags/`, `Prefabs/UI/`), `Scripts/Core/`(`IInventory`, `ItemData`), `PlayerInventory_TEMP`, W2-1~W2-3 파일.

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지): `Scripts/Core/Inventory/IInventory.cs`(`CanAdd`, `TryAdd`, `Remove`, `GetItems`, `OnInventoryChanged`), `Scripts/Core/Items/ItemData.cs`(`id`, `iconSize`, `icon`)
- 참고(읽기만, 코드를 참조하지 않는다): 총명님의 뭉치기 규칙은 `Scripts/Inventory/GridInventory.cs`의 `StackLimit(ItemData)`에 있다: `iconSize`가 1×1이고 `id`가 `cotton`, `nail`, `screw`이면 5, 아니면 1(뭉치지 않음). 숫자 표시 모양은 `Scripts/UI/Inventory/BagSlotUI.cs`의 `ShowStackCount`(오른쪽 아래, 배경·외곽선 없음, 볼드, 작은 글자, 2개 이상일 때만)다.
- 가방은 `InventoryProvider.Current`(`IInventory`)로만 접근한다. `PlayerInventory`·`GridInventory`·`BagData`를 직접 참조하지 않는다. 규칙: `AGENTS.md` 6장.

## 구현 범위

### 해야 할 것

#### 1. 뭉치기 규칙 한 곳 — `StorageStackRule` (`Scripts/Settlement/Nest/Storage/`, 정적 클래스)
- `static int Limit(ItemData item)`: 총명님 규칙과 **같은 값**을 돌려준다. `item`이 null이 아니고 `iconSize`가 1×1이며 `id`가 `cotton`, `nail`, `screw`이면 5, 그 밖(헝겊 등)은 1.
- 총명님 코드를 참조하지 않고 병현 쪽에 같은 규칙을 둔 것이다. 파일 맨 위 주석에 "총명 `GridInventory.StackLimit`과 같은 값이다. 총명님이 규칙을 `ItemData` 필드 등으로 옮기면 이 파일만 고친다"고 적는다. 창고 화면의 가방 표시와 창고의 뭉치기는 **모두 이 한 곳만** 쓴다(다른 곳에 5나 id를 적지 않는다).
- 한도 값 5와 아이템 id 목록은 이 파일에만 있다(인스펙터 값으로 올리지 않는다. 총명님 코드와 같아야 하므로).

#### 2. 창고 데이터의 뭉치기 — `StoredItem`, `IStorageContainer`, `NestStorage`
- `StoredItem`에 `int count`(기본 1, 항상 1 이상 `Limit` 이하)를 추가한다. 한 뭉치는 `iconSize` 크기의 칸 **하나**를 차지한다(뭉쳐도 차지하는 칸 수는 그대로).
- `IStorageContainer`의 의미를 다음처럼 정한다(이름과 시그니처는 필요하면 Codex가 다듬고 보고서에 적는다. 화면·컨트롤러는 인터페이스만 쓴다는 규칙은 유지):
  - `TryAdd(item)` / `CanAdd(item)`: 같은 아이템이고 `count < Limit`인 뭉치가 있으면(왼쪽 위부터 가로로 훑어 **처음 만나는** 뭉치) 그 뭉치에 합친다(`count + 1`). 없으면 새 칸에 자동 배치(`count = 1`).
  - `int TryPlace(item, count, origin)`: 지정한 칸에 놓는다. `origin`에 같은 아이템 뭉치가 있고 여유가 있으면 합친다(여유만큼). 비어 있고 들어가면 새 뭉치(`min(count, Limit)`). 다른 물건과 겹치거나 범위 밖이면 0. **실제로 놓은 개수**를 돌려준다. 기존 `bool TryPlace(item, origin)`은 `count = 1`인 편의 호출로 둘 수 있다.
  - `int RemoveAt(cell, amount)`: 그 칸을 차지한 뭉치에서 최대 `amount`개를 꺼내고 꺼낸 개수를 돌려준다. 0개가 되면 뭉치가 사라진다. 기존 `bool RemoveAt(cell)`은 `amount = 1`인 편의 호출이다.
  - `Remove(item)`: 같은 아이템 1개(위쪽·왼쪽 뭉치에서 1개).
  - `TryMove(fromCell, toOrigin)`: 뭉치 **전체**를 옮긴다. 같은 위치면 true(변경 아님). `toOrigin`에 같은 아이템 뭉치가 있고 여유가 있으면 `min(count, 여유)`만 합치고 나머지는 원래 칸에 남긴다(둘 다 `OnChanged` 한 번). 다른 아이템이거나 겹치면 실패(무변화, 이벤트 없음). 비어 있고 들어가면 통째로 이동. W2-5의 "자기 칸과 겹치는 이동 허용"은 유지한다. 아무것도 옮기지 못하면 false.
  - `CanMove`는 `TryMove`가 하나라도 옮길 수 있을 때 true다.
- `OnChanged`는 성공한 변경 뒤에만 한 번 발생한다. 창고 확장으로 행이 늘어도 기존 뭉치의 위치와 개수는 그대로다.
- 헝겊처럼 `Limit`이 1인 아이템은 지금과 같이 한 개씩 칸을 차지한다.

#### 3. 수량 숫자 표시 — `IStorageView`, `StorageView_TEMP`
- `StorageViewItem`에 `int count`를 추가한다(기본 1). 컨트롤러가 채우고 뷰는 그대로 그린다.
- 물건 사각형의 **오른쪽 아래**에 수량 숫자를 그린다. 배경과 외곽선 없이 **작은 볼드 글자**(칸 크기에 비례, 읽을 수 있는 최소 크기)이고 **2개 이상일 때만** 보인다. 색은 이름 글자와 구분되게 어두운 색(총명님 UI의 `InventoryTheme.Ink`와 비슷한 톤)으로 한다. `raycastTarget`은 끈다(클릭을 가로채지 않는다). 이름 글자와 겹치면 이름을 위로 올리거나 줄이는 등 숫자가 항상 읽히게 한다.
- 드래그 중 고스트에도 같은 숫자가 보인다. 원래 자리는 흐리게 보인다(W2-5 그대로).

#### 4. 창고 화면의 가방 표시 — `StorageController`, `StorageGridLayout`
- 가방 표시는 `IInventory.GetItems()`(뭉친 개수만큼 풀려 있음)를 **같은 아이템끼리 `Limit`개씩 묶어** 뭉치로 만든 뒤, 기존 자동 배치 규칙(`bagColumns`열, 왼쪽 위부터)으로 그린다. 예: 솜 8개 → 뭉치 2개(5, 3) = 칸 2개, 헝겊 4개 → 칸 4개(각 2×1). 묶는 순서는 `GetItems()`에 처음 나온 순서를 따른다.
- **`bagColumns`를 5에서 8로 바꾼다**(코드 기본값과 `03_Settlement`의 `StorageController` 직렬화 값 둘 다, 툴팁에는 총명 `BagData.ColumnCount`와 맞춘다고 적는다). 최소 행 수는 3(`minBagRows`)을 유지한다.
- 가방 표시는 총명님의 실제 칸 위치와 다를 수 있다(`IInventory`가 칸 위치를 알려주지 않는다). 뭉치 **개수 구성**(칸 수와 각 숫자)은 총명님 UI와 같아야 한다.
- 화면 배치: 창고(10열, 최대 9행)는 스크롤 없이 한 화면, 가방 영역은 8열이 되어도 넘치면 가방 영역만 세로 스크롤(W2-4 규칙 그대로). 칸 크기를 바꿔야 하면 보고서에 이유와 값을 적는다.

#### 5. 이동 규칙과 상태 줄 — `StorageController`
- **클릭(W2-4)**: 가방 뭉치를 클릭하면 **1개**를 창고로 옮긴다(`storage.TryAdd` → `IInventory.Remove(item)` 1회). 창고 뭉치를 클릭하면 **1개**를 가방으로 옮긴다(`IInventory.TryAdd(item)` 1회 → `RemoveAt(cell, 1)`). 같은 아이템은 뭉치에 합쳐진다.
- **드래그(W2-5)**: 뭉치 **전체**를 옮긴다.
  - 가방 뭉치(개수 N) → 창고 칸: `TryPlace(item, N, origin)`으로 놓을 수 있는 만큼 놓고, 놓은 개수 P만큼 `IInventory.Remove(item)`을 P번 부른다. P = 0이면 "거기엔 놓을 수 없어."(무변화). 0 < P < N이면 P개만 옮기고 나머지는 가방에 남기며 "창고가 가득 찼어."를 띄운다.
  - 창고 뭉치 → 창고 칸: `TryMove`(위 규칙). 실패하면 "거기엔 놓을 수 없어.".
  - 창고 뭉치(개수 N) → 가방 영역: `IInventory.TryAdd(item)`을 가방이 받아 주는 만큼(최대 N번) 부르고, 받은 개수 P만큼 `RemoveAt(cell, P)`로 창고에서 뺀다. P = 0이면 "가방이 가득 찼어."(무변화). 0 < P < N이면 P개만 옮기고 "가방이 가득 찼어."를 띄운다.
  - 장착 중인 마지막 가방처럼 `IInventory.Remove`가 `false`를 돌려주면 그때까지 옮긴 개수를 창고에서 되돌리고 "옮길 수 없어."를 띄운다(무변화).
- 모든 이동은 **개수 단위로 보존**된다(가방 + 창고의 아이템별 총 개수가 이동 전후 같다). 중간 실패에서도 개수가 사라지거나 복제되지 않는다.
- 문구는 W2-4, W2-5의 인스펙터 문자열 필드를 그대로 쓴다(새 문구 없음).

#### 6. 확인만 하는 항목(코드 변경 없음)
- 헝겊 4개 + 솜 8개를 F1 디버그 패널로 가방에 넣고(가방을 임의로 키우지 않고 기본 가방 8×3 그대로) 개조 화면에서 **지붕 수리를 구매할 수 있다**. 행에는 `헝겊 4/4 솜 8/8`이 보이고 구매 뒤 도토리·재료가 정확히 줄어든다(`NestUpgradeService`가 `GetItems()`로 센다). 지금까지 "가방에 들어가지 않아 구매할 수 없던" 문제가 풀렸는지 보고서에 적는다.

### 하지 말아야 할 것 (범위 밖)
- 헝겊 등 뭉치기 대상 확대, 한도(5) 변경, 규칙을 `ItemData` 필드로 올리는 일(총명·SM 몫)
- 총명님 코드·UI·프리팹·데이터 변경, `Scripts/Core/`, `IInventory`·`ItemData` 변경
- 가방 안 재배치, 물건 회전, 정렬, 창고 보관 효과, 저장·불러오기
- 월드 버리기, 숫자 표시 외의 UI 개선, `GameManager` 연동(W3-1, W3-2), 마을 에셋(W3-3)
- `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **뭉치기 규칙:** `StorageStackRule.Limit`이 솜·못·나사(1×1)에서 5, 헝겊과 그 밖의 아이템에서 1이다. 규칙(값 5와 id 목록)이 이 파일에만 있다(검색으로 확인).
  3. **창고 자동 합치기:** 창고에 나사를 7번 `TryAdd`하면 칸이 2개(뭉치 5, 뭉치 2)이고 두 번째 뭉치는 첫 뭉치가 가득 찬 뒤에 생긴다. 헝겊 3개를 넣으면 칸 3개(2×1)이고 숫자가 없다. 위치와 `count`를 보고서에 표로 적는다.
  4. **숫자 표시:** 뭉치에 `5`, `2`가 오른쪽 아래에 보이고 `1`개일 때는 숫자가 없다. 배경·외곽선이 없고 볼드이며 클릭을 가로채지 않는다(레이캐스트 첫 결과가 물건). 드래그 고스트에도 숫자가 보인다.
  5. **가방 표시:** 가방에 솜 8개, 나사 7개, 헝겊 2개를 넣으면 가방 표시가 솜 칸 2개(5, 3), 나사 칸 2개(5, 2), 헝겊 칸 2개(숫자 없음)다. 가방 표시는 8열이다(`bagColumns` 8, 씬 값 포함). 칸 위치는 총명님 UI와 다를 수 있지만 칸 수와 숫자 구성은 총명님 인벤토리 패널(I 키)과 같다(두 화면의 칸 수와 숫자를 값으로 읽어 보고서에 적는다. 스크린샷은 찍지 않는다).
  6. **클릭 이동(1개):** 가방의 솜 뭉치(5)를 클릭하면 가방은 4, 창고는 1(합쳐짐). 계속 클릭하면 창고 뭉치가 5가 될 때까지 합쳐지고 그 뒤 새 뭉치가 생긴다. 창고의 뭉치를 클릭하면 가방으로 1개 돌아가 가방 뭉치에 합쳐진다. 아이템별 총 개수가 보존된다.
  7. **드래그 이동(뭉치 전체):**
     - 가방의 솜 뭉치(5)를 창고의 빈 칸에 끌어다 놓으면 창고에 5개 뭉치가 놓이고 가방에서 5개가 빠진다.
     - 같은 아이템 뭉치(예: 3개) 위에 놓으면 여유(2개)만 합쳐지고 나머지는 가방에 남으며 "창고가 가득 찼어."가 뜬다.
     - 다른 아이템 위나 범위 밖이면 "거기엔 놓을 수 없어."이고 무변화다.
     - 창고 안에서 뭉치를 끌어 빈 칸에 놓으면 통째로 옮겨지고, 같은 아이템 뭉치 위에 놓으면 여유만큼 합쳐지고 남은 개수가 원래 칸에 남는다. 같은 자리에 놓으면 무반응.
     - 창고의 뭉치를 가방 영역에 끌어다 놓으면 가방이 받아 주는 만큼 이동하고, 가방이 가득이면 일부만 이동하거나(P개) 아무것도 옮겨지지 않으며 "가방이 가득 찼어."가 뜬다.
  8. **장착 가방:** 장착 중인 가방 아이템을 클릭·드래그해도 "옮길 수 없어."가 뜨고 가방·창고 모두 그대로다(뭉치기 대상이 아니다).
  9. **총량 보존:** 여러 번의 클릭·드래그를 섞은 뒤에도 가방과 창고의 아이템별 총 개수가 시작 때와 같다(보고서에 전후 표를 붙인다). 중간에 화면을 닫거나 드래그를 취소해도 개수가 변하지 않는다.
  10. **행 확장·재로드:** 뭉치가 있는 상태에서 창고 확장을 구매하면 기존 뭉치의 위치와 개수가 그대로다. Play 중 `03_Settlement`를 다시 로드해도 뭉치와 개수가 유지되고, Play를 다시 시작하면 창고가 비어 있다.
  11. **지붕 수리 구매:** 기본 가방(8×3)에 헝겊 4 + 솜 8을 넣고 개조 화면에서 지붕 수리를 구매할 수 있다. 재료 표시가 `헝겊 4/4 솜 8/8`이고 구매 뒤 재료가 모두 빠진다(수치를 보고서에 적는다).
  12. **구조:** `StorageController`, `StorageView_TEMP`가 `NestStorage` 구현 클래스를 직접 참조하지 않는다(`IStorageContainer`만). 새·수정 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`, `GridInventory`, `BagData` 직접 참조가 없다. `UnityEngine.UI`는 뷰 파일에만 있다. 총명님 파일, `Scripts/Core/`, W2-1~W2-3 파일, `Storage/` 밖의 파일이 변경되지 않았다(diff로 확인). 씬 변경은 `bagColumns`와 필요한 `StorageCanvas_TEMP` 오브젝트뿐이다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, F1 디버그 패널로 물건과 도토리·재료를 넣어 위 항목을 조작한다(씬 변경은 저장하지 않는다). 입력은 가상 마우스·키보드로 실제 경로를 재현한다(상태를 직접 덮어쓰지 않는다. 테스트 준비로 메모리에서만 하는 일은 보고서에 구분해 적는다). 칸 좌표·개수·문구는 읽은 값 그대로 적는다.
  - 스크린샷은 찍지 않는다(사용자 지시). 숫자의 모양(크기, 읽히는지)과 총명님 UI와의 시각 비교는 사람이 직접 봐야 하므로 **"사람 확인 필요(미검증)"** 으로 적고 "스크린샷 생략(사용자 지시)"라고 함께 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. 다만 뭉치기 규칙(한도 5, 대상 id 3종)이 총명님의 `GridInventory` 안에 id 문자열로 들어 있고 병현 쪽 `StorageStackRule`이 같은 값을 복제하는 구조다. 총명님이 규칙을 `ItemData` 필드(공통 API, SM 합의 대상)로 올리면 `StorageStackRule`을 그 값으로 바꾼다. 총명님 규칙이 바뀌면 이 파일을 함께 고쳐야 한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. UGUI 기본 요소만 쓴다(이름에 TEMP).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 3주차 W3-4(창고 뭉치기와 수량 숫자, 가방 8열 맞춤) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue(W3-4) 본문과 최신 댓글
- Docs/Handoffs/week3-byeonghyeon-w3-4-storage-stacking.md
- Docs/Handoffs/week2-byeonghyeon-w2-4-storage.md, week2-byeonghyeon-w2-5-storage-drag.md
- 참고(읽기만, 코드 참조 금지): Scripts/Inventory/GridInventory.cs 의 StackLimit, Scripts/UI/Inventory/BagSlotUI.cs 의 ShowStackCount, Scripts/Inventory/BagData.cs 의 ColumnCount(8)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
- 03_Settlement.unity 는 W3-2, W3-3 과 같은 파일이므로 다른 단계와 동시에 작업하지 않는다.

[할 일]
- StorageStackRule(정적, Scripts/Settlement/Nest/Storage/): Limit(ItemData) = iconSize 1×1 이고 id 가 cotton/nail/screw 이면 5, 아니면 1 (총명 GridInventory.StackLimit 과 같은 값, 주석에 명시). 한도 5 와 id 목록은 이 파일에만 둔다.
- 창고 뭉치기: StoredItem 에 count(1~Limit). 한 뭉치는 iconSize 칸 하나. TryAdd/CanAdd 는 같은 아이템의 여유 있는 첫 뭉치에 합치고 없으면 새 칸. int TryPlace(item, count, origin)=놓은 개수(합치기 가능, 겹침·범위 밖 0). int RemoveAt(cell, amount)=꺼낸 개수(0 되면 뭉치 제거). TryMove(fromCell, toOrigin)=뭉치 전체 이동, 같은 아이템 뭉치 위면 min(count, 여유)만 합치고 나머지는 원래 칸에 남김, 같은 위치 true(이벤트 없음), 자기 칸과 겹치는 이동 허용 유지, 실패 시 무변화. OnChanged 는 성공한 변경 뒤 한 번. 창고 확장 시 기존 뭉치 위치·개수 유지. Limit 1 인 아이템(헝겊)은 지금처럼 한 개씩.
- 수량 숫자: StorageViewItem 에 count. 물건 사각형 오른쪽 아래에 배경·외곽선 없는 작은 볼드 숫자, 2개 이상일 때만, raycastTarget 끔, 어두운 색, 이름과 겹치면 숫자가 읽히게 조정. 드래그 고스트에도 숫자.
- 가방 표시: GetItems()를 같은 아이템끼리 Limit개씩 묶어 뭉치로 만든 뒤(처음 나온 순서) bagColumns 열 규칙으로 자동 배치. bagColumns 를 코드 기본값과 03_Settlement 의 StorageController 직렬화 값 모두 5 → 8 로. minBagRows 3 유지. 창고 그리드 스크롤 금지, 가방 영역만 넘치면 스크롤.
- 이동: 클릭=1개(가방→창고: storage.TryAdd → IInventory.Remove 1회 / 창고→가방: IInventory.TryAdd 1회 → RemoveAt(cell,1)). 드래그=뭉치 전체(가방→창고 칸: TryPlace(item,N,origin)로 놓은 개수 P 만큼 IInventory.Remove P번, P=0 이면 "거기엔 놓을 수 없어.", 0<P<N 이면 P개만 옮기고 "창고가 가득 찼어." / 창고→창고: TryMove / 창고→가방 영역: IInventory.TryAdd 를 받아 주는 만큼 호출해 받은 개수 P 만큼 RemoveAt(cell,P), P=0 이면 "가방이 가득 찼어.", 일부면 P개만 옮기고 같은 문구). IInventory.Remove 가 false(장착 중인 마지막 가방 등)이면 그때까지 옮긴 것을 창고에서 되돌리고 "옮길 수 없어.". 모든 이동은 아이템별 총 개수 보존. 문구는 기존 인스펙터 문자열 필드를 쓴다.
- 확인만(코드 변경 없음): 기본 가방(8×3)에 헝겊 4 + 솜 8 을 넣고 개조 화면에서 지붕 수리를 구매할 수 있는지(재료 표시 헝겊 4/4 솜 8/8).
- 화면·컨트롤러는 IStorageContainer 만 쓴다. UnityEngine.UI 는 뷰에서만. 가방은 InventoryProvider.Current(IInventory)로만. PlayerInventory/GridInventory/BagData 직접 참조 금지.

[범위 밖]
- 뭉치기 대상·한도 변경, ItemData 필드 추가, 총명 코드·UI·프리팹·데이터 변경, Scripts/Core, IInventory 변경
- 가방 안 재배치, 회전, 정렬, 창고 보관 효과, 저장·불러오기, 월드 버리기, GameManager 연동, 마을 에셋
- ProjectSettings, Packages, Storage/ 밖 파일 변경(씬의 bagColumns 와 필요한 StorageCanvas_TEMP 오브젝트 제외), 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~12 통과 (StorageStackRule 규칙 / 나사 7개 → 뭉치 5·2 / 숫자 표시와 클릭 비차단 / 가방 표시 솜 8→5·3, 나사 7→5·2, 8열, 총명 UI 와 칸 수·숫자 구성 비교 / 클릭 1개 이동과 합치기 / 드래그 뭉치 전체·부분 이동·합치기·문구 / 장착 가방 옮길 수 없어 / 총량 보존 표 / 행 확장·재로드 유지 / 지붕 수리 구매 가능 / 구조와 파일 무변경)
- Unity MCP 로 03_Settlement 를 Play 하고 F1 디버그 패널로 물건을 넣어 가상 마우스·키보드로 조작, 칸 좌표·개수·문구를 값으로 읽어 보고서에 첨부. 스크린샷은 찍지 않는다(사용자 지시, "스크린샷 생략(사용자 지시)"로 적는다). 숫자의 모양과 총명 UI 와의 시각 비교는 "사람 확인 필요(미검증)"으로 적는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (push 한 최종 커밋 기준으로 검증)
- 완료 후 result-template.md 양식 보고서를 W3-4 Issue 댓글에 올림. 미검증 항목 명시.
```
