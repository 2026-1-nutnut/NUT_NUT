# 작업 지시서 (Kiro → Codex) — 총명 3주차 W3-1: 가방 종류별 칸 수 + 그리드 UI 축소 + 아래로 확장
## Issue 번호 / 목표
- Issue: #71
- 목표: 가방 종류마다 칸 수가 다르고, 가방을 바꾸면 인벤토리가 새 크기로 바뀐다. 시작 가방과 UI 칸을 작게 줄이고, 칸이 늘어나면 그리드가 **아래로** 늘어난다.
- 이 단계는 **가방 데이터, 교체 API, UI 크기·확장 방향**까지다. 가방을 얻는 방법(드랍·구매), 가방 무게·이동속도 효과, 버리기, 줍기 UI는 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Inventory
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Inventory/` (`GridInventory.cs`, `PlayerInventory.cs`, 신규 `BagData.cs`, `InventoryDebugHarness_TEMP.cs`), `Assets/_Project/Scripts/UI/Inventory/`
- 데이터: `Assets/_Project/Data/Bags/` (신규 폴더, 신규 에셋)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity`
- 프리팹: `Assets/_Project/Prefabs/UI/InventoryPanel.prefab`, `Assets/_Project/Prefabs/UI/BagSlot.prefab`
- **수정 금지**: `Scripts/Core/` (특히 `IInventory`), `Scripts/Player/`, `Scripts/Raid/`, `Scripts/Settlement/`, `ProjectSettings`, `Packages`, 다른 담당의 씬.
## 관련 API / 선행 작업
- 관련 공통 API: `IInventory`(Core). **변경하지 않는다.** 크기 변경 기능은 `GridInventory`/`PlayerInventory`에만 둔다. 상점 등 다른 코드는 `IInventory`만 쓰므로 영향이 없어야 한다.
- 선행 작업(의존): 1주차 Step 1~2(그리드 인벤토리, 인벤토리 UI), 2주차 W2-1(아이템 데이터)
- 현재 구조(develop):
  - `GridInventory`: 생성자에서 정한 `BagWidth`/`BagHeight`(읽기 전용), `Placements`, `TryAdd`, `TryMove` 등. 아이템 배치는 첫 빈칸(행 우선)에 자동으로 들어간다.
  - `PlayerInventory`: `bagWidth=4`, `bagHeight=3`(직렬화), `GridInventory`를 지연 생성, `Awake`에서 `InventoryProvider`에 등록한다.
  - `BagGridUI`: `cellSize` 112×112, `spacing` 2, `maxDisplaySize` 568×348, 넘치면 스크롤. 드래그 이동·자석 스냅·R 회전·Esc 취소·볼주머니 드래그가 이미 있다.
- 규칙: `AGENTS.md` 6장.
## 구현 범위
### 해야 할 것
- `BagData` (`Scripts/Inventory/BagData.cs`, `ScriptableObject`, 전역 네임스페이스, `CreateAssetMenu "NutNut/Bag Data"`): `id`, `displayName`, `description`, `[Min(1)] width`, `[Min(1)] height`, 선택 `Sprite icon`.
- `Data/Bags/` 에셋 3개(값은 시작값이며 총명이 플레이 느낌으로 조정한다): `Bag_Starter`(4×3), `Bag_Medium_TEMP`(5×4), `Bag_Large_TEMP`(6×5). 최종 칸 수는 보고서에 적는다.
- `GridInventory` 확장 (`IInventory`에는 넣지 않는다):
  - `BagWidth`/`BagHeight`를 클래스 안에서만 바꿀 수 있게 하고(`private set`), `CanResizeBag(int width, int height)`와 `TryResizeBag(int width, int height)`를 제공한다.
  - **새 크기 안에 기존 아이템이 전부 들어갈 때만** 크기를 바꾼다(아이템 위치·회전은 바꾸지 않는다. 자동 재배치와 일부만 옮기기는 하지 않는다). 하나라도 벗어나면 `false`를 반환하고 아무것도 바꾸지 않는다. 볼주머니는 가방과 독립이므로 영향받지 않는다.
  - 성공하면 `OnInventoryChanged`를 한 번 발생시킨다.
