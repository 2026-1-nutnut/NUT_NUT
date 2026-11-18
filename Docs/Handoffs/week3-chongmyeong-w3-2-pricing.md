# 작업 지시서 (Kiro → Codex) — 총명 3주차 W3-2: 아이템 시세 확정 + 상점 물품 판매가 60%
## Issue 번호 / 목표
- Issue: #72
- 목표: 아이템 시세를 확정하고, **상점에서 파는 물품은 판매가(되팔기)가 구매가의 60%** 가 되게 데이터를 맞춘다. 실제 아이템으로 된 상점 목록 에셋을 만든다.
- 이 단계는 **데이터와 검증**이다. 코드 변경은 하지 않는다. 약탈 전리품(고물상 매입)은 기존 시세표(`ScrapPriceTable` 3종)를 그대로 쓴다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Inventory
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
## 수정 가능한 범위
- 파일: 없음(코드 수정 없음)
- 데이터: `Assets/_Project/Data/Items/` (기존 `ItemData` 에셋의 **값 수정**: `baseValue`), `Assets/_Project/Data/Shop/` (**신규 에셋 `ShopCatalog_Main.asset` 추가만**. 병현 폴더이므로 **SM 합의 후** 진행한다. 합의가 Issue에 확인되지 않으면 이 에셋은 만들지 말고 Issue에 보고한 뒤 나머지 작업(`baseValue` 검토, 가격표)만 한다. 기존 Shop 에셋은 수정하지 않는다.)
- 씬: 수정하지 않는다. (`ShopCatalog_Main`을 `03_Settlement`의 `SettlementShop`에 연결하는 것은 병현 W3-2다.)
- 프리팹: 없음
- 문서: `Docs/Planning/items-pricing-v0.1.md`는 **Kiro가 작성·커밋**한다. 총명은 가격표를 Issue 댓글로 남긴다.
## 관련 API / 선행 작업
- 선행 작업(의존): 2주차 W2-1(`ItemData` 에셋), 1주차 병현 Step 2(상점 가격 계산)
- 관련 로직(수정하지 않는다):
  - `SettlementShop.GetSellPrice(item)`: `Gear` 카테고리는 `ShopCatalog` 원가 × `gearSellRatio`(0.6)이고, 그 밖의 카테고리는 `baseValue` × 오늘 시세표 배율이다.
  - `SettlementShop.GetBuyPrice(entry)`: 원가에 매일 ±15%(`buyPriceVariance` 0.15) 변동을 준다.
  - 시세표 배율: Steady 전부 1.0, Rising(음식 1.1, 재료 1.2, 사치품 1.4, 놀이 1.3), Falling(음식 0.9, 재료 0.8, 사치품 0.6, 놀이 0.7). `Gear`는 항상 1.0.
- 규칙: `AGENTS.md` 6장.
## 구현 범위
### 해야 할 것
- **상점에서 파는 물품 목록을 정한다**(기획서 "장비점·잡화점은 통합, 탭으로 교체"): 실제 `ItemData`로 `ShopCatalog_Main.asset`을 만든다.
  - `Gear` 탭: `Item_quiet_shoes`, `Item_squeaky_shoes`, `Item_boots_of_swiftness`. 원가는 각 `baseValue`와 같게 둔다(100, 30, 150). `dailyStock` 0(무제한).
  - `Material` 탭: `Item_nail`, `Item_screw`, `Item_cloth`, `Item_cotton`. **원가 = round(`baseValue` ÷ 0.6)**: 못 13, 나사 13, 헝겊 20, 솜 25. `dailyStock` 3.
  - 위 값은 시작값이며 총명이 조정한다. 조정하면 아래 계산식을 다시 맞춘다.
