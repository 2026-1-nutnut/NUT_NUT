# 작업 지시서 (Kiro → Codex) — SM 1주차 공통 API

## Issue 번호 / 목표
- Issue: #8
- 목표: 1주차 공통 API 기반 구축. 다른 세 담당(재웅/병현/총명)이 의존하는 선행 작업이므로 **가장 먼저 완성·머지**한다. `ItemData`(아이템 데이터), `IInventory`(인벤토리 API), `GameManager`(하루 사이클 뼈대) 세 가지를 모두 포함한다.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/SM
- 기준 커밋(base): origin/develop @ a9c16d9

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Core/` 전체 (신규 생성)
- 씬: 없음 (씬 배치는 하지 않음. 타입/인터페이스/매니저 뼈대만)
- 프리팹: 없음
- 데이터: `Assets/_Project/Data/Items/` 에 테스트용 ItemData 에셋 생성 가능

## 관련 API / 선행 작업
- 관련 공통 API: 본 작업이 공통 API 원본이다.
- 선행 작업(의존): 없음 (최선행 작업)

## 구현 범위

### 1. 아이템 데이터 — `ItemData`
- `ScriptableObject` 기반. 경로: `Assets/_Project/Scripts/Core/Items/ItemData.cs`
- 필드:
  - `string id` — 고유 식별자
  - `string displayName` — 표시 이름
  - `string description` — 설명
  - `int baseValue` — 기본 시세(고물상 가격 기준값)
  - `float weight` — 무게 (1주차 로직엔 미사용, 데이터만 보관)
  - `float openTime` — 개방/줍기 소요 시간 (무거울수록 길어짐 계산에 사용)
  - `float noiseOnPickup` — 줍기 시 발생 소음 (1주차 데이터만 보관)
  - `Vector2Int iconSize` — 타르코프식 그리드 점유 크기 (예: (1,1), (2,1))
  - `Sprite icon` — 인벤토리 표시용 아이콘 (임시 플레이스홀더 가능)
- `ItemCategory category` enum 필드:
  - `Food`(식량), `Material`(수리재료), `Luxury`(사치품), `Fun`(쓸모없지만 즐거운 것), `Gear`(장비)
- `[CreateAssetMenu]` 로 에디터에서 생성 가능하게.

### 2. 인벤토리 API — `IInventory`
- 경로: `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
- **인터페이스만 정의**한다. 구현체는 총명(`Scripts/Inventory/`)이 작성.
- 그리드 자동 배치 방식 = **방식 A**: `TryAdd`는 성공/실패만 반환하고, 그리드 좌표·배치는 구현체 내부가 관리한다. API는 좌표를 노출하지 않는다.

```csharp
using System;
using System.Collections.Generic;

public interface IInventory
{
    // 가방 (그리드)
    bool CanAdd(ItemData item);              // 빈 칸이 있어 배치 가능한지
    bool TryAdd(ItemData item);              // 타르코프식 자동 배치. 실패 시 false
    bool Remove(ItemData item);              // 아이템 제거
    IReadOnlyList<ItemData> GetItems();      // 현재 가방 내용

    // 볼주머니 (아이템 1개만)
    bool TrySetPouch(ItemData item);         // 비어있으면 넣기, 이미 있으면 false
    ItemData GetPouch();                     // 볼주머니 내용 (없으면 null)
    void ClearPouch();

    // 도토리 (화폐 — 인벤토리에서 관리)
    int Acorns { get; }
    void AddAcorns(int amount);
    bool SpendAcorns(int amount);            // 부족하면 false, 성공 시 차감 후 true

    // 변경 알림 (UI 갱신용)
    event Action OnInventoryChanged;
}
```

- 가방 그리드 크기: 1주차엔 **고정값 하드코딩 금지**. 그리드 구조(가변 크기)로 구현하고 크기는 외부에서 설정 가능하게 열어둔다. 실제 고정 크기는 아이템 세부 확정 후 결정 예정.

