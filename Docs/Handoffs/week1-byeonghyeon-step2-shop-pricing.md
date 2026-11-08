# 작업 지시서 (Kiro → Codex) — 병현 1주차 Step 2: 상점 로직 틀 + 일자별 시세 테이블

## Issue 번호 / 목표
- Issue: #42
- 목표: 고물상 시세와 상점 판매 목록의 **데이터·계산 로직 틀**을 만든다. 날짜(Day)마다 오름/내림/유지 3종 시세 테이블 중 하나가 정해지고, 아이템의 판매가가 `기본 시세 × 카테고리별 배율`로 계산되도록 한다. 실제 판매·구매 처리와 UI는 Step 3이므로 이 단계에 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`
- 기획 근거: `Docs/Planning/game-design-v0.12.md`의 "시세 변동 상점", "상점 구성"

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: `dev/Nest`
- 기준 커밋(base): `origin/develop` @ `3837648`
- Step 1(마을 그레이박싱)은 PR #41로 올라가 있고 **아직 develop에 병합되지 않았을 수 있다.** `dev/Nest`에는 Step 1 커밋(`1004b3a`)이 이미 있으므로 같은 브랜치에서 이어서 작업한다. Step 2 PR은 develop 대상으로 만들고, PR #41이 먼저 병합된 뒤 병합되는 순서임을 PR 설명에 적는다.

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/` (신규)
  - `Assets/_Project/Data/Shop/` (신규)
- 씬:
  - `Assets/_Project/Scenes/03_Settlement.unity` — **`ShopLogic` 오브젝트 하나를 추가하는 것만 허용.** 기존 오브젝트는 수정·삭제하지 않는다.
- 프리팹: 없음

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Assets/_Project/Scripts/Core/Items/ItemData.cs` (`baseValue`, `category`)
  - `Assets/_Project/Scripts/Core/Items/ItemCategory.cs` (`Food`, `Material`, `Luxury`, `Fun`, `Gear`)
- 선행 작업(의존):
  - SM 공통 API(Issue #8, 병합 완료)
  - 병현 Step 1(Issue #14, PR #41)
- 이 단계에서는 `GameManager`, `InventoryProvider`, `IInventory`를 사용하지 않는다. 현재 Day는 외부에서 숫자로 받는다(아래 "SM 결정이 필요한 항목" 참고).

## 구현 범위

### 해야 할 것

#### 1. 데이터 타입 — `Assets/_Project/Scripts/Settlement/` (전역 네임스페이스, 기존 코드 스타일)
- **`PriceTrend`** (enum): `Rising`, `Falling`, `Steady`
- **`ScrapPriceTable`** (`ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Shop/Scrap Price Table")]`):
  - `PriceTrend trend`
  - `CategoryMultiplier[] multipliers` — 직렬화 가능한 구조체 `CategoryMultiplier { ItemCategory category; float multiplier; }` (`multiplier`는 0 이상)
  - `float defaultMultiplier = 1f` — `multipliers`에 없는 카테고리에 쓰는 배율
  - `float GetMultiplier(ItemCategory category)`
- **`ShopTab`** (enum): `Gear`(장비점), `Material`(잡화점). 기획상 장비점과 잡화점은 한 상점에서 왼쪽 탭으로 전환한다.
- **`ShopCatalog`** (`ScriptableObject`, `[CreateAssetMenu(menuName = "NutNut/Shop/Shop Catalog")]`):
  - `ShopCatalogEntry[] entries` — 직렬화 가능한 구조체 `ShopCatalogEntry { ItemData item; int price; ShopTab tab; }` (`price`는 0 이상)
  - `IReadOnlyList<ShopCatalogEntry> GetEntries(ShopTab tab)` — 해당 탭의 항목만 반환(`item`이 null인 항목은 제외)
  - 구매가(`price`)는 고정값이다. 일자별 변동은 판매가(고물상 매입가)에만 적용한다.