- **60% 규칙을 데이터로 맞춘다**:
  - `Gear`: 코드가 원가 × 0.6으로 계산한다. 별도 작업 없음. 예) 조용한 신발 원가 100 → 판매 60.
  - 비-`Gear`(재료): `baseValue`를 그대로 두면 고물상 Steady 기준 판매가가 `baseValue`이고, 원가는 `round(baseValue / 0.6)`이므로 **Steady에서 판매가가 원가의 약 60%** 가 된다. Rising·Falling에서는 시세만큼 변동한다.
  - 정확히 항상 60%로 고정하려면 `SettlementShop.GetSellPrice` 변경(병현 코드)이 필요하다. 이 단계에서는 하지 않고 보고서의 "SM 결정" 항목으로 올린다.
- **전리품 시세 확정**: 전리품 `ItemData`(음식·재료·사치품·놀이 15종)의 `baseValue`를 검토하고 확정한다. 소음이 곧 가격이다(`noiseOnPickup`이 클수록 비싸다). 현재 값(`noiseOnPickup` 대비 약 5~10배)을 기준으로, 순서가 어긋나는 항목만 조정한다. 바꾼 항목은 바꾼 이유와 함께 보고서에 적는다.
  - 현재 값: 도토리 5, 밤 10, 견과류 봉지 20, 못 8, 나사 8, 헝겊 12, 솜 15, 깜짝 상자 50, 반지 60, 액자 80, 미러볼 90, 금시계 120, 턴테이블 130, 게임기 150, 주크박스 180.
  - 재료 4종(못·나사·헝겊·솜)은 상점 원가와 연동되므로, 값을 바꾸면 위 `Material` 원가도 함께 다시 계산한다.
- **가격표를 Issue 댓글로 남긴다**(Kiro가 `items-pricing-v0.1.md`로 정리한다): 전리품 시세표(아이템, 카테고리, `baseValue`, 소음, Steady·Rising·Falling 판매가), 상점 물품표(아이템, 탭, 원가, 하루 재고, 구매가 범위(±15%), 되팔기 가격).
### 하지 말아야 할 것 (범위 밖)
- 코드 수정 전부(`ItemData.cs`, `Scripts/Settlement/` 포함), 씬·프리팹 수정
- 기존 `Data/Shop/` 에셋(`ShopCatalog_TEMP`, `ScrapPrice_*`, TEMP 아이템) 수정
- 전리품에 60%를 일괄 적용하는 것(약탈 균형이 달라진다)
- 가방 판매·구매, 둥지 업그레이드 비용 조정
- `openTime`, `noiseOnPickup`, `weight` 값 변경(이번 단계는 가격만)
- 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. `ShopCatalog_Main.asset`이 있고 위 7개 물품이 탭과 원가대로 들어 있다.
  2. `Gear` 3종의 되팔기 가격이 원가의 60%다(코드 계산 결과로 확인: 60, 18, 90).
  3. `Material` 4종의 Steady 기준 판매가가 원가의 60%(소수점 반올림 오차 ±1 이내)다.
  4. **차익 거래가 없다**: 모든 상점 물품에 대해 어느 시세표·어느 날에도 (판매가) < (그날 구매가의 하한 = 원가 × 0.85를 반올림)이다. 재료는 Rising에서 판매가가 가장 높다(못 10 < 구매 하한 11).
  5. 전리품 `baseValue`가 `noiseOnPickup` 순서와 크게 어긋나지 않는다(어긋난 항목은 보고서에 이유를 적는다).
  6. 기존 `Data/Shop/` 에셋과 코드, 씬이 바뀌지 않았다(변경 파일 목록으로 확인).
  7. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP의 코드 실행으로 에셋을 읽어 위 계산을 **실제 `SettlementShop`/`ScrapPricing` 호출 결과**로 확인한다(수식만 적지 않는다). 예) `ScrapPricing.CalculateGearSellPrice`, `ScrapPricing.CalculateSellPrice`, `ScrapPricing.CalculateBuyPrice`를 30일치 돌려 구매가 하한·판매가 상한 수치를 보고서에 붙인다.
  - 기획 의도(시세가 적당한가, 하루 수입이 월세와 맞는가)는 사람이 판단한다. 확인하지 못했다면 **사람 확인 필요(미검증)** 으로 적는다. **CLI 확인만으로 동작 검증으로 보고하지 않는다.**
  - **최종 데이터를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.**
