# 작업 지시서 (Kiro → Codex) — 병현 2주차 W2-5: 창고 드래그 이동과 재배치

## Issue 번호 / 목표
- Issue: #84
- 목표: W2-4의 창고 화면에 **드래그 이동**을 더한다.
  - 가방 → 창고: 물건을 끌어 창고의 **원하는 칸**에 놓는다.
  - 창고 → 창고: 창고 안에서 물건을 끌어 **다른 칸으로 재배치**한다.
  - 창고 → 가방: 창고 물건을 끌어 **가방 영역**에 놓으면 가방으로 들어간다(가방 안의 칸 위치는 `IInventory`가 자동으로 정한다).
- W2-4의 클릭 이동(가방 물건 클릭 → 창고 자동 배치, 창고 물건 클릭 → 가방)은 그대로 둔다.
- **강화 연출 변경(W2-4 후속, 작은 수정):** 업그레이드 구매에 성공하면 **강화 창이 열린 채로 1초 동안 멈추고(프리징)**, 그다음 창이 닫히고 곧바로 연기가 난다. 지금(W2-4)은 "대사 0.5초 → 창 닫힘 → 1초 멈춤 → 연기"인데, 멈추는 시점을 "창이 닫힌 뒤"에서 "창이 열려 있는 동안"으로 옮긴다(아래 "3. 강화 연출 변경").
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영). **W2-4가 병합된 뒤에 시작한다.**

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/Nest/Storage/` (W2-4 파일을 수정할 수 있다: `IStorageContainer`, `NestStorage`, `StorageController`, `IStorageView`, `StorageView_TEMP`, 에디터 셋업 메뉴). 이 폴더 밖의 파일은 읽기만 한다.
- 데이터: 없음.
- 파일(강화 연출 변경 한정): `Scripts/Settlement/Nest/Renovation/RenovationController.cs`, `Scripts/Settlement/Nest/Renovation/NestAppearanceController.cs` (**"3. 강화 연출 변경"의 작은 수정만 허용**). 그 외 `Renovation/` 파일은 읽기만 한다.
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`의 `StorageCanvas_TEMP` 안 오브젝트만 필요한 만큼 수정한다(고스트 표시용 오브젝트 등). 강화 연출 변경을 위해 `RenovationController`와 `NestAppearanceController` 컴포넌트의 **직렬화된 값**(`closeDelay`, `smokeDelayAfterClose`)만 바꿀 수 있다. 그 외 기존 오브젝트는 수정·삭제하지 않는다.
- 프리팹: 새로 만들지 않는다.

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지): `Scripts/Core/Inventory/IInventory.cs`(`CanAdd`, `TryAdd`, `Remove`, `GetItems`, `OnInventoryChanged`), `Scripts/Core/Items/ItemData.cs`(`iconSize`, `icon`)
- 선행 작업(의존): W2-4(`IStorageContainer`, `NestStorage`, `NestStorageProvider`, `StorageController`, `StorageView_TEMP`)
- 가방은 `InventoryProvider.Current`(`IInventory`)로만 접근한다. 규칙: `AGENTS.md` 6장.

## 구현 범위

### 해야 할 것

#### 1. 창고에 이동 API 추가 — `IStorageContainer`, `NestStorage`
- `bool CanMove(Vector2Int fromCell, Vector2Int toOrigin)`: `fromCell`을 차지한 물건을 `toOrigin`을 왼쪽 위 칸으로 하여 옮길 수 있으면 true. 검사할 때 **그 물건 자신이 차지한 칸은 빈 칸으로 본다**(한두 칸 옆으로 밀어서 자기 자신과 겹치는 이동도 가능해야 한다). 다른 물건과 겹치거나 범위를 넘으면 false.
- `bool TryMove(Vector2Int fromCell, Vector2Int toOrigin)`: 성공하면 물건이 새 위치로 옮겨지고 `OnChanged`가 한 번 발생한다. 실패하면 아무것도 바뀌지 않고 이벤트도 없다. 같은 위치로 옮기면 true를 돌려주되 변경으로 취급하지 않는다(이벤트 없음).
- 구현은 `IStorageContainer` 인터페이스 멤버로만 추가하고, 화면·컨트롤러는 인터페이스만 쓴다(교체 가능성 유지).