#### 2. 계산 로직 — `ScrapPricing` (순수 C# 정적 클래스, `MonoBehaviour` 아님)
- `int SelectTableIndex(int seed, int day, int tableCount)`
  - 같은 `(seed, day)`면 **항상 같은 값**이 나와야 한다(씬을 다시 로드하거나 프로그램을 다시 실행해도 동일).
  - `seed`와 `day`를 정수 연산으로 섞어 `System.Random`의 시드로 쓰고 `Next(tableCount)`를 반환한다. 예: `unchecked(seed * 397 ^ day * 7919)`. 인접한 day에서 값이 한쪽으로 쏠리지 않도록 섞는 방식은 구현자가 정하되, 아래 완료 기준 4를 만족해야 한다.
  - **금지:** `UnityEngine.Random`(전역 상태를 바꿈), `HashCode.Combine`, `string.GetHashCode`(실행마다 값이 달라짐).
  - `tableCount <= 0`이면 `-1`을 반환한다. `day < 1`이면 1로 보정한다.
- `int CalculateSellPrice(ItemData item, ScrapPriceTable table)`
  - 판매가 = `baseValue × table.GetMultiplier(item.category)`를 **반올림**(`Math.Round(value, MidpointRounding.AwayFromZero)`)한 정수. 계산은 `double`로 한다.
  - 음수는 0으로 보정한다. `item` 또는 `table`이 null이면 `0`을 반환하고 오류를 던지지 않는다.

#### 3. 런타임 컴포넌트 — `SettlementShop` (`MonoBehaviour`)
- 인스펙터 필드:
  - `ScrapPriceTable[] priceTables` — 오름/내림/유지 3종을 넣는다.
  - `ShopCatalog catalog`
  - `int priceSeed` — 기본값은 고정 숫자(예: 20260101). 일자별 결과를 재현하기 위한 값이다.
  - `[Min(1)] int day = 1`
  - `int debugForceTableIndex = -1` — 0 이상이면 선택 로직을 무시하고 그 인덱스의 테이블을 쓴다(테스트용).
- 공개 멤버:
  - `int Day { get; }`, `ScrapPriceTable CurrentTable { get; }`
  - `void SetDay(int newDay)` — 1 미만이면 1로 보정. **값이 실제로 바뀌었을 때만** `OnPricesChanged`를 발생시킨다.
  - `int GetSellPrice(ItemData item)` — 현재 테이블 기준 판매가
  - `IReadOnlyList<ShopCatalogEntry> GetEntries(ShopTab tab)` — 카탈로그에 위임(카탈로그가 없으면 빈 목록)
  - `event Action OnPricesChanged`
- `priceTables`가 비어 있으면 `CurrentTable`은 null이고 `GetSellPrice`는 0이다. 이 경우 `OnValidate` 또는 `Awake`에서 경고를 한 번 남긴다.
- `priceTables`에 오름/내림/유지가 각각 하나씩 있는지 `OnValidate`에서 확인하고, 빠지거나 중복이면 경고한다.
- 씬 안 다른 오브젝트나 `GameManager`를 참조하지 않는다.

#### 4. 데이터 에셋 — `Assets/_Project/Data/Shop/`
- 시세 테이블 3개. 배율은 아래 값을 초기값으로 한다(밸런스는 4주차에 조정하므로 인스펙터에서 바꿀 수 있어야 한다).

| 에셋 | trend | Food | Material | Luxury | Fun | Gear |
| --- | --- | --- | --- | --- | --- | --- |
| `ScrapPrice_Rising` | Rising | 1.1 | 1.2 | 1.4 | 1.3 | 1.0 |
| `ScrapPrice_Falling` | Falling | 0.9 | 0.8 | 0.6 | 0.7 | 1.0 |
| `ScrapPrice_Steady` | Steady | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 |