## SM 결정이 필요한 항목
- `Data/Shop/` 폴더에 신규 에셋 `ShopCatalog_Main.asset`을 추가하는 것(병현 폴더, 신규 추가만). 로드맵 "확인 필요"에 올려 두었다. 합의 전에는 이 에셋을 만들지 않는다.
- 비-`Gear` 상점 물품의 판매가를 항상 정확히 60%로 고정할지(`SettlementShop.GetSellPrice` 코드 변경, 병현 코드). 지금은 데이터 방식(Steady에서 60%)이다.
- 다음은 이 지시서가 정한 시작값이며 총명이 조정한다: 상점 물품 7종과 원가, 하루 재고.
## 에셋(모델·텍스처·머티리얼) 처리
- 해당 없음(데이터 작업). 아이콘은 건드리지 않는다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 총명 3주차 W3-2(아이템 시세 확정 + 상점 물품 판매가 60%) 작업을 진행해줘. 코드 수정 없이 데이터와 검증만 한다.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #72 본문과 최신 댓글
- Docs/Handoffs/week3-chongmyeong-w3-2-pricing.md
- Docs/Handoffs/week3-dev-roadmap.md
- Assets/_Project/Scripts/Settlement/SettlementShop.cs, ScrapPricing.cs (읽기만)
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
- Data/Shop/ShopCatalog_Main.asset 신규 생성(기존 Shop 에셋은 수정 금지. 병현 폴더이므로 SM 합의가 Issue 에 확인된 경우에만 만들고, 확인되지 않으면 만들지 말고 Issue 에 보고한 뒤 나머지만 진행). Gear 탭: Item_quiet_shoes(원가 100), Item_squeaky_shoes(30), Item_boots_of_swiftness(150), dailyStock 0. Material 탭: Item_nail(13), Item_screw(13), Item_cloth(20), Item_cotton(25), dailyStock 3. 원가 = Gear 는 baseValue, Material 은 round(baseValue / 0.6).
- 60% 규칙은 데이터로 맞춘다: Gear 는 코드가 원가x0.6, 재료는 Steady 시세에서 baseValue = 원가의 약 60%. 코드(SettlementShop.GetSellPrice 포함)는 수정하지 않는다. 항상 정확히 60% 고정이 필요하면 보고서 SM 결정 항목으로 올린다.
- 전리품 ItemData(음식·재료·사치품·놀이 15종) baseValue 검토·확정: 소음(noiseOnPickup)이 클수록 비싸게. 순서가 어긋난 항목만 이유와 함께 조정. 재료 4종을 바꾸면 Material 원가도 다시 계산.
- 가격표(전리품 시세표: baseValue·소음·Steady/Rising/Falling 판매가, 상점 물품표: 탭·원가·재고·구매가 범위·되팔기 가격)를 Issue #72 댓글로 남긴다. Docs 파일은 Kiro 가 커밋하므로 커밋하지 않는다.
[범위 밖]
- 코드·씬·프리팹 수정 전부, 기존 Data/Shop 에셋 수정, 전리품 일괄 60%, 가방 가격, 둥지 업그레이드 비용, openTime/noiseOnPickup/weight 변경, 문서 파일 커밋
- ProjectSettings / Packages 변경 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~7 통과 (카탈로그 7종, Gear 판매 60/18/90, Material Steady 60%, 모든 시세표·날짜에서 판매가 < 구매가 하한(차익 없음), 소음 순서, 기존 Shop 에셋·코드·씬 불변, 콘솔 깨끗)
- Unity MCP 코드 실행으로 실제 ScrapPricing / SettlementShop 호출 결과를 확인(30일치 구매가 하한·판매가 상한 수치를 보고서에 첨부). 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 기획 판단 항목은 사람 확인 필요(미검증)로 명시. CLI 확인만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #72 댓글에 올림. 미검증 항목 명시.
```