### 3. 게임매니저 뼈대 — `GameManager`
- 경로: `Assets/_Project/Scripts/Core/GameManager.cs`
- 하루 사이클 상태 enum `DayPhase`:
  - `MorningNest`(아침 둥지), `NightRaid`(밤 약탈), `EveningSort`(저녁 정리), `Sleep`(취침)
- 1주차 실제 작동 범위: **`NightRaid`(약탈) + `EveningSort`(정리)만 실제 동작**. `MorningNest`/`Sleep`은 enum과 전환 뼈대만 두고 내용은 비워둔다(TODO 주석).
- 관리 항목:
  - `int CurrentDay` — Day 카운터 (1→2→3)
  - `DayPhase CurrentPhase` — 현재 단계
  - 단계 전환 메서드: `AdvancePhase()` 또는 명시적 전환 API
  - `event Action<DayPhase> OnPhaseChanged`, `event Action<int> OnDayChanged`
  - 씬 전환 훅: 약탈=`02_HouseRaid`, 정리/마을=`03_Settlement` 로 넘어가는 지점에 메서드/훅만 마련 (실제 씬 로드는 뼈대 호출만, 하드코딩 경로는 상수/인스펙터로 노출)
- 도토리는 GameManager가 **관리하지 않는다** (인벤토리 소관). GameManager는 참조만 필요 시 주입받는다.

## 완료 기준 / 검증 방법
- 완료 기준:
  - `ItemData` ScriptableObject가 에디터 Create 메뉴에서 생성되고, 테스트 아이템 2~3개가 `Assets/_Project/Data/Items/`에 만들어진다.
  - `IInventory` 인터페이스가 컴파일되고 위 시그니처를 모두 포함한다.
  - `GameManager`가 씬에 올렸을 때 Day/Phase 상태를 가지며, `AdvancePhase`로 약탈↔정리 전환이 로그로 확인된다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - 에디터에서 테스트 ItemData 에셋 생성 확인(스크린샷).
  - 빈 씬에 GameManager 올리고 Play → `AdvancePhase` 호출 시 `OnPhaseChanged` 로그 출력 확인.
  - **CLI 컴파일 통과만으로 "동작 검증"으로 보고하지 말 것.** 반드시 에디터 Play로 확인.

## SM 결정이 필요한 항목
- 본 지시서 자체가 공통 API 정의이므로 SM이 직접 수행·승인한다.
- ProjectSettings / Packages 변경 금지 (로컬 manifest.json 수정분은 커밋하지 않는다).

## 에셋(모델·텍스처·머티리얼) 처리
- ItemData의 `icon`은 임시 플레이스홀더 Sprite로 둔다. 실제 아이콘은 나중에 교체.
- 로직은 특정 에셋에 하드코딩 의존하지 않게 인스펙터 필드로 노출.
- 임시 에셋 이름에 TEMP 표시.

## Codex 복사용 프롬프트

```
NutNut 프로젝트 SM 1주차 공통 API 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #8 본문과 최신 댓글
- Docs/Handoffs/week1-sm-common-api.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/SM 에서 작업:
    git checkout dev/SM
    git fetch origin
    git merge origin/develop

[할 일]
- Scripts/Core/ 에 ItemData(ScriptableObject + ItemCategory enum), IInventory 인터페이스(방식 A, 가방 그리드/볼주머니 1칸/도토리/OnInventoryChanged), GameManager 뼈대(DayPhase enum, 약탈+정리만 실작동, Day 카운터, 씬 전환 훅) 구현.
- 테스트용 ItemData 에셋 2~3개 생성.

[범위 밖]
- 다른 담당 폴더/씬 수정 금지, 씬·프리팹 배치 안 함(타입/인터페이스/매니저 뼈대만)
- 인벤토리 구현체(총명), 상점(병현), 플레이어(재웅)는 건드리지 않음
- 문서 파일 커밋 금지(문서는 Kiro)
- ProjectSettings/Packages 변경 금지

[완료 기준 / 검증]
- ItemData 에셋 에디터 생성 확인
- GameManager Play 시 AdvancePhase로 약탈↔정리 전환 로그 확인
- 실제 에디터/Play로 검증. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/SM 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #8 댓글에 올림. 미검증 항목 명시.
```