- `TEMP_ShopGear.asset`: `Gear` 카테고리의 임시 `ItemData`(이름·`baseValue`는 임의). 카탈로그의 `Gear` 탭 항목을 채우는 용도다. `Data/Items/`(SM 소유)가 아니라 `Data/Shop/`에 만든다.
- `ShopCatalog_TEMP.asset`: `Gear` 탭에 `TEMP_ShopGear`, `Material` 탭에 `Data/Items/TEMP_TestMaterial`(읽기 전용 참조)을 넣는다. 구매가는 임의 값.

#### 5. 씬 배치 및 확인용 도구
- `03_Settlement.unity`에 빈 오브젝트 `ShopLogic`을 추가하고 `SettlementShop`을 붙인다. `priceTables`에 에셋 3개, `catalog`에 `ShopCatalog_TEMP`를 연결한다.
- `SettlementShopDebug_TEMP` (`MonoBehaviour`, 같은 오브젝트에 부착):
  - 인스펙터 필드: `SettlementShop shop`, `ItemData[] sampleItems`(`TEMP_TestFood`, `TEMP_TestLuxury`, `TEMP_TestMaterial`을 연결), `int logDays = 21`
  - `[ContextMenu]` "Log Prices": `shop.SetDay`를 1부터 `logDays`까지 바꿔 가며, 일마다 `Day`, 선택된 테이블의 `trend`, 샘플 아이템별 `이름 / category / baseValue / 배율 / 판매가`를 한 줄씩 콘솔에 출력한다. 끝나면 원래 Day로 되돌리고, 3종 테이블이 각각 몇 번 나왔는지 요약한다.
  - `[ContextMenu]` "Check Determinism": 1~`logDays` 일에 대해 `SelectTableIndex`를 두 번 호출해 결과가 같은지 확인하고 통과·실패를 로그로 남긴다.
  - 이 컴포넌트는 임시이므로 이름과 주석에 TEMP를 표시한다.

### 하지 말아야 할 것 (범위 밖)
- 판매·구매 처리, 도토리 증감, 인벤토리 접근(`InventoryProvider`, `IInventory`) — Step 3
- 상점 UI, 간이 UI, 상호작용(`InteractPoint_Shop` 연결) — Step 3 이후
- `GameManager` 연동(현재 Day를 자동으로 받아오기) — SM 합의 후 통합 단계
- 날씨에 따른 매입가 보정, 월세 마감일 연동, 창고 보관 시 약탈
- 시세 저장·불러오기, 시세 변동 연출
- 아이템 추가·수정(`Data/Items/`는 SM 소유). 실제 전리품 가격표는 3주차 "아이템 가치 설계"에서 다룬다.
- `Assets/_Project/Scripts/Core/` 수정, `ProjectSettings`·`Packages` 변경
- `03_Settlement.unity`의 기존 오브젝트 수정·삭제 (Step 1에서 만든 `Settlement_Greybox` 하위 포함)
- 문서 파일 커밋 (Kiro 담당)

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 새 스크립트가 컴파일되고, `03_Settlement`를 Play했을 때 콘솔에 오류·경고가 없다.
  2. `Data/Shop/`에 시세 테이블 3개, `TEMP_ShopGear`, `ShopCatalog_TEMP`가 있고 위 표의 배율이 들어 있다.
  3. "Check Determinism"이 1~21일 모두 통과한다. 같은 `priceSeed`로 "Log Prices"를 두 번 실행하면 일자별 테이블이 완전히 같다.
  4. 기본 `priceSeed`로 1~21일을 돌렸을 때 오름·내림·유지 **세 종류가 모두 한 번 이상** 나온다. 한 종류가 빠지면 기본 `priceSeed`를 바꿔서 해결한다.
  5. 판매가가 `반올림(baseValue × 배율)`과 일치한다. 예: `baseValue`가 100인 `Luxury` 아이템이면 오름 140, 내림 60, 유지 100. 로그의 `baseValue`와 배율로 샘플 3개 이상을 손계산해 보고서에 적는다.
  6. `SetDay(0)`, `SetDay(-5)`는 Day 1로 보정된다. 같은 값으로 `SetDay`를 다시 호출하면 `OnPricesChanged`가 발생하지 않고, 다른 값이면 발생한다.
  7. `debugForceTableIndex`를 0, 1, 2로 바꾸면 그 테이블의 가격이 나온다. `-1`이면 선택 로직으로 돌아간다.
  8. `ShopCatalog_TEMP`의 `GetEntries(ShopTab.Gear)`와 `GetEntries(ShopTab.Material)`가 각 탭 항목만 반환한다(로그로 확인).
  9. `03_Settlement.unity`의 기존 오브젝트가 그대로 있고, 변경은 `ShopLogic` 추가뿐이다(씬 diff로 확인).
