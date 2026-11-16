# 작업 지시서 (Kiro → Codex) — 병현 2주차 W2-2: 작업대와 개조 화면

## Issue 번호 / 목표
- Issue: #81
- 목표: 둥지 안 **작업대**에서 열리는 **개조 화면**을 만들어, 업그레이드 2종(창고 확장, 지붕 수리)을 구매할 수 있게 한다.
  - 개조 화면은 상점 화면과 같은 구조다(왼쪽 안내 자리, 오른쪽 목록, 행에 올리면 커지고 좌클릭으로 구매). 왼쪽 자리에는 두더지 대신 올려 둔 업그레이드의 아이콘과 설명이 뜨고, 구매 실패·성공 대사는 병현(다람쥐)의 말투로 그 아래에 뜬다.
  - 이 단계에서 구매는 `NestState`의 레벨만 바꾼다. **집·창고의 겉모습 변화와 연기는 W2-3이다.**
- 둥지는 **`03_Settlement` 안의 둥지 내부**(Step 5의 `NestInterior_TEMP`)를 그대로 쓴다. `01_Nest.unity`는 만들거나 수정하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영). **W2-1(Issue #46)이 병합된 뒤에 시작한다.**

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/Nest/Renovation/` (신규): 개조 화면 로직·뷰·대사 데이터 클래스, 에디터 셋업 메뉴
  - `Assets/_Project/Scripts/Settlement/Nest/`의 W2-1 파일, `Scripts/Settlement/NestRoom/`의 Step 5 파일은 **읽기만** 한다.
- 데이터: `Assets/_Project/Data/Nest/` (신규 에셋 추가: 개조 대사 세트). W2-1의 업그레이드 에셋은 읽기만 한다.
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가: `Workbench_TEMP`(작업대)와 그 자식 `InteractPoint_Workbench`, `RenovationCanvas_TEMP`와 개조 화면, `RenovationController`. 둥지 안 배치는 `NestInterior_TEMP`의 자식으로 둔다.
  - 기존 오브젝트는 수정·삭제하지 않는다(계층을 바꾸는 일은 W2-3).
- 프리팹: 새로 만들지 않는다(씬 오브젝트).
- 카메라(`TownCamera`)는 병현이 직접 만든다. 건드리지 않는다.

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Scripts/Core/Inventory/InventoryProvider.cs`, `IInventory.cs`: `Acorns`, `GetItems`, `OnInventoryChanged`
  - `Scripts/Core/Items/ItemData.cs`
- 선행 작업(의존):
  - W2-1: `NestUpgradeData`(`id`, `displayName`, `description`, `icon`, `maxLevel`, 단계별 비용·재료, `GetEffect`), `NestUpgradeIds`, `NestState`/`NestStateProvider`(`GetLevel`, `OnUpgradeLevelChanged`), `NestUpgradeService`(`GetBlock`, `CanPurchase`, `TryPurchase`), `NestPurchaseBlock`. 이름이 실제 구현과 다르면 구현을 따르고 보고서에 적는다.
  - Step 3: `TownInputLock`, `TownInteractable`, `TownPlayerTemp`. Step 4: 상점 화면 구조(`ShopView_TEMP`, `ShopController`, `ShopRowHover_TEMP`). Step 5: `NestInterior_TEMP`, 디버그 패널(F1).
- 인벤토리는 `InventoryProvider.Current`(`IInventory`)로만 접근한다. `PlayerInventory`·`GridInventory`를 직접 참조하지 않는다.
- 규칙: `AGENTS.md` 6장. 씬 전환 금지(`SceneManager.LoadScene` 금지).

## 구현 범위

### 해야 할 것

#### 1. 작업대 — `Workbench_TEMP`
- 위치: 창고(`Storage_TEMP`) 바로 옆 벽 쪽(예: 둥지 중심 기준 +X 3.6m, +Z 2.9m 부근. 실제 값은 씬에서 창고 크기와 벽 위치를 읽어 정한다). **창고가 최대 크기(1.69배)가 되어도 겹치지 않도록** 창고 폭의 절반(약 1.35m) + 작업대 폭의 절반 + 여유를 둔다. 침대·출구·벽과도 겹치지 않는다. 작업대의 `forward`는 방 중심을 향한다.
- 모양: 임시 큐브(예: 1.4 × 1.0 × 0.8m)와 정면 표시(작은 큐브). 이름에 TEMP. **크기는 업그레이드로 변하지 않는다.**
- `InteractPoint_Workbench`: 작업대의 자식(앞쪽 약 1.8m), `TownInteractable`(라벨 `Renovate`), `SphereCollider`(Is Trigger, 반지름 1.5). 반경이 크기에 끌려가지 않도록 `interactRadius`를 1.5로 명시한다.
- 작업대의 위치는 W2-3이 집·창고 크기에 맞춰 다시 계산한다. 이 단계에서는 고정 위치면 된다.

#### 2. 개조 화면 — `Scripts/Settlement/Nest/Renovation/`
- 로직과 표시를 분리한다(상점과 같은 방식): `RenovationController`(로직), `IRenovationView`(표시 인터페이스와 사용자 입력 이벤트), `RenovationView_TEMP`(UGUI 간이 구현). `UnityEngine.UI`는 뷰에서만 쓴다. 뷰를 다른 구현으로 바꿔도 로직이 그대로 돌아야 한다.
- **열기:** `InteractPoint_Workbench`의 E, 또는 디버그 **B 키**(`Keyboard.current.bKey`). **닫기:** B, Esc, [닫기]. 열릴 때 `TownInputLock.Lock()`, 닫힐 때 `Unlock()`을 정확히 한 번씩(중복·누수 없음, 비활성·파괴 시 해제). `TownInputLock`이 이미 다른 화면 때문에 잠겨 있으면 B로 열지 않는다(자기 화면을 닫는 B는 허용). 디버그 패널(F1)이 열려 있으면 Esc는 디버그 패널이 먼저 처리한다(상점과 같은 방식을 따른다).
- 코드로 닫을 수 있는 `Close()`를 공개한다(W2-3이 구매 성공 뒤 닫기에 쓴다). 업그레이드가 성공했을 때 발생하는 `event Action<string> OnUpgradePurchased`(id)를 둔다.
- **화면 구성(상점과 같게, `RenovationCanvas_TEMP`: Screen Space Overlay, `CanvasScaler` 1920×1080, 상점과 같은 폰트와 패널 스타일):**
  - 왼쪽 **안내 자리**(상점의 두더지 자리와 같은 위치·크기): 아무것도 올리지 않았을 때는 **비어 있다**(이미지·텍스트 없음). 목록의 행에 마우스를 올리면 그 업그레이드의 **아이콘**(`NestUpgradeData.icon`, 없으면 임시 색 사각형)이 뜨고, **그 아래에 설명**(`description`)이 뜬다. 그 아래에 **대사 줄**이 있다(구매 시도 결과, 아래 대사 참조). 마우스가 행을 벗어나면 아이콘·설명·대사가 모두 사라진다.
  - 오른쪽 위: 도토리 표시(`IInventory.Acorns`, `OnInventoryChanged`로 갱신)와 [닫기]. Day 표시와 TEMP 버튼은 만들지 않는다.
  - 오른쪽 목록: 업그레이드 한 줄씩(`RenovationController`가 `NestUpgradeData[] upgrades`를 인스펙터로 받는다. 순서는 창고 확장, 지붕 수리). 스크롤은 필요 없다.
- **행 표시:** 이름, 현재 레벨(예: `Lv 0 / 2`), 다음 단계 비용: 도토리 `n`(내 도토리보다 크면 붉은색), 재료 `이름 보유/필요`(예: `나사 1/3`, 모자라는 재료는 붉은색). 보유 개수는 `GetItems()`에서 같은 `ItemData` 참조의 개수를 센다. 최대 레벨이면 비용 대신 **"최대 레벨"** 을 보여주고 행 전체를 **회색**으로 표시한다.
- **행 조작(상점의 구입 행과 같게):** 마우스를 올리면 행의 보이는 부분(자식 요소)이 커지고(`hoverScale` 기본 1.15, 0.1초, `unscaledDeltaTime`, 인스펙터 값), 클릭을 받는 영역은 원래 크기로 둔다(이웃 행 hover가 깜빡이지 않게). **좌클릭**(`PointerEventData.InputButton.Left`만)으로 1회 구매를 시도한다. 우클릭·가운데 클릭은 반응이 없다. 확인 팝업은 없다. 구매 뒤 목록이 갱신돼도 마우스가 그 행 위에 있으면 확대와 왼쪽 안내가 **유지**된다.
- **구매 시도(`NestUpgradeService.TryPurchase`) 결과와 대사.** 구매 시도 직후 왼쪽 안내의 **대사 줄**에 병현(다람쥐)의 대사를 보여준다. 대사 문구는 코드가 아니라 `NestRenovationDialogueSet`(`ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Nest/Renovation Dialogue Set")]`, `Data/Nest/`)에 두고, 상황마다 여러 줄 중 무작위로 고른다(줄이 하나면 그 줄).

  | 상황 | 조건 | 대사(초안) |
  | --- | --- | --- |
  | 도토리 부족 | `GetBlock`에 `NotEnoughAcorns`만 | "도토리가 부족해." |
  | 재료 부족 | `NotEnoughMaterials`만 | "재료가 모자라. 더 모아 와야겠어." |
  | 둘 다 부족 | 두 플래그 모두 | "도토리도 재료도 모자라." |
  | 구매 성공(창고 확장) | 성공, id가 `storage_expand` | "좋아, 더 넓어졌어!" |
  | 구매 성공(지붕 수리) | 성공, id가 `roof_repair` | "이제 비는 안 새겠지." |

  - 최대 레벨 행을 눌러도 아무 대사·변화가 없다. 인벤토리가 없으면(`NoInventory`) 대사 없이 콘솔 경고 한 줄만 남기고 오류를 내지 않는다.
  - 실패했을 때 도토리·재료·레벨은 변하지 않는다(W2-1의 보장). 성공하면 도토리, 재료 보유 수, 레벨, 행 표시가 바로 갱신된다. 시스템 메시지(토스트)는 없다.
- 개조 화면 코드는 외형 오브젝트를 만지지 않는다.
- 씬 구성은 Editor 메뉴(`NutNut > Town > Setup Renovation (TEMP)`)로 만든다. 여러 번 실행해도 이미 있는 오브젝트는 다시 만들지 않고 참조만 다시 연결한다(Step 4, 5의 셋업 메뉴와 같은 방식).

### 하지 말아야 할 것 (범위 밖)
- 집·창고의 겉모습 변화, 연기 효과, 가구 재배치, 씬 계층 변경(W2-3)
- 창고 그리드, 창고 화면, 가방↔창고 이동(W2-4, W2-5)
- 취침 이벤트(비 새기, 서리 등), 업그레이드 효과를 게임 규칙에 반영하는 일, 가구, 월세
- `GameManager` 연동과 단계 흐름, 씬 전환, `01_Nest.unity` 생성·수정
- 상점 로직·화면 변경, 두더지 대사 변경, `TownCamera` 변경
- `Scripts/Core/`, `ItemData`, `ProjectSettings`, `Packages`, 공용 `*.inputactions`, 총명·재웅 파일, W2-1 파일 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **작업대:** 창고 옆 벽 쪽에 있고 창고(최대 크기 1.69배 가정)·침대·출구와 겹치지 않으며 둥지 벽 안에 있다. `InteractPoint_Workbench`에서 E로 열린다. B 키로도 열리고 B·Esc·[닫기]로 닫힌다. 열려 있는 동안 이동과 E가 막히고, 여러 번 열고 닫은 뒤 `TownInputLock.IsLocked`가 false다(누수 없음). 다른 화면 때문에 잠겨 있을 때 B는 열지 않는다.
  3. **화면 구성:** 열었을 때 왼쪽 안내 자리가 비어 있다. 오른쪽에 업그레이드 두 줄(창고 확장, 지붕 수리)과 도토리, [닫기]가 보인다.
  4. **행 표시:** 이름, `Lv n / max`, 도토리 비용, 재료 `보유/필요`가 보이고 모자라는 항목은 붉은색이다. 값이 W2-1 에셋(창고 확장 1단계 도토리 300 + 나사 3 + 못 5 등)과 같다.
  5. **hover:** 행에 올리면 그 행의 보이는 부분이 1.15배로 커지고 왼쪽에 아이콘과 설명이 뜬다. 벗어나면 모두 사라진다. 이웃 행이 깜빡이지 않는다. 우클릭·가운데 클릭은 반응이 없다.
  6. **성공 구매:** 도토리와 재료가 충분할 때 창고 확장을 좌클릭하면 레벨 1, 도토리 -300, 나사 -3, 못 -5이고 대사 "좋아, 더 넓어졌어!"가 뜬다. 행의 레벨·비용이 다음 단계 값으로 바뀌고, 마우스가 그대로 행 위에 있으면 확대가 유지돼 연속 클릭이 된다. `OnUpgradePurchased`가 성공한 구매마다 한 번 발생한다.
  7. **실패 구매 3종:** 도토리만 모자라면 "도토리가 부족해.", 재료만 모자라면 "재료가 모자라. 더 모아 와야겠어.", 둘 다 모자라면 "도토리도 재료도 모자라."가 나오고 도토리·재료·레벨이 변하지 않는다.
  8. **최대 레벨:** 창고 확장 2단계, 지붕 수리 1단계 뒤에는 행이 회색이고 "최대 레벨"이 표시되며, 눌러도 아무 변화·대사가 없다.
  9. **연결 유지:** 취침(침대 E → 팝업 → 암전 → Day +1 → 기상), 출구 E, 마을↔둥지 이동(N 키, 마을의 둥지 지점 E)이 이전과 같이 동작한다. 기존 오브젝트의 인스펙터 참조가 끊기지 않았다(Missing 없음).
  10. **상태 유지:** Play 중 `03_Settlement`를 다시 로드(MCP)해도 레벨 상태가 유지되어 행이 그 레벨을 보여준다. Play를 다시 시작하면 모두 레벨 0이다.
  11. 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`·`GridInventory` 직접 참조가 없다. `UnityEngine.UI`는 뷰 파일에만 있다. W2-1 파일, 상점 파일, 총명·재웅 파일이 변경되지 않았다(diff로 확인).
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, F1 디버그 패널로 도토리와 재료를 넣어(씬 변경은 저장하지 않는다) 위 항목을 실제로 조작해 결과를 보고서에 붙인다. 대사는 화면에 나온 문구를 그대로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (둥지는 `03_Settlement` 안의 내부 공간을 쓰고, 마을 쪽 결정은 병현이 한다. `GameManager` 개편과 마을 연결은 3주차 W3-1(#75), W3-2에서 한다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. 기본 프리미티브와 UGUI 기본 요소로 만든다. 이름에 TEMP를 표시한다(`Workbench_TEMP`, `RenovationView_TEMP`, `RenovationCanvas_TEMP`).
- 대사 문구는 코드가 아니라 `NestRenovationDialogueSet` 에셋에 둔다. 업그레이드 아이콘 에셋은 없어도 된다(임시 색 사각형).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 2주차 W2-2(작업대와 개조 화면) 작업을 진행해줘. W2-1(Issue #46)이 develop 에 병합된 뒤에 시작한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #81 본문과 최신 댓글
- Docs/Handoffs/week2-byeonghyeon-w2-2-renovation.md
- Docs/Handoffs/week2-byeonghyeon-w2-1-nest-upgrade.md, Docs/Handoffs/week2-dev-roadmap.md
- 참고 구현: Scripts/Settlement/Shop/(ShopView_TEMP, ShopController, ShopRowHover_TEMP, Editor/ShopSceneSetup_TEMP), Scripts/Settlement/NestRoom/

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- 03_Settlement 의 둥지 내부(NestInterior_TEMP)를 그대로 쓴다. 01_Nest.unity 는 만들거나 수정하지 않는다. 씬 전환 금지.
- 작업대: Workbench_TEMP(임시 큐브, 크기 변하지 않음)를 창고 옆 벽 쪽에 둔다(창고가 최대 1.69배가 되어도 겹치지 않게, 침대·출구·벽과도). 자식 InteractPoint_Workbench(TownInteractable 라벨 Renovate, SphereCollider Is Trigger 1.5, interactRadius 1.5 명시). 기존 오브젝트와 계층은 건드리지 않는다.
- 개조 화면(Scripts/Settlement/Nest/Renovation/): RenovationController + IRenovationView + RenovationView_TEMP(UGUI는 뷰에서만). 열기 E 또는 B 키, 닫기 B·Esc·[닫기], TownInputLock Lock/Unlock 정확히 한 번씩, 다른 화면이 잠그고 있으면 B 로 열지 않음. 공개 Close() 와 event Action<string> OnUpgradePurchased(id). 상점과 같은 구조: 왼쪽 안내 자리(평소 비어 있음, 행에 올리면 업그레이드 아이콘 + 아래에 설명 + 그 아래 대사 줄), 오른쪽 도토리와 [닫기], 오른쪽 목록 업그레이드 두 줄(창고 확장, 지붕 수리). 행: 이름, Lv n/max, 도토리 비용, 재료 보유/필요(모자라면 붉은색), 최대 레벨이면 "최대 레벨" 회색. 행 hover 시 보이는 부분 1.15배 확대(0.1초 unscaled, 클릭 영역은 그대로), 좌클릭만 1회 구매(NestUpgradeService.TryPurchase), 확인 팝업 없음, 구매 뒤에도 hover 유지.
- 대사는 NestRenovationDialogueSet(ScriptableObject, Data/Nest/): 도토리 부족 "도토리가 부족해." / 재료 부족 "재료가 모자라. 더 모아 와야겠어." / 둘 다 "도토리도 재료도 모자라." / 성공(창고) "좋아, 더 넓어졌어!" / 성공(지붕) "이제 비는 안 새겠지." 최대 레벨 클릭은 반응 없음. 시스템 메시지 없음.
- Editor 셋업 메뉴 NutNut > Town > Setup Renovation (TEMP): 여러 번 실행해도 결과가 같고 이미 있는 오브젝트는 참조만 다시 연결.
- 인벤토리는 InventoryProvider.Current(IInventory)로만. PlayerInventory/GridInventory 직접 참조 금지.

[범위 밖]
- 집·창고 겉모습 변화·연기·가구 재배치·씬 계층 변경(W2-3), 창고 그리드·화면·이동(W2-4, W2-5), 취침 이벤트, 효과를 게임 규칙에 반영, GameManager 연동, 01_Nest 수정, 상점·TownCamera 변경
- Scripts/Core, ItemData, ProjectSettings, Packages, 총명·재웅 파일, W2-1 파일 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (작업대 배치와 잠금 누수 없음 / 화면 구성 / 행 표시 값 / hover / 성공 구매 수치와 이벤트 1회 / 실패 3종 대사 / 최대 레벨 / 취침·이동 유지와 참조 안 끊김 / 씬 재로드 상태 유지 / 금지 API 없음)
- Unity MCP 로 03_Settlement 를 Play 하고 F1 디버그 패널로 도토리·재료를 넣어 실제로 조작, 수치와 대사를 보고서에 첨부. 씬 변경은 지시된 오브젝트 외에는 하지 않는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #81 댓글에 올림. 미검증 항목 명시.
```