#### 2. 드래그 조작 — `StorageController`, `IStorageView`, `StorageView_TEMP`
- 드래그는 **좌클릭으로만** 시작한다. 가방의 물건과 창고의 물건 모두 끌 수 있다. EventSystem의 드래그 핸들러(`IBeginDragHandler`, `IDragHandler`, `IEndDragHandler`)와 드래그 임계값을 쓴다. 드래그한 뒤에는 클릭 이동이 일어나지 않는다(임계값을 넘지 않은 짧은 누름만 클릭이다).
- **드래그 중 표시:** 물건 모양의 반투명 고스트가 포인터를 따라간다. 처음 잡은 위치의 오프셋을 유지한다. 고스트는 클릭을 받지 않는다(`raycastTarget` 끔 또는 `CanvasGroup.blocksRaycasts = false`). 원래 자리의 물건은 흐리게 보인다. 드래그가 끝나면(성공, 실패, 취소 모두) 고스트를 지우고 원래 모습으로 돌린다.
- **놓는 칸:** 고스트의 왼쪽 위 모서리에 가장 가까운 창고 칸이 그 물건의 왼쪽 위 칸(`origin`)이 된다. 창고 칸 영역 밖으로 일부가 나가는 위치는 범위 밖으로 본다.
- **놓았을 때(드롭) 동작:**
  | 출발 | 놓은 곳 | 동작 |
  | --- | --- | --- |
  | 가방 | 창고 영역 | `CanPlace` 확인 → `TryPlace(item, origin)` → `IInventory.Remove(item)`. 놓을 수 없으면 되돌리고 "거기엔 놓을 수 없어." `Remove`가 `false`면(장착 중인 마지막 가방 아이템 등) 창고에서 되돌리고 "옮길 수 없어." |
  | 창고 | 창고 영역 | `TryMove(fromCell, origin)`. 놓을 수 없으면 되돌리고 "거기엔 놓을 수 없어." 같은 위치면 아무 일도 없다(문구 없음). |
  | 창고 | 가방 영역 | `IInventory.CanAdd` 확인 → `TryAdd` → 창고에서 꺼내기. 가방이 가득이면 되돌리고 "가방이 가득 찼어." |
  | 가방 | 가방 영역 | 아무 일도 없다(가방 안 재배치는 총명의 그리드가 한다. 문구 없음). |
  | 어느 쪽이든 | 두 영역 밖 | 취소. 아무것도 바뀌지 않고 문구 없음. |
- **전부 성공하거나 아무것도 바뀌지 않는다.** 가방 → 창고와 창고 → 가방은 W2-4와 같은 순서(먼저 확인, 넣기, 빼기, 실패 시 되돌리기)를 따르며 물건이 사라지거나 복제되지 않는다.
- 상태 줄 문구는 W2-4의 인스펙터 문자열 필드를 쓰고 "거기엔 놓을 수 없어."를 하나 추가한다(초안, 인스펙터 필드). 성공했을 때는 문구 없이 목록만 바뀐다.
- **중단 처리:** 드래그 중에 화면이 닫히거나(V, Esc, [닫기]) 컴포넌트가 비활성화되면 드래그를 취소하고(고스트 제거, 상태 변경 없음) `TownInputLock`이 정확히 한 번 해제된다. 드래그 중 `OnInventoryChanged`나 `OnChanged`로 목록이 다시 그려져도 오류가 없다.
- 우클릭·가운데 클릭으로는 드래그가 시작되지 않는다.

#### 3. 강화 연출 변경 (W2-4 후속, `RenovationController`·`NestAppearanceController`만 수정)
- 바꾸는 이유: 병현이 "강화를 누르면 강화 창에서 1초간 먼저 멈추고, 다음 연출을 진행"하는 쪽이 좋다고 정했다.
- **새 순서**(`closeScreenOnUpgrade`가 켜져 있을 때):
  1. 구매 성공: 도토리·재료·레벨이 바로 바뀌고 성공 대사가 뜬다(W2-2와 같다).
  2. **프리징(1초):** 강화 창이 **열린 채로 1초** 동안 멈춘다. 이 동안 창은 입력을 받지 않는다. 행 클릭(추가 구매), [닫기], B 키, Esc가 모두 무시되고 hover 확대·대사 표시는 그대로 보인다.
  3. 1초가 지나면 **창이 닫힌다**(`Close()`).
  4. 창이 닫히면 **지연 없이** 연기가 난다.
  5. `scaleDelay`(0.25초) 뒤 크기가 바뀐다(W2-3과 같다).