- 검증 방법:
  - `03_Settlement.unity`를 에디터에서 Play하고 `ShopLogic`의 ContextMenu 두 개를 실행한다. 콘솔 로그를 보고서에 붙인다.
  - **CLI 컴파일만으로 동작 검증을 보고하지 않는다.** 에디터에서 실행한 결과만 검증으로 인정한다.

## SM 결정이 필요한 항목
- **현재 Day를 상점에 전달하는 방법**: `GameManager`에는 정적 접근점이 없고, 다른 서비스를 씬에서 직접 참조하는 것은 `AGENTS.md` 6장에서 금지한다. 이 단계에서는 `SettlementShop.SetDay(int)`로만 받는다. `GameManager.CurrentDay`/`OnDayChanged`와의 연결 방식은 Step 3 또는 통합 단계에서 SM과 합의한다. 이번 작업에서 `Core/`를 수정하지 않는다.
- 해석 확인(기획 담당): "오름/내림/유지 3테이블"을 **기본 시세 대비 배율 3종**으로 구현했다. "어제 대비 상승/하락"으로 해석하면 구조가 달라지므로, 다르게 의도했다면 이 작업 전에 알려야 한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처·머티리얼은 사용하지 않는다. 데이터와 로직만 만든다.
- 임시 에셋과 컴포넌트에는 이름에 TEMP를 붙인다(`TEMP_ShopGear`, `ShopCatalog_TEMP`, `SettlementShopDebug_TEMP`). 실제 아이템 데이터와 가격은 3주차에 교체한다.
- 배율·구매가·시드를 코드에 하드코딩하지 않고 에셋과 인스펙터 필드로 둔다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 1주차 Step 2(상점 로직 틀 + 일자별 시세 테이블) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #42 본문과 최신 댓글
- Docs/Handoffs/week1-byeonghyeon-step2-shop-pricing.md
- Docs/Handoffs/week1-dev-roadmap.md
- Docs/Planning/game-design-v0.12.md (시세 변동 상점, 상점 구성)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업 (Step 1 커밋 1004b3a 위에서 이어서 진행):
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings, ProjectSettings 의 로컬 변경분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Assets/_Project/Scripts/Settlement/ 에 전역 네임스페이스로 작성:
  - PriceTrend(enum: Rising/Falling/Steady)
  - ScrapPriceTable(ScriptableObject: trend, CategoryMultiplier[] {ItemCategory, multiplier>=0}, defaultMultiplier=1, GetMultiplier(category))
  - ShopTab(enum: Gear/Material)
  - ShopCatalog(ScriptableObject: ShopCatalogEntry[] {ItemData item, int price>=0, ShopTab tab}, GetEntries(tab) - item 이 null 인 항목 제외, 구매가는 고정)
  - ScrapPricing(정적 순수 C# 클래스):
      SelectTableIndex(seed, day, tableCount): 같은 (seed, day)면 항상 같은 값. seed 와 day 를 정수 연산으로 섞어 System.Random 시드로 사용. UnityEngine.Random / HashCode.Combine / string.GetHashCode 금지. tableCount<=0 이면 -1, day<1 이면 1로 보정.
      CalculateSellPrice(item, table): 반올림(Math.Round, AwayFromZero)(baseValue × table.GetMultiplier(item.category)), double 로 계산, 음수는 0, null 이면 0.
  - SettlementShop(MonoBehaviour): priceTables[], catalog, priceSeed(고정 기본값), day(Min 1), debugForceTableIndex(-1=사용 안 함). Day, CurrentTable, SetDay(int)(1 미만은 1로 보정, 값이 바뀔 때만 OnPricesChanged), GetSellPrice(item), GetEntries(tab), event OnPricesChanged. priceTables 가 비었거나 오름/내림/유지가 각각 하나가 아니면 OnValidate 에서 경고.
  - SettlementShopDebug_TEMP(MonoBehaviour): ContextMenu "Log Prices"(1~logDays 일의 Day/trend/샘플 아이템 이름·category·baseValue·배율·판매가 출력, 테이블별 등장 횟수 요약, 끝나면 원래 Day 복구), ContextMenu "Check Determinism"(SelectTableIndex 두 번 호출 결과 비교).
- Assets/_Project/Data/Shop/ 에 에셋 생성:
  - ScrapPrice_Rising: Food 1.1 / Material 1.2 / Luxury 1.4 / Fun 1.3 / Gear 1.0
  - ScrapPrice_Falling: Food 0.9 / Material 0.8 / Luxury 0.6 / Fun 0.7 / Gear 1.0
  - ScrapPrice_Steady: 전부 1.0
  - TEMP_ShopGear(Gear 카테고리 임시 ItemData), ShopCatalog_TEMP(Gear 탭에 TEMP_ShopGear, Material 탭에 Data/Items/TEMP_TestMaterial 참조, 구매가 임의)
- 03_Settlement.unity 에 빈 오브젝트 ShopLogic 만 추가하고 SettlementShop + SettlementShopDebug_TEMP 부착. priceTables 3개, catalog, sampleItems(TEMP_TestFood/TEMP_TestLuxury/TEMP_TestMaterial) 연결. 기존 오브젝트는 수정·삭제 금지.

[범위 밖]
- 판매·구매 처리, 도토리 증감, InventoryProvider/IInventory 사용, 상점 UI, InteractPoint_Shop 연결, GameManager 연동(현재 Day 는 SetDay 로만 받음)
- 날씨 보정, 월세 연동, 창고 약탈, 저장/불러오기
- Data/Items 수정, Scripts/Core 수정, ProjectSettings/Packages 변경
- 03_Settlement.unity 의 기존 오브젝트 수정·삭제
- 다른 담당 폴더/씬 수정 금지, 문서 파일 커밋 금지

[완료 기준 / 검증]
- 지시서의 완료 기준 1~9 통과: 오류·경고 없음 / 에셋 3+2개와 배율 값 / Check Determinism 1~21일 통과 / 기본 priceSeed 로 1~21일에 세 종류 모두 등장 / 판매가 = 반올림(baseValue×배율) 손계산 3개 이상 / SetDay(0)·(-5) 보정 및 같은 값 재호출 시 이벤트 미발생 / debugForceTableIndex 동작 / GetEntries 탭 분리 / 씬 기존 오브젝트 유지
- 03_Settlement.unity 를 에디터에서 Play 하고 ContextMenu 두 개를 실행한 콘솔 로그를 보고서에 첨부. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (develop/main 에 직접 push 금지)
- PR 은 develop 대상. PR #41(Step 1)이 먼저 병합된 뒤 이 PR 을 병합한다고 PR 설명에 명시.
- 완료 후 result-template.md 양식 보고서를 Issue #42 댓글에 올림. 미검증 항목 명시.
- 외부 연결 참조(GameManager 의 Day 를 SetDay 로 전달하는 연결, Step 3 의 InventoryProvider 연동)를 보고서에 기록.
```
