# 작업 지시서 (Kiro → Codex) — 병현 2주차 W2-1: 둥지 상태와 업그레이드 구매 로직

## Issue 번호 / 목표
- Issue: #46
- 목표: 둥지 개조의 **데이터와 구매 로직**을 만든다. 둥지 업그레이드 2종(**창고 확장**, **지붕 수리**)을 정의하고, 도토리와 수리 재료를 내고 구매하면 둥지 상태가 바뀌게 한다.
- 이 단계는 **화면과 무관한 로직**이다. `01_Nest` 씬에서 플레이어가 상호작용하는 부분, 개조 UI, 취침 이벤트, 창고 구현은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/Nest/` (신규 하위 폴더. 상점용 `Scripts/Settlement/` 파일과 섞지 않는다)
- 데이터: `Assets/_Project/Data/Nest/` (신규)
- 씬·프리팹: 없음 (검증은 Sandbox 샌드박스 씬 또는 임시 씬에서 하고 저장하지 않는다)

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Scripts/Core/Inventory/InventoryProvider.cs`: `Current`, `HasInventory`
  - `Scripts/Core/Inventory/IInventory.cs`: `Acorns`, `SpendAcorns`, `GetItems`, `Remove`
  - `Scripts/Core/Items/ItemData.cs`
- 선행 작업(의존): SM 공통 API, SM-2(`InventoryProvider`), 총명 Step 1(`PlayerInventory`, `GridInventory`) 병합 완료. 병현 Step 1(PR #41) 병합 완료. 병현 Step 2(상점, Issue #42)와는 독립이다.
- 참고: 총명의 `PlayerInventory`는 `Awake`에서 `InventoryProvider`에 스스로 등록한다. 구매 로직은 `PlayerInventory`나 `GridInventory`를 **직접 참조하지 않고** `InventoryProvider.Current`(`IInventory`)만 쓴다.
- 규칙: `AGENTS.md` 6장. 다른 씬이나 상시 서비스 오브젝트를 인스펙터로 참조하지 않는다.

## 구현 범위

### 해야 할 것
- `NestUpgradeData` (`Scripts/Settlement/Nest/`, `ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Nest Upgrade")]`): 업그레이드 한 종류를 정의한다.
  - `id`(고유 문자열), `displayName`, `description`(`TextArea`), `icon`(`Sprite`, 비어 있어도 된다. 개조 화면(W2-2)이 쓴다), `maxLevel`(≥1)
- `NestUpgradeIds` (정적 클래스, 상수 `StorageExpand = "storage_expand"`, `RoofRepair = "roof_repair"`): W2-2, W2-3이 업그레이드를 id로 찾을 때 쓴다. 두 에셋의 `id`는 이 값과 같다.
  - 단계별 비용 목록 `levels`: 각 단계에 `acornCost`(≥0)와 `materials`(재료 `ItemData`와 개수 쌍의 목록)
  - 단계별 효과값 `effectValue`(float). 그 단계에 **도달했을 때의 누적 값**이다(0단계는 0). 의미는 업그레이드마다 다르다(창고 확장은 누적 추가 행 수, 지붕 수리는 수리 여부).
- `NestState` (일반 C# 클래스, 네임스페이스 없음): 업그레이드 `id`별 현재 레벨을 보관한다.
  - `GetLevel(string id)`, 레벨 설정은 구매 로직만 한다. 기본 레벨은 0.
  - `event Action<string, int> OnUpgradeLevelChanged`(id, 새 레벨).
- `NestStateProvider` (정적 클래스, 네임스페이스 없음): `NestState Current`를 제공한다. 첫 접근 때 만들고, `SubsystemRegistration`에서 초기화해 Play마다 깨끗하게 시작한다. 씬을 넘어도 유지되도록 MonoBehaviour나 `DontDestroyOnLoad`를 쓰지 않는다.
- `NestUpgradeService` (정적 클래스 또는 일반 클래스): 구매를 처리한다.
  - `CanPurchase(NestUpgradeData upgrade, out string reason)`: 이미 최대 레벨, 인벤토리 없음(`InventoryProvider.HasInventory` false), 도토리 부족, 재료 부족이면 false와 사유를 돌려준다. 재료 개수는 `GetItems()`에서 같은 `ItemData` 참조의 개수를 센다.
  - `TryPurchase(NestUpgradeData upgrade, out string reason)`: 다음 레벨의 비용을 낸다. **전부 성공하거나 아무것도 바뀌지 않아야 한다.** 도토리를 먼저 쓰고 재료 제거가 실패하면 도토리를 되돌리는 방식이 아니라, **모든 조건을 먼저 확인한 뒤** 도토리 차감과 재료 제거를 실행한다. 성공하면 `NestState`의 레벨을 올린다.
  - 재료는 `IInventory.Remove(item)`을 개수만큼 호출해 제거한다.
  - 실패 원인을 값으로도 돌려준다(W2-2의 대사 선택용): `[Flags] enum NestPurchaseBlock { None = 0, MaxLevel = 1, NoInventory = 2, NotEnoughAcorns = 4, NotEnoughMaterials = 8 }`와 `NestPurchaseBlock GetBlock(NestUpgradeData upgrade)`. `None`이면 구매할 수 있다. `CanPurchase`·`TryPurchase`의 사유 문자열은 이 값에서 만든다. 도토리만 부족하면 "도토리 부족", 재료만 부족하면 "재료 부족", 둘 다 부족하면 "도토리 부족, 재료 부족"이다.
- 업그레이드 에셋 2개 (`Data/Nest/`):
  - 창고 확장: `maxLevel` 2, 단계별 도토리 비용과 재료(총명님이 `Data/Items/`에 올린 실제 수리 재료 `Item_screw`(나사)와 `Item_nail`(못)를 **참조만** 한다), `effectValue`는 누적 추가 행 수(창고 그리드는 가로 12칸 고정이고 단계마다 2행이 늘어난다. 칸 수는 W2-3이 정한다). 값(병현 확정): 1단계 도토리 300 + 나사 3 + 못 5(효과값 2), 2단계 도토리 1000 + 나사 5 + 못 8(효과값 4)
  - 지붕 수리: `maxLevel` 1, 도토리 비용과 재료, `effectValue`는 1(수리됨). 값(병현 확정): 도토리 1000 + `Item_cloth`(헝겊) 4 + `Item_cotton`(솜) 8
  - 비용과 효과값은 병현이 정한 초기 값이다(밸런스는 이후 조정). 재료는 에셋 참조이므로 총명님이 아이템 값을 바꿔도 업그레이드 에셋은 그대로 쓴다. `Data/Items/`의 에셋은 읽기만 하고 수정하지 않는다. 업그레이드 에셋 이름에 TEMP를 표시한다.
- 효과는 **값 조회만** 제공한다: `NestUpgradeData.GetEffect(int level)`. 실제로 창고 용량이나 취침 이벤트에 반영하는 일은 이후 단계다.
- 확인용 `NestPurchaseDebug_TEMP` (`MonoBehaviour`, 컨텍스트 메뉴 시나리오): 업그레이드를 구매 시도하고 결과와 사유를 콘솔에 기록한다. 이름과 주석에 TEMP를 표시한다.

### 하지 말아야 할 것 (범위 밖)
- `01_Nest` 씬 수정, 상호작용 지점·UI·메뉴, 플레이어 입력
- 창고 구현, 취침 이벤트, 업그레이드 효과를 게임에 반영하는 일, 가구
- 월세, 상점 로직(Step 2), 아이템 데이터 정의(총명)
- `PlayerInventory`·`GridInventory` 직접 참조, `Scripts/Core/` 수정, `ItemData` 수정
- `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 처음에는 두 업그레이드의 레벨이 0이다.
  2. 도토리와 재료가 충분하면 구매가 성공하고 레벨이 1 오르며, 도토리와 재료가 정확히 비용만큼 줄어든다.
  3. 도토리가 부족하면 구매가 실패하고 사유가 "도토리 부족"이며 아무것도 변하지 않는다.
  4. 재료가 부족하면 구매가 실패하고 사유가 "재료 부족"이며 도토리와 재료 모두 그대로다(부분 차감이 없다).
  5. 최대 레벨에서 더 구매할 수 없다.
  6. `InventoryProvider`에 인벤토리가 없을 때 예외 없이 실패와 사유를 돌려준다.
  7. 같은 재료를 여러 개 요구하는 단계에서 개수가 정확히 제거된다.
  8. `OnUpgradeLevelChanged`가 성공한 구매에서만 한 번 발생한다.
  9. Play를 다시 시작하면 `NestState`가 초기화된다.
  10. 구매 코드가 `PlayerInventory`·`GridInventory`를 직접 참조하지 않는다.
  11. 콘솔에 의도한 실패 로그 외의 오류·경고가 없다.
  12. 업그레이드 에셋 값이 이 지시서와 같다: 창고 확장 1단계 도토리 300 + 나사 3 + 못 5(효과값 2), 2단계 도토리 1000 + 나사 5 + 못 8(효과값 4), 지붕 수리 도토리 1000 + 헝겊 4 + 솜 8(효과값 1). `GetEffect(0)`은 0이다.
  13. 도토리와 재료가 모두 부족하면 `GetBlock`에 `NotEnoughAcorns`와 `NotEnoughMaterials`가 함께 있고 사유가 "도토리 부족, 재료 부족"이며 아무것도 변하지 않는다. 두 에셋의 `id`가 `NestUpgradeIds`의 값과 같다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 Play하고 임시 `PlayerInventory`(검증용, 저장하지 않음)에 도토리와 재료를 넣어 시나리오를 실행한다. `03_Settlement`의 F1 디버그 패널로 도토리와 재료(`Item_screw` 등)를 넣어도 된다(씬은 저장하거나 변경하지 않는다). 결과와 도토리·재료 수치를 보고서에 붙인다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (`NestStateProvider`를 정적 클래스로 둔 것은 이 지시서가 정한 초기 설계다. 이후 저장·불러오기가 필요해지면 SM과 위치를 다시 정한다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 시각 에셋 없음. 업그레이드 `ScriptableObject` 에셋만 만든다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 2주차 W2-1(둥지 상태와 업그레이드 구매 로직) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #46 본문과 최신 댓글
- Docs/Handoffs/week2-byeonghyeon-w2-1-nest-upgrade.md
- Docs/Handoffs/week2-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Settlement/Nest/: NestUpgradeIds(정적 상수: StorageExpand="storage_expand", RoofRepair="roof_repair", 두 에셋의 id 와 같다), NestPurchaseBlock([Flags] enum: None, MaxLevel, NoInventory, NotEnoughAcorns, NotEnoughMaterials)와 NestUpgradeService.GetBlock(upgrade)(사유 문자열은 이 값에서 만든다. 둘 다 부족하면 "도토리 부족, 재료 부족"), NestUpgradeData(ScriptableObject: id, displayName, description, icon(Sprite, 비어도 됨), maxLevel, 단계별 acornCost + materials(ItemData, count), effectValue, GetEffect(level)), NestState(레벨 보관, OnUpgradeLevelChanged), NestStateProvider(정적, SubsystemRegistration 초기화), NestUpgradeService(CanPurchase / TryPurchase).
- TryPurchase 는 모든 조건(최대 레벨, 인벤토리 존재, 도토리, 재료)을 먼저 확인한 뒤 SpendAcorns 와 Remove 를 실행. 부분 차감 금지. 실패 시 사유 문자열을 돌려준다.
- 인벤토리는 InventoryProvider.Current(IInventory)로만 접근. PlayerInventory/GridInventory 직접 참조 금지.
- Data/Nest/ 에 업그레이드 에셋 2개(창고 확장 maxLevel 2, 지붕 수리 maxLevel 1, 초기 비용·재료는 Data/Items 의 실제 수리 재료를 참조만 한다(수정 금지): 창고 확장 1단계 도토리 300 + Item_screw 3 + Item_nail 5(효과값 2), 2단계 도토리 1000 + Item_screw 5 + Item_nail 8(효과값 4) / 지붕 수리 도토리 1000 + Item_cloth 4 + Item_cotton 8(효과값 1). 효과값은 그 단계 도달 시의 누적 값이고 창고 확장은 누적 추가 행 수, GetEffect(0)=0). 확인용 NestPurchaseDebug_TEMP(컨텍스트 메뉴 시나리오).

[범위 밖]
- 01_Nest 씬 수정, 상호작용·UI, 창고, 취침 이벤트, 효과를 게임에 반영, 월세, 상점 로직
- Scripts/Core / ItemData 수정, ProjectSettings / Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~13 통과 (초기 레벨 0, 성공 시 정확한 차감과 레벨 증가, 도토리·재료 부족 시 변화 없음, 최대 레벨, 인벤토리 없음, 같은 재료 여러 개, 이벤트 1회, Play 재시작 초기화, 직접 참조 없음, 콘솔, 에셋 값 일치, 도토리·재료 동시 부족, id 상수)
- Unity MCP 로 Play 하여 임시 PlayerInventory 로 시나리오 실행, 수치를 보고서에 첨부. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #46 댓글에 올림. 미검증 항목 명시.
```