- **값:** 프리징 시간은 `RenovationController`의 기존 인스펙터 값 `closeDelay`를 그대로 쓰되 **의미를 "프리징 시간"으로 바꾸고 기본값과 씬 값을 1.0초로 한다**(지금 0.5). 툴팁도 맞춘다. `NestAppearanceController.smokeDelayAfterClose`는 **기본값과 씬 값을 0으로 낮춘다**(닫힌 뒤 따로 멈추지 않는다. 값을 키우면 닫힌 뒤 추가 지연이 되는 기존 동작은 남겨 둔다). 시간 값은 코드에 박지 않고 인스펙터 값으로 둔다.
- **프리징 구현 규칙:**
  - 프리징은 구매 성공 직후 `closeScreenOnUpgrade`가 켜져 있을 때만 시작한다. 실패 구매는 프리징도 닫기도 없다.
  - 프리징 중에는 사용자 입력에 의한 구매·닫기를 막는다. 사용자 입력 닫기(`CloseClicked`, B, Esc)와 코드가 부르는 닫기를 구분한다: 예약된 자동 닫기와 `OnDisable`·파괴 때의 정리는 막지 않는다(그래야 잠금이 새지 않는다).
  - 프리징 중 구매 클릭이 들어와도 추가 구매나 대사 변경이 일어나지 않는다. 프리징이 끝나 창이 닫힐 때까지 `NestUpgradeService.TryPurchase`가 다시 불리지 않는다.
  - `TownInputLock`은 기존 규칙 그대로다(개조 화면이 한 번, `NestAppearanceController`가 연출 시작부터 크기 변경 직후까지 한 번. 닫힌 뒤 최종적으로 count 0).
  - `closeScreenOnUpgrade`를 끄면 기존처럼 프리징도 닫기도 없이 화면은 열려 있고 바로 연기가 난다.
  - 씬 로드와 `TEMP: Set Levels`에서는 이 연출이 없다.
- `StorageController`, 창고 화면, 드래그와는 별개의 변경이다. 섞지 말고 별도 커밋으로 둔다(보고서에도 따로 적는다).

