# 작업 지시서 (Kiro → Codex) — SM 1주차 SM-2: 인벤토리 접근점

## Issue 번호 / 목표
- Issue: #22
- 목표: 서로 다른 씬의 코드가 같은 `IInventory` 인스턴스에 접근할 수 있는 **정적 접근점** `InventoryProvider`를 `Scripts/Core/`에 추가한다.
- 배경: 씬 통합(`AGENTS.md` 6장)에서는 씬을 전환하면 인스펙터 참조가 끊어지므로, 다른 씬의 오브젝트를 인스펙터로 참조할 수 없다. 줍기(재웅 Step 3)와 상점(병현 Step 3)은 런타임에 이 접근점으로 인벤토리를 가져온다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/SM
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Core/Inventory/` (`InventoryProvider.cs` 신규)
- 씬: 없음
- 프리팹: 없음

## 관련 API / 선행 작업
- 관련 공통 API: `Assets/_Project/Scripts/Core/Inventory/IInventory.cs` (시그니처 변경 금지)
- 선행 작업(의존): SM-1(Issue #8, PR #12) 병합 완료

## 구현 범위

### 해야 할 것
- `InventoryProvider` : `static class` (MonoBehaviour 아님, `DontDestroyOnLoad` 사용 안 함, 네임스페이스 없음).

```csharp
using System;

public static class InventoryProvider
{
    public static IInventory Current { get; }           // 등록된 인벤토리. 없으면 null
    public static bool HasInventory { get; }            // Current != null
    public static event Action<IInventory> OnCurrentChanged; // 등록·해제로 Current가 바뀐 직후 발생

    public static void Register(IInventory inventory);   // null이면 ArgumentNullException
    public static void Unregister(IInventory inventory); // 현재 등록된 것과 같은 인스턴스일 때만 해제
}
```

- 동작 규칙:
  - `Register`: 이미 다른 인스턴스가 등록돼 있으면 **새 인스턴스로 교체**하고 `Debug.LogWarning`을 남긴다(중복 등록은 버그 신호). 같은 인스턴스를 다시 등록하면 아무 일도 하지 않는다(이벤트도 발생 안 함).
  - `Unregister`: 인자가 현재 등록된 인스턴스와 다르면 아무 일도 하지 않는다. 예전 인스턴스의 `OnDisable`이 새 인스턴스의 등록을 지우지 않게 하기 위함이다. 인자가 null이면 아무 일도 하지 않는다.
  - `OnCurrentChanged`는 `Current`가 실제로 바뀐 경우에만, 바뀐 뒤의 값(해제면 null)과 함께 발생한다.
- **Play Mode 상태 초기화**: Enter Play Mode 옵션으로 도메인 리로드를 끄면 정적 상태가 남는다. `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 메서드로 `Current`와 이벤트 구독을 초기화한다.
- 메인 스레드 전용. 락은 쓰지 않는다.
- 구현체 등록은 이 작업에서 하지 않는다. `PlayerInventory`(총명)가 자신을 등록하는 것은 총명 Step 2에서 연결한다.

### 하지 말아야 할 것 (범위 밖)
- `IInventory` 시그니처 변경, 인벤토리 구현체(총명), 씬·프리팹 변경
- `GameManager` 수정 (씬 로더는 SM-3)
- 다른 서비스용 접근점 추가(YAGNI)
- ProjectSettings / Packages 변경, 문서 파일 커밋
- 검증용 임시 코드의 커밋

## 완료 기준 / 검증 방법
- 완료 기준: 에디터에서 아래가 모두 확인된다.
  1. 시작 시 `Current`는 null, `HasInventory`는 false.
  2. `Register(A)` 후 `Current == A`이고 `OnCurrentChanged`가 A로 한 번 발생한다.
  3. `Register(B)` 시 `Current == B`가 되고 경고 로그가 남는다.
  4. `Unregister(A)` (A는 이미 교체됨)는 아무것도 바꾸지 않는다. `Current`는 B 그대로.
  5. `Unregister(B)` 후 `Current`는 null이고 `OnCurrentChanged`가 null로 발생한다.
  6. `Register(null)`은 `ArgumentNullException`을 던진다.
  7. 같은 인스턴스를 두 번 `Register`해도 이벤트는 한 번만 발생한다.
  8. Play를 종료했다가 다시 시작하면 `Current`가 null로 초기화돼 있다.
  9. 콘솔에 의도한 경고(3번) 외의 오류·경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 임시 `IInventory` 구현(검증 전용, 커밋하지 않음)을 만들어 위 시나리오를 실행하고 결과를 보고서에 붙인다.
  - **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 본 지시서는 SM이 결정한 정적 접근점 방식을 구현하는 작업이다. 공통 API 추가이므로 SM이 직접 검토한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 에셋 없음. 코드만 추가한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 SM 1주차 SM-2(인벤토리 접근점) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #22 본문과 최신 댓글
- Docs/Handoffs/week1-sm-inventory-access-point.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/SM 에서 작업:
    git checkout dev/SM
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs 추가: static class, Current / HasInventory / OnCurrentChanged / Register / Unregister.
- Register 중복 시 교체 + LogWarning, 같은 인스턴스 재등록은 무시, Unregister 는 현재 인스턴스와 같을 때만 해제, null Register 는 ArgumentNullException.
- RuntimeInitializeOnLoadMethod(SubsystemRegistration)로 Play 시작 시 정적 상태 초기화.

[범위 밖]
- IInventory 시그니처 변경, 인벤토리 구현체, 씬·프리팹, GameManager 수정(씬 로더는 SM-3), 문서 파일 커밋
- ProjectSettings / Packages 변경, 검증용 임시 코드 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과
- Unity MCP로 임시 IInventory 구현(커밋 안 함)을 만들어 시나리오 실행. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/SM 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #22 댓글에 올림. 미검증 항목 명시.
```