- `PlayerInventory` 확장:
  - 인스펙터 `startingBag`(`BagData`). 지정되어 있으면 그 크기로 시작하고, 비어 있으면 기존 `bagWidth`/`bagHeight`(기본 4×3)로 시작한다(기존 씬이 깨지지 않게).
  - `CurrentBag`(`BagData`, 폴백으로 시작했으면 `null`), `CanEquipBag(BagData)`, `TryEquipBag(BagData)`, `event Action<BagData> OnBagChanged`.
  - `TryEquipBag`은 `GridInventory.TryResizeBag`를 쓴다. 실패하면 `CurrentBag`와 크기가 그대로여야 한다.
- UI (`BagGridUI`, `InventoryUI`, `InventoryPanel.prefab`):
  - 기본 셀 크기를 **약 75%** 로 줄인다(112 → 84, `spacing`은 비율에 맞게). 6열이 가로 스크롤 없이 `maxDisplaySize` 안에 들어가야 한다.
  - 가방 크기가 바뀌면(`OnBagChanged` 또는 크기 변화 감지) 슬롯과 배치가 즉시 새로 그려진다.
  - **칸이 늘어나면 아래로 늘어난다**: 그리드의 위쪽·왼쪽 기준점은 고정하고, 행이 늘면 아래쪽으로 늘어난다. 패널 높이가 `maxDisplaySize.y`를 넘으면 세로 스크롤을 쓴다(기존 스크롤 로직 유지).
  - 아이템이 있는 칸의 위치·모양이 크기 변경 전후로 같아야 한다(그리드 좌표 `(0,0)`은 항상 왼쪽 위).
- `Sandbox_Inventory`: 가방 교체를 눈으로 확인할 TEMP 방법을 둔다(예: 1/2/3 키로 `Bag_Starter`/`Bag_Medium_TEMP`/`Bag_Large_TEMP` 교체. 새 Input System만 쓴다). 이름에 TEMP를 표시한다.
- `InventoryDebugHarness_TEMP`에 검사 추가: 확장 성공, 아이템이 벗어나는 축소 거부(상태 불변), 축소 가능한 경우 성공, `OnInventoryChanged` 호출 횟수, 볼주머니 불변.
### 하지 말아야 할 것 (범위 밖)
- 가방 획득(드랍·구매·상점 연동), 가방 무게·이동속도 효과, 가방 강화 UI
- 아이템 버리기, 줍기 가능 테두리, 줍기 게이지(각각 W3-4, W3-3)
- `IInventory` 변경, 일부 아이템만 옮기는 교체, 자동 재정렬
- 마을·약탈 씬에 `PlayerInventory`를 넣는 작업(병현 W3-2, 재웅 W3-4)
- 다른 담당 폴더와 씬 수정, 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. `BagData` 에셋 3종이 있고 `PlayerInventory.startingBag`으로 시작 가방이 정해진다. 지정하지 않으면 기존 4×3으로 시작한다.
  2. `TryEquipBag`으로 더 큰 가방으로 바꾸면 `BagWidth`/`BagHeight`가 새 값이 되고 기존 아이템의 위치·회전이 그대로이며 `OnInventoryChanged`가 발생한다.
  3. 새 크기 밖에 아이템이 있으면 `TryEquipBag`이 `false`이고 크기, `CurrentBag`, 아이템 배치가 모두 그대로다. 아이템이 전부 들어가는 작은 가방으로는 바뀐다.
  4. 볼주머니는 가방 교체와 무관하게 유지된다.
  5. UI 셀이 기존의 약 75% 크기이고, 6×5 가방이 가로 스크롤 없이 표시된다.
  6. 가방을 바꾸면 UI가 즉시 갱신되고, 행이 늘면 **아래로** 늘어난다. 위쪽 기준점이 움직이지 않는다.
  7. 드래그 이동, R 회전, Esc 취소, 볼주머니 드래그가 새 셀 크기에서도 정상 동작한다(1주차 Step 2 기능이 깨지지 않는다).
  8. `IInventory` 시그니처가 바뀌지 않았고, `Scripts/Settlement/`(상점)가 수정 없이 컴파일된다.
  9. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 `Sandbox_Inventory`를 재생하고, 가상 키보드·마우스(`InputSystem.AddDevice`와 `QueueStateEvent`)로 가방 교체와 드래그를 실제 입력 경로로 재현한다. 값을 직접 덮어쓰지 않는다.
  - 가방별 `BagWidth`/`BagHeight`, 교체 성공·거부 결과, 셀 크기와 그리드 렌더 영역 수치를 보고서에 붙인다.
  - 사람이 보는 UI 느낌(칸 크기가 적당한지, 아래로 늘어나는 모습)은 담당자 확인이 필요하다. 확인하지 못했다면 **사람 확인 필요(미검증)** 으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.**