### 하지 말아야 할 것 (범위 밖)
- 물건 회전, 정렬·자동 정리, 놓을 수 있는 칸 미리 보기(색 표시), 가방 안 재배치(가방 칸 지정)
- 창고 보관 효과, 저장·불러오기, 월세
- 총명의 `GridInventory`·`PlayerInventory.cs`·인벤토리 UI·프리팹 변경, `IInventory` 변경, `Scripts/Core/` 수정
- 업그레이드 구매 화면·외형 변경(W2-2, W2-3. 위 "3. 강화 연출 변경" 제외), 취침 이벤트, `GameManager` 연동, `01_Nest.unity`
- `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **가방 → 창고 드래그:** F1 패널로 가방에 물건을 넣고 창고의 빈 칸에 끌어다 놓으면 놓은 위치의 칸이 왼쪽 위(`origin`)가 되어 배치된다(여러 칸 물건 포함, `origin` 값을 보고서에 적는다). 가방에서는 그 물건 1개가 빠진다. 개수는 보존된다. 장착 중인 가방 아이템을 창고 칸에 끌어다 놓으면 "옮길 수 없어."가 뜨고 가방·창고 모두 그대로다.
  3. **창고 재배치:** 창고 안의 물건을 다른 빈 칸으로 끌어다 놓으면 새 위치로 옮겨지고 원래 칸은 비어 있다. 한두 칸 옆으로 밀어서 자기 자신의 칸과 겹치는 이동이 된다. 다른 물건과 겹치는 칸에는 놓이지 않고 되돌아가며 "거기엔 놓을 수 없어."가 뜬다. 범위를 넘는 위치(여러 칸 물건이 가장자리에 걸림)도 같다. 같은 자리에 놓으면 문구 없이 아무 일도 없다.
  4. **창고 → 가방 드래그:** 창고 물건을 가방 영역에 놓으면 가방으로 1개 들어오고 창고에서 빠진다. 가방이 가득이면 "가방이 가득 찼어."가 뜨고 아무것도 변하지 않는다.
  5. **가방 → 가방, 영역 밖:** 가방 물건을 가방 영역에 놓거나, 두 영역 밖에 놓으면 아무것도 바뀌지 않는다.
  6. **고스트와 흐림:** 드래그 중 고스트가 포인터를 따라가고 원래 자리가 흐리다. 끝나면 모두 원래 모습으로 돌아온다. 고스트가 클릭을 가로채지 않아 아래 칸으로 정상 드롭된다.
  7. **클릭과 구분:** 드래그한 뒤에는 클릭 이동이 일어나지 않는다. 짧게 누르기만 하면 W2-4처럼 클릭 이동이 된다. 우클릭·가운데 클릭으로는 드래그가 시작되지 않는다.
  8. **중단:** 드래그 중에 V·Esc로 화면을 닫으면 고스트가 사라지고 상태가 바뀌지 않으며 `TownInputLock.IsLocked`가 닫힌 뒤 false다. 다시 열어도 정상 동작한다. 드래그 중 F1 패널로 가방 내용을 바꿔도 오류가 없다.
  9. **보존:** 여러 번의 드래그·클릭을 섞은 뒤에도 가방과 창고의 전체 물건 목록(종류별 개수)이 시작 때와 같다(총량 보존, 보고서에 전후 표를 붙인다).
  10. **구조:** 새 코드가 `NestStorage` 구현 클래스를 `StorageController`/`StorageView_TEMP`에서 직접 참조하지 않는다(`IStorageContainer`만). `UnityEngine.UI`는 뷰 파일에만 있다. 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`·`GridInventory` 직접 참조가 없다. 총명·재웅 파일과 `Storage/`, `RenovationController.cs`, `NestAppearanceController.cs` 밖의 W2-1~W2-3 파일이 변경되지 않았다(diff로 확인).
  11. **강화 연출(프리징):** 구매 성공 → 강화 창이 **열린 채로 `closeDelay`(1.0초, 로그 시각으로 확인)** 동안 유지되고, 그 동안 행 클릭(추가 구매 시도), [닫기], B, Esc가 모두 무시된다(도토리·재료·레벨·창 상태가 변하지 않고, `TryPurchase`가 다시 불리지 않으며, 구매 대사가 바뀌지 않는다). 1.0초 뒤 창이 닫히고, 닫힌 직후(`smokeDelayAfterClose` 0이므로 같은 프레임 또는 다음 프레임) 연기가 시작되며, `scaleDelay`(0.25초) 뒤 크기가 바뀐다. 연출이 끝나면 `TownInputLock.IsLocked`가 false이고 count가 0이다(누수·중복 해제 없음). 실패 구매는 창을 닫지도 프리징하지도 않는다. `closeScreenOnUpgrade`를 끄면 프리징·닫기 없이 바로 연기가 나온다. 프리징 중 컴포넌트를 비활성화해도 잠금이 정확히 해제된다. 씬 재로드와 `TEMP: Set Levels`에서는 연출이 없다. 씬에 저장된 `closeDelay`가 1.0, `smokeDelayAfterClose`가 0이다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, F1 디버그 패널로 물건을 넣어 위 항목을 조작한다(씬 변경은 저장하지 않는다). 드래그는 MCP로 포인터 이벤트(`ExecuteEvents` 등)를 주입해 확인해도 되지만, **주입으로 확인했다면 실제 마우스 드래그는 미검증으로 적는다.** 칸 좌표·개수·문구는 읽은 값 그대로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음.

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. UGUI 기본 요소만 쓴다(이름에 TEMP).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 2주차 W2-5(창고 드래그 이동과 재배치) 작업을 진행해줘. W2-4가 develop 에 병합된 뒤에 시작한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #84 본문과 최신 댓글
- Docs/Handoffs/week2-byeonghyeon-w2-5-storage-drag.md
- Docs/Handoffs/week2-byeonghyeon-w2-4-storage.md, week2-dev-roadmap.md
- 참고 구현: Scripts/Settlement/Nest/Storage/ (W2-4)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- IStorageContainer 에 CanMove(fromCell, toOrigin)와 TryMove(fromCell, toOrigin) 추가, NestStorage 구현. 검사할 때 그 물건 자신의 칸은 빈 칸으로 본다(자기 자신과 겹치는 이동 허용). 다른 물건과 겹치거나 범위를 넘으면 실패, 실패 시 무변화·이벤트 없음, 같은 위치면 true 이되 이벤트 없음, 성공 시 OnChanged 한 번.
- 드래그(좌클릭만, EventSystem 드래그 핸들러와 임계값): 가방·창고 물건 모두 끌 수 있다. 반투명 고스트가 포인터를 따라가고(잡은 오프셋 유지, 클릭을 받지 않음) 원래 자리는 흐림. 놓는 칸 = 고스트 왼쪽 위 모서리에 가장 가까운 창고 칸(origin). 드롭 동작: 가방→창고 영역 = CanPlace 확인 → TryPlace → IInventory.Remove(놓을 수 없으면 되돌리고 "거기엔 놓을 수 없어.", Remove 가 false 면 장착 중인 마지막 가방 등이므로 창고에서 되돌리고 "옮길 수 없어."), 창고→창고 = TryMove(불가 시 되돌리고 같은 문구, 같은 위치면 무반응), 창고→가방 영역 = CanAdd 확인 → TryAdd → 창고에서 꺼내기(가방 가득이면 되돌리고 "가방이 가득 찼어."), 가방→가방과 두 영역 밖 = 무변화·문구 없음. 전부 성공 또는 무변화이고 물건이 사라지거나 복제되지 않는다.
- 드래그한 뒤에는 클릭 이동 안 함. 짧은 누름만 클릭. 우클릭·가운데 클릭으로 드래그 시작 안 함. 드래그 중 화면이 닫히거나 비활성화되면 취소(고스트 제거, 상태 무변경, TownInputLock 정확히 한 번 해제). 드래그 중 목록이 갱신돼도 오류 없음.
- "거기엔 놓을 수 없어."는 StorageController 인스펙터 문자열 필드로 추가("옮길 수 없어."는 W2-4 필드를 재사용).
- 강화 연출 변경(RenovationController 와 NestAppearanceController 만 수정, 드래그와 별도 커밋): 구매 성공 → 강화 창을 연 채로 1초 프리징(closeDelay 의 의미를 프리징 시간으로 바꾸고 기본값·씬 값 1.0) → 창 닫힘 → 지연 없이 연기(smokeDelayAfterClose 기본값·씬 값 0) → scaleDelay(0.25초) 뒤 크기 변경. 프리징 중에는 행 클릭(추가 구매), [닫기], B, Esc 사용자 입력을 모두 무시(예약된 자동 닫기와 OnDisable 정리는 막지 않음, TryPurchase 가 다시 불리지 않음). 실패 구매는 프리징·닫기 없음. closeScreenOnUpgrade 가 꺼져 있으면 프리징·닫기 없이 바로 연기. TownInputLock 규칙은 기존 그대로(최종 count 0). 씬 로드와 TEMP: Set Levels 에서는 연출 없음. 시간 값은 인스펙터 값으로 둔다.
- 화면·컨트롤러는 IStorageContainer 만 쓴다. UnityEngine.UI 는 뷰에서만. 가방은 InventoryProvider.Current(IInventory)로만.

