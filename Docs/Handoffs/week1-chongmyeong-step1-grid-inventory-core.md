# 작업 지시서 (Kiro → Codex) — 총명 1주차 Step 1: 그리드 인벤토리 코어

## Issue 번호 / 목표
- Issue: #15
- 목표: SM이 정의한 `IInventory`를 구현한다. 가방(타르코프식 그리드, 아이템이 `iconSize`만큼 칸을 차지), 볼주머니 1칸, 도토리, 변경 이벤트를 화면 없이 로직으로만 만든다. UI는 Step 2이므로 이 단계에 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Inventory
- 기준 커밋(base): origin/develop @ e94a6c9 (SM 공통 API 병합 포함)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Inventory/`(신규)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity`(신규, 확인용)
- 프리팹: 없음

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
  - `Assets/_Project/Scripts/Core/Items/ItemData.cs` (`iconSize`, `id`, `baseValue` 등)
- 선행 작업(의존): SM 공통 API(Issue #8, PR #12)는 develop에 병합 완료됐다(`e94a6c9`). develop 반영 후 위 두 파일이 없으면 **작업을 시작하지 말고 보고한다.**

## 구현 범위

### 해야 할 것
- `GridInventory` : `IInventory`를 구현하는 일반 C# 클래스(MonoBehaviour 아님).
  - 생성자로 가방의 가로·세로 칸 수를 받는다. **고정 크기를 코드에 박지 않는다.** 크기가 1보다 작으면 1로 보정한다.
  - 아이템은 `ItemData.iconSize` 만큼 칸을 점유한다. 회전은 지원하지 않는다.
  - 자동 배치: 왼쪽 위부터 행 순서로 훑어 처음으로 들어가는 자리에 놓는다(first-fit). 들어갈 자리가 없으면 `TryAdd`는 false를 반환한다.
  - 같은 `ItemData` 에셋을 여러 번 담을 수 있다. 담긴 개수만큼 항목이 생긴다. `Remove`는 해당 아이템 하나만 제거한다.
  - `CanAdd`는 상태를 바꾸지 않고, 같은 상태에서 `TryAdd`의 성공 여부와 항상 일치해야 한다.
  - `null` 아이템, 가방보다 큰 아이템은 `CanAdd`/`TryAdd`가 false.
  - **무게는 계산하지 않는다**(결정 사항: 무게는 그리드 칸으로 대체).
- 볼주머니: 아이템 1개. 가방 그리드와 별개로 동작한다. 이미 차 있으면 `TrySetPouch`는 false. `ClearPouch`는 비운다.
- 도토리:
  - `AddAcorns(amount)`: `amount`가 0 이하면 아무 일도 하지 않는다.
  - `SpendAcorns(amount)`: 잔액이 부족하거나 `amount`가 음수면 false. 0이면 true이며 잔액은 그대로.
- 이벤트 `OnInventoryChanged`: **성공한 변경에서만** 한 번씩 발생한다(`TryAdd`, `Remove`, `TrySetPouch`, `ClearPouch`, `AddAcorns`, `SpendAcorns`). 실패하거나 변화가 없으면 발생하지 않는다.
- 다음 단계(UI)를 위해 인터페이스 밖에 읽기 전용 조회를 공개한다. 인터페이스는 수정하지 않는다.
  - 가방 가로·세로 크기
  - 배치 목록: 각 항목의 `ItemData`와 점유 시작 칸(x, y)
- `PlayerInventory` : `MonoBehaviour`. 인스펙터에서 가방 가로·세로를 설정하고 `GridInventory`를 생성해 `IInventory`로 위임한다. **씬 간 유지(DontDestroyOnLoad)와 다른 코드가 이 인스턴스를 얻는 방식은 만들지 않는다.** 인벤토리 접근은 SM-2(`InventoryProvider`, Issue #22), 씬 간 유지는 `00_Bootstrap`에 두는 방식(SM-3, Issue #23)으로 확정됐다. 이 인스턴스를 `InventoryProvider`에 등록하는 연결은 Step 2에서 한다.
- 확인용 `InventoryDebugHarness_TEMP` : `MonoBehaviour`, 컨텍스트 메뉴로 실행하는 시나리오. 런타임에 `ScriptableObject.CreateInstance<ItemData>()`로 `iconSize`가 다른 임시 아이템(1x1, 2x1, 2x2)을 만들어 아래 확인 항목을 실행하고 통과/실패를 콘솔에 기록한다.

### 하지 말아야 할 것 (범위 밖)
- UI, 슬롯 클릭, hover, 드래그, 회전, 아이템 정렬 기능
- 무게 계산, 저장/불러오기
- 인벤토리 인스턴스의 전역 접근, 씬 간 유지 (SM-2, SM-3에서 처리. 등록은 Step 2)
- `Assets/_Project/Scripts/Core/` 수정 (`IInventory` 시그니처 변경 포함)
- ProjectSettings/Packages 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준: 하니스에서 아래가 전부 통과한다.
  1. 4x3 가방에 1x1 아이템 12개는 성공하고 13번째는 false.
  2. 빈 칸 수는 충분해도 연속된 2x2 공간이 없으면 2x2 아이템은 거부된다(조각난 공간 상황을 직접 만들어 확인).
  3. 제거 후 같은 자리에 다시 담을 수 있다.
  4. 같은 `ItemData`를 2번 담고 `Remove`를 1번 하면 1개가 남는다.
  5. `CanAdd`의 결과가 `TryAdd`와 일치하고, `CanAdd` 호출로 상태가 바뀌지 않는다.
  6. 볼주머니: 비어 있을 때 설정 성공, 이미 있으면 거부, `ClearPouch` 후 다시 가능. 볼주머니 아이템은 가방 칸을 차지하지 않는다.
  7. 도토리: 추가, 사용, 잔액 부족 거부, 음수 처리가 위 규칙대로 동작한다.
  8. 이벤트는 성공한 변경에서만 발생하고, 호출 횟수가 예상과 같다.
  9. 가방 크기를 2x2와 6x4로 바꿔도 동작한다.
  10. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - `Sandbox_Inventory.unity`에서 Play하고 하니스를 실행해 콘솔 결과를 보고서에 붙인다.
  - **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. 인벤토리 접근점은 SM-2(Issue #22), 씬 간 유지와 씬 로더는 SM-3(Issue #23)에서 처리한다. 이 단계에서는 만들지 않고, 보고서의 "외부에서 연결해야 할 참조"에 PlayerInventory를 InventoryProvider에 등록해야 한다는 점을 적는다.

## 에셋(모델·텍스처·머티리얼) 처리
- 이 단계는 화면이 없어 에셋이 필요 없다. 하니스용 임시 `ItemData`는 런타임에 생성하고 에셋 파일로 저장하지 않는다.
- 임시 코드와 오브젝트 이름에 TEMP를 표시한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 총명 1주차 Step 1(그리드 인벤토리 코어) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #15 본문과 최신 댓글
- Docs/Handoffs/week1-chongmyeong-step1-grid-inventory-core.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- 병합 후 Assets/_Project/Scripts/Core/Inventory/IInventory.cs 와 Core/Items/ItemData.cs 가 있는지 확인. 없으면 작업하지 말고 Issue 에 보고(SM 공통 API 병합 대기).

[할 일]
- Assets/_Project/Scripts/Inventory/ 에 IInventory 구현:
  - GridInventory(일반 C# 클래스): 가로·세로 크기 생성자 인자, iconSize 만큼 칸 점유, first-fit 자동 배치, 회전 없음, 무게 계산 없음
  - 볼주머니 1칸(가방과 별개), 도토리(Add 0 이하 무시, Spend 부족/음수 false), OnInventoryChanged(성공한 변경에서만 발생)
  - UI용 읽기 전용 조회(가방 크기, 배치 목록: ItemData + 시작 칸) 를 인터페이스 밖에 공개
  - PlayerInventory(MonoBehaviour): 인스펙터에서 크기 설정 후 GridInventory 로 위임. DontDestroyOnLoad·전역 접근은 만들지 않음
  - InventoryDebugHarness_TEMP: 컨텍스트 메뉴 시나리오로 지시서의 확인 항목 1~10 실행, 결과를 콘솔에 기록
- Sandbox_Inventory.unity 에서 확인.

[범위 밖]
- UI, 슬롯 클릭, hover, 드래그, 회전, 정렬, 무게 계산, 저장/불러오기, 전역 접근·씬 간 유지
- Core 수정 금지(IInventory 시그니처 변경 포함), 다른 담당 폴더/씬 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages 변경 금지

[완료 기준 / 검증]
- 하니스 확인 항목 1~10 전부 통과, 콘솔 오류·경고 없음
- 실제 에디터 Play 로 하니스 실행 결과를 콘솔 로그로 첨부. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #15 댓글에 올림. 미검증 항목 명시. 필요한 외부 연결(InventoryProvider 등록 등)을 "외부에서 연결해야 할 참조"에 적음.
```