## SM 결정이 필요한 항목
- 없음. 다음은 이 지시서가 정한 시작값이며 총명이 조정한다: 가방 3종의 칸 수(4×3, 5×4, 6×5), UI 셀 크기(약 75%).
- 이 단계에서 `IInventory`는 바꾸지 않는다. 상점 등이 크기를 알아야 하면 Issue에 보고한다.
## 에셋(모델·텍스처·머티리얼) 처리
- UI는 기존 `InventoryPanel`을 그대로 쓰고 임시 스프라이트·색을 쓴다. 최종 UI 아트는 윤주의 작업(#76)을 W3-5에서 반영한다.
- 가방 아이콘(`BagData.icon`)은 비워 둔다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 총명 3주차 W3-1(가방 종류별 칸 수 + 그리드 UI 축소 + 아래로 확장) 작업을 진행해줘.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #71 본문과 최신 댓글
- Docs/Handoffs/week3-chongmyeong-w3-1-bag-resize.md
- Docs/Handoffs/week3-dev-roadmap.md
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
- Scripts/Inventory/BagData.cs: ScriptableObject(id, displayName, description, width, height, 선택 icon). Data/Bags/ 에 Bag_Starter(4x3), Bag_Medium_TEMP(5x4), Bag_Large_TEMP(6x5) 에셋.
- GridInventory: BagWidth/BagHeight 를 private set 으로 바꾸고 CanResizeBag / TryResizeBag 추가. 새 크기에 기존 아이템이 전부 들어갈 때만 변경(위치·회전 불변, 자동 재배치·일부 이동 없음). 실패하면 상태 불변. 성공 시 OnInventoryChanged 1회. 볼주머니는 영향 없음. IInventory 는 바꾸지 않는다.
- PlayerInventory: startingBag(BagData, 비면 기존 bagWidth/bagHeight 4x3 폴백), CurrentBag, CanEquipBag, TryEquipBag, OnBagChanged. 실패 시 CurrentBag/크기 불변.
- UI: BagGridUI 기본 셀 크기를 약 75%(112→84, spacing 비율 조정)로 줄이고 6열이 가로 스크롤 없이 maxDisplaySize 안에 들어가게. 가방이 바뀌면 즉시 다시 그리기. 칸이 늘면 위·왼쪽 기준점 고정, 아래로 늘어나고 maxDisplaySize.y 초과 시 세로 스크롤(기존 스크롤 유지). InventoryPanel.prefab 반영.
- Sandbox_Inventory: TEMP 가방 교체 확인용(1/2/3 키 등, 새 Input System). InventoryDebugHarness_TEMP 에 확장 성공 / 벗어나는 축소 거부(상태 불변) / 가능한 축소 성공 / 호출 횟수 / 볼주머니 불변 검사 추가.
[범위 밖]
- 가방 획득·무게·이동속도 효과, 버리기, 줍기 테두리·게이지, IInventory 변경, 일부 아이템만 옮기는 교체, 자동 재정렬, 마을·약탈 씬에 PlayerInventory 넣기
- Scripts/Core, Scripts/Player, Scripts/Raid, Scripts/Settlement, 다른 담당 씬 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages 변경 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (BagData 3종·시작 가방, 확장 시 위치·회전 유지, 벗어나는 축소 거부와 상태 불변, 볼주머니 유지, 셀 75%·6열 스크롤 없음, 즉시 갱신과 아래로 확장, 기존 드래그·회전·취소·볼주머니 동작 유지, IInventory 불변·상점 컴파일, 콘솔 깨끗)
- Unity MCP 로 Sandbox_Inventory 재생, 가상 키보드·마우스(AddDevice + QueueStateEvent)로 실제 입력 경로 검증, 가방별 크기·교체 결과·셀 수치를 보고서에 첨부. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. UI 느낌을 확인하지 못했다면 사람 확인 필요(미검증)로 명시. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #71 댓글에 올림. 미검증 항목 명시.
```