[범위 밖]
- 회전, 정렬, 놓을 수 있는 칸 미리 보기, 가방 안 칸 지정 재배치, 창고 보관 효과, 저장·불러오기, 구매 화면·외형(W2-2, W2-3. 위 강화 연출 변경 제외), GameManager 연동, 01_Nest 수정
- Scripts/Core, IInventory, 총명 파일·프리팹, ProjectSettings, Packages, Storage/·RenovationController.cs·NestAppearanceController.cs 밖의 W2-1~W2-3 파일 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (가방→창고 드래그와 origin / 창고 재배치(자기 겹침 허용, 겹침·범위 밖 되돌림, 같은 자리 무반응) / 창고→가방 드래그와 가방 가득 / 가방→가방·영역 밖 무변화 / 고스트와 흐림 / 클릭과 구분 / 중단 처리와 잠금 누수 없음 / 총량 보존 표 / IStorageContainer 만 사용과 파일 무변경 / 강화 연출: 창을 연 채 1.0초 프리징(그 동안 입력 무시) → 닫힘 → 연기 → +0.25초 크기 변경, 잠금 count 0, 실패 구매·옵션 off·재로드 동작)
- Unity MCP 로 03_Settlement 를 Play 하고 F1 디버그 패널로 물건을 넣어 조작, 칸 좌표·개수·문구를 보고서에 첨부. 포인터 이벤트 주입으로 확인했다면 실제 마우스 드래그는 미검증으로 적는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #84 댓글에 올림. 미검증 항목 명시.
```
