# 작업 지시서 (Kiro → Codex) — 재웅 1주차 Step 1: 플레이어 이동 (재사용 가능한 StateMachine 기반)

## Issue 번호 / 목표
- Issue: #13
- 목표:
  1. **재사용 가능한 제네릭 StateMachine 코어**를 만든다. 이후 NPC, 개 등 다른 개체도 같은 코어를 쓴다.
  2. 그 위에서 다람쥐 플레이어의 기본 이동(기본 이동=달리기, 대시, 조용히 걷기, 점프)을 상태로 구현한다.
- 카메라, 줍기, 인벤토리는 이후 단계이므로 이 단계에 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시점의 최신. 이 지시서 PR이 병합된 뒤의 develop)

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Player/`
  - `Assets/_Project/Scripts/Core/StateMachine/` (**신규 폴더만**. SM 합의 완료. 아래 "SM 합의 사항" 참고)
  - `Assets/_Project/Tests/EditMode/` (신규 폴더. StateMachine 단위 테스트용)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`(신규), `Assets/_Project/Scenes/02_HouseRaid.unity`(Player 프리팹 배치만)
- 프리팹: `Assets/_Project/Prefabs/Characters/`

## SM 합의 사항 (확정)
- StateMachine 코어는 여러 개체가 공유하므로 `Scripts/Core/StateMachine/`에 둔다. **SM 합의 완료.**
- 이 합의는 **새 폴더 `Scripts/Core/StateMachine/` 추가에 한정**된다. 기존 `Scripts/Core/` 파일(`GameManager`, `SceneLoader`, `InventoryProvider` 등)은 계속 읽기만 하고 수정하지 않는다.
- 이 폴더의 코드는 이제 **공통 API**다. 이후 공개 시그니처를 바꾸려면 SM과 합의한다.

## 관련 API / 선행 작업
- 관련 공통 API: 이 단계에서 만드는 `StateMachine<TOwner>` / `State<TOwner>` 자체가 신규 공통 API다. 기존 Core API(인벤토리, GameManager 등)는 사용하지 않는다.
- 선행 작업(의존): 없음
- 입력 규칙: `activeInputHandler: 1`(신규 Input System만). `UnityEngine.Input` 사용 금지.

## 구현 범위

### 설계 개요
```
PlayerInputReader ──(매 프레임 읽기)──▶ MoveInput(struct)
                                          │
PlayerController (MonoBehaviour, 루트) ───┤ 인스펙터 수치, CharacterController, 대시 쿨다운, 현재 입력 보관
   └─ StateMachine<PlayerController>      │
        ├─ PlayerGroundedState  (기본 이동=달리기 / Ctrl 조용히 걷기)
        ├─ PlayerAirborneState
        └─ PlayerDashState
```
- 상태는 **`InputAction`을 직접 읽지 않는다.** `PlayerController`가 `PlayerInputReader`에서 읽은 `MoveInput`만 본다. 나중에 NPC나 개는 AI가 같은 형태의 입력을 채워 상태를 재사용할 수 있다.
- 코어(`Core/StateMachine/`)는 이동, 플레이어, 입력에 대해 아무것도 모른다. `UnityEngine` 타입에 의존하지 않는 순수 C#으로 만든다(`Debug.Log` 포함 금지).

### 1) StateMachine 코어 — `Assets/_Project/Scripts/Core/StateMachine/`
- 전역 네임스페이스(프로젝트 규칙: 네임스페이스를 쓰지 않는다).
- 이 폴더에 `StateMachine.asmdef`를 둔다. 목적은 EditMode 테스트 asmdef가 참조할 수 있게 하는 것이다(Assembly-CSharp은 asmdef에서 참조할 수 없다).
  - 이름 `NutNut.StateMachine`, `autoReferenced: true`(기본 어셈블리인 `Assembly-CSharp`이 자동 참조), 플랫폼 제한 없음, 다른 어셈블리 참조 없음.
- 파일: `State.cs`, `StateMachine.cs` (그리고 `StateMachine.asmdef`).

**`abstract class State<TOwner>`**
- 생성자 `State(TOwner owner)`, 읽기 전용 `TOwner Owner`.
- `StateMachine<TOwner> Machine { get; }` — 등록될 때 머신이 설정한다. 상태 안에서 `Machine.ChangeState<T>()`로 전이를 요청한다.
- 가상 메서드(기본 구현은 빈 본문): `Enter(State<TOwner> previous)`, `Tick(float deltaTime)`, `Exit(State<TOwner> next)`.
- `virtual string Name` — 기본값은 타입 이름.

**`class StateMachine<TOwner>`**
- `Register(State<TOwner> state)`: 상태를 등록한다. 같은 타입을 두 번 등록하면 `InvalidOperationException`.
- `Start<T>()`: 초기 상태를 지정하고 `Enter(null)`을 호출한다. 이미 시작했거나 미등록 타입이면 `InvalidOperationException`.
- `ChangeState<T>()`: 현재 상태 `Exit(next)` → 새 상태 `Enter(previous)` 순서. 미등록 타입이면 `InvalidOperationException`. **현재와 같은 상태로의 전이는 무시한다**(Exit/Enter 재호출 없음, 이벤트 없음).
- `Tick(float deltaTime)`: 현재 상태의 `Tick`을 호출한다. 시작 전이면 아무것도 하지 않는다.
- `State<TOwner> Current`, `State<TOwner> Previous` (읽기 전용), `string CurrentStateName`.
- `event Action<State<TOwner>, State<TOwner>> OnStateChanged` — (이전, 현재). 전이가 끝난 직후 호출. 최초 `Start`에서는 이전이 `null`. 이 이벤트는 이후 애니메이션 단계에서 쓴다.
- **재진입 처리**: `Enter`/`Exit` 실행 중에 들어온 `ChangeState` 요청은 현재 전이를 끝낸 뒤 요청 순서대로 처리한다. `Tick` 안에서 호출한 `ChangeState`는 즉시 처리해도 된다(상태 코드는 호출 뒤 바로 `return`하도록 작성한다).
- 계층형 상태(HSM), 전이 테이블, ScriptableObject 상태는 만들지 않는다(YAGNI).

### 2) 플레이어 — `Assets/_Project/Scripts/Player/`
기존 `PlaceholderPing.cs`는 이 단계에서 건드리지 않는다.

**`MoveInput` (struct)**: `Vector2 Move`, `bool SneakHeld`, `bool JumpPressed`(이번 프레임에 눌림), `bool DashPressed`(이번 프레임에 눌림).

**`PlayerInputReader` (MonoBehaviour)**
- `InputAction` 필드를 스크립트 안에서 선언하고 기본 바인딩을 넣는다. `OnEnable`에서 Enable, `OnDisable`에서 Disable. `Assets/InputSystem_Actions.inputactions`는 수정하지 않는다.
- `MoveInput Read()`를 제공한다. `PlayerController`가 `Update`에서 호출한다(실행 순서 문제 방지를 위해 리더가 스스로 갱신하지 않고 호출될 때 폴링한다). `JumpPressed`/`DashPressed`는 `WasPressedThisFrame()`으로 판정한다.
- 기본 키(초기 값, 이 단계에서 확정):

| 동작 | 키 | 비고 |
| --- | --- | --- |
| 이동 | WASD | 기본 이동이 **달리기**다 |
| 대시 | Left Shift | 눌렀을 때 1회 |
| 조용히 걷기 | Left Ctrl | **누르는 동안** 느리고 조용하게 이동 |
| 점프 | Space | 눌렀을 때 1회 |

**`PlayerController` (MonoBehaviour, `[RequireComponent(typeof(CharacterController))]`)**
- `StateMachine<PlayerController>`를 만들고 세 상태를 등록한 뒤 `Grounded`로 `Start`한다. `Update`에서 `Read()` → 입력 보관 → `machine.Tick(Time.deltaTime)` 순서로 호출한다.
- 모든 수치와 `movementReference`는 이 컴포넌트의 인스펙터 필드다. 상태가 `Owner`를 통해 읽는다. 수치는 조정을 전제로 한 **초기 값**이다.
- 인스펙터 디버그용으로 현재 상태 이름을 읽기 전용으로 표시한다(`CurrentStateName`).
- 이동 방향은 `movementReference`(Transform, 인스펙터 필드)의 수평 방향을 기준으로 한다. 비어 있으면 월드 축 기준이다. 카메라는 Step 2에서 연결한다.
- 캐릭터는 이동 방향으로 부드럽게 회전한다.
- 공개 읽기 전용 속성 `bool IsQuiet`: 조용히 걷기 상태면 `true`. 소음 시스템은 범위 밖이지만 이후 단계가 읽을 수 있게 값만 노출한다.

| 항목 | 초기 값 |
| --- | --- |
| moveSpeed (기본 이동, 달리기) | 5.5 m/s |
| sneakSpeed (Ctrl, 조용히 걷기) | 3 m/s |
| dashSpeed / dashDuration / dashCooldown | 10 m/s / 0.2 s / 1.5 s |
| jumpHeight | 1.0 m |
| gravity | -20 m/s² |
| turnSpeed | 720 °/s |

**상태와 전이**

| 상태 | 동작 | 전이 |
| --- | --- | --- |
| `PlayerGroundedState` | 입력 방향으로 이동. `SneakHeld`면 `sneakSpeed`, 아니면 `moveSpeed`. 지면에 붙어 있도록 약한 하향 속도를 준다. | `JumpPressed` → `Airborne`(점프 속도 부여). `DashPressed`이고 쿨다운이 끝났으면 → `Dash`. 지면을 벗어나면 → `Airborne` |
| `PlayerAirborneState` | 중력 적용. 수평 방향은 입력으로 바꿀 수 있고 속도는 **이륙 시점의 속도를 유지**한다(조용히 걷기 중 점프하면 느린 채로 유지). 공중에서는 점프도 대시도 시작할 수 없다. | 착지 → `Grounded` |
| `PlayerDashState` | `dashDuration` 동안 `dashSpeed`로 고정 방향 이동. 방향은 이동 입력이 있으면 그 방향, 없으면 현재 바라보는 방향. 대시 중에는 방향을 바꾸지 않는다. | 시간이 끝나면 지면이면 → `Grounded`, 아니면 → `Airborne` |

- 점프는 지면에서만 가능하다. 대시는 **지면에서만 시작**할 수 있다.
- 대시 쿨다운은 상태 객체가 아니라 `PlayerController`가 가진다(상태는 재진입되므로). **쿨다운은 대시 시작 시점부터 측정**한다(`dashCooldown` 1.5초 안에 `dashDuration` 0.2초가 포함된다).
- 점프 높이는 `v = sqrt(jumpHeight * -2 * gravity)`로 계산한다. 중력은 직접 적용한다.
- 위 두 가지(대시 지면 한정, 쿨다운 시작 시점)와 공중 속도 유지는 이 지시서가 정한 기본 동작이다. 조작감 때문에 바꿔야 하면 임의로 확장하지 말고 보고서의 "남은 문제"에 적는다.
- `CharacterController.isGrounded`는 깜빡일 수 있다. 지면 밀착용 약한 하향 속도로 안정시키되 값은 인스펙터 필드로 둔다.

### 3) 프리팹과 씬
- `Player_TEMP` 프리팹(`Prefabs/Characters/`): 루트에 `CharacterController`, `PlayerController`, `PlayerInputReader`. 자식에 임시 비주얼 `Visual_TEMP_Capsule`. 로직 코드가 메시·머티리얼에 직접 의존하지 않게 한다. 비주얼 자식에는 콜라이더를 두지 않는다(`CharacterController`와 겹침).
- `Sandbox_Player.unity`(`Scenes/Sandbox/`): 바닥, 높이가 다른 상자 몇 개(점프 확인용), `Player_TEMP` 배치. 카메라와 조명은 샌드박스 용도로 둔다.
- `02_HouseRaid.unity`: `PlayerSpawn` 위치에 `Player_TEMP` 인스턴스를 배치하고 그레이박스 위에서 이동·점프가 되는지 확인한다. 바닥이나 벽에 콜라이더가 없어 이동이 안 되면 **씬 환경을 고치지 말고 보고서에 적는다**.

### 4) 단위 테스트 — `Assets/_Project/Tests/EditMode/`
- Unity Test Framework(EditMode, 패키지 `com.unity.test-framework`는 이미 `manifest.json`에 있다. **Packages 변경 금지**).
- `NutNut.Tests.EditMode.asmdef`: `NutNut.StateMachine` 참조, `UnityEngine.TestRunner`/`UnityEditor.TestRunner` 참조, 플랫폼은 Editor만, `overrideReferences`로 `nunit.framework.dll`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]`.
- `StateMachineTests.cs`에서 최소한 다음을 검증한다:
  - `Start`가 초기 상태 `Enter(null)`을 호출하고 `OnStateChanged(null, 초기)`가 발생한다.
  - `ChangeState`가 `Exit(next)` → `Enter(previous)` 순서로 호출하고, 인자(이전/다음 상태)가 올바르다.
  - 같은 상태로의 `ChangeState`는 `Exit`/`Enter`/이벤트를 호출하지 않는다.
  - 미등록 상태 `ChangeState`/`Start`, 중복 `Register`, 이중 `Start`는 `InvalidOperationException`.
  - `Tick`이 현재 상태의 `Tick(deltaTime)`을 호출하고, 시작 전 `Tick`은 아무 일도 하지 않는다.
  - `Enter` 안에서 요청한 `ChangeState`가 현재 전이를 끝낸 뒤 적용된다.
  - `Current`, `Previous`, `CurrentStateName`이 전이마다 갱신된다.
- 플레이어 상태(CharacterController 의존)는 단위 테스트 대상이 아니다. 에디터 Play로 확인한다.

### 하지 말아야 할 것 (범위 밖)
- 카메라(Step 2), 줍기(Step 3), 인벤토리, 탈출 지점
- 벽타기, 스태미나, 소음 시스템, 애니메이션
- 줍기·벽타기 등 **미래 행동용 빈 상태나 확장 포인트** (이후 단계에서 상태를 추가한다)
- NPC, 개 구현 (코어를 재사용할 뿐 이 단계에서 만들지 않는다)
- 기존 `Assets/_Project/Scripts/Core/` 파일 수정(신규 `Core/StateMachine/` 폴더만 예외), 공용 inputactions 수정, ProjectSettings/Packages 변경
- 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  - **EditMode 테스트가 모두 통과한다**(Unity Test Runner 또는 Unity MCP `run_tests`).
  - Sandbox에서 기본 이동(달리기) / Ctrl 조용히 걷기 / Shift 대시 / Space 점프가 각각 동작한다.
  - 대시는 쿨다운 중 재사용되지 않고, 점프와 대시는 공중에서 시작되지 않는다.
  - 인스펙터에서 현재 상태 이름이 전이에 따라 `Grounded` / `Airborne` / `Dash`로 바뀐다.
  - `movementReference`를 비워도 동작한다.
  - `02_HouseRaid`의 `PlayerSpawn`에 배치된 상태로 Play가 오류 없이 시작된다.
  - 콘솔에 오류와 경고가 없다.
  - `Scripts/Core/StateMachine/` 코드에 `UnityEngine` 참조가 없다.
- 검증 방법:
  - 단위 테스트는 Test Runner/Unity MCP로 실행하고 통과·실패 개수를 보고한다.
  - 에디터에서 Play하고 실제 키 입력으로 동작을 확인한다. 확인한 항목과 못 한 항목을 구분해서 보고한다.
  - Unity MCP로 콘솔 오류, 프리팹 구조(컴포넌트, 자식 비주얼), 씬 배치를 확인할 수 있다.
  - **컴파일 성공만으로 동작 검증으로 보고하지 않는다.** 키 입력 조작감은 사람이 Play에서 확인해야 하므로, 못 했다면 미검증으로 적는다.

## SM 결정이 필요한 항목
- 없음. StateMachine 코어 위치(`Scripts/Core/StateMachine/`)는 합의 완료다.
- 새 폴더 `Assets/_Project/Tests/EditMode/`의 재웅 소유 등록은 `week1-dev-roadmap.md` 소유표에 반영했다. 이견이 있으면 SM이 PR에서 알려 준다.
- 조작 키와 수치는 초기 값이며 인스펙터/필드에서 바꿀 수 있게 만든다.

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Capsule 등)로 만든다. 실제 모델·텍스처는 나중에 교체.
- 외형(메시/머티리얼)은 로직 GameObject의 **자식 오브젝트**로 분리한다. 로직은 부모, 비주얼은 자식.
- 로직 코드가 특정 메시·머티리얼에 직접 의존하지 않게 한다.
- 임시 프리미티브는 이름에 TEMP를 표시한다(예: `Visual_TEMP_Capsule`).
- 애니메이션은 이 단계에서 연결하지 않는다. `OnStateChanged` 이벤트는 이후 애니메이션 단계가 쓴다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 1주차 Step 1(플레이어 이동, 재사용 StateMachine 기반) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #13 본문과 최신 댓글 (지시서 변경 댓글 포함)
- Docs/Handoffs/week1-jaewoong-step1-movement.md  (설계, 상태/전이표, 코어 API 명세가 여기 있다)
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop

[할 일]
1) StateMachine 코어: Assets/_Project/Scripts/Core/StateMachine/ (신규 폴더, SM 합의 완료)
- 제네릭 StateMachine<TOwner> / abstract State<TOwner>. 순수 C#(UnityEngine 참조 금지), 전역 네임스페이스.
- State: Enter(previous)/Tick(dt)/Exit(next). StateMachine: Register, Start<T>, ChangeState<T>(같은 상태 전이는 무시), Tick, Current/Previous/CurrentStateName, OnStateChanged(이전, 현재).
- Enter/Exit 중 들어온 ChangeState는 현재 전이가 끝난 뒤 순서대로 처리. 미등록/중복 등록/이중 Start는 InvalidOperationException.
- StateMachine.asmdef(이름 NutNut.StateMachine, autoReferenced)를 같은 폴더에 둔다. 세부 규격은 지시서 "1) StateMachine 코어" 그대로.
- HSM, 전이 테이블, ScriptableObject 상태는 만들지 않는다.

2) 플레이어: Assets/_Project/Scripts/Player/
- MoveInput(struct), PlayerInputReader(InputAction 필드 선언, 새 Input System만, Read()로 폴링), PlayerController(StateMachine<PlayerController> 보유, 수치/movementReference/대시 쿨다운 보유), 상태 3개: PlayerGroundedState / PlayerAirborneState / PlayerDashState.
- 상태는 InputAction을 직접 읽지 않고 PlayerController가 보관한 MoveInput만 읽는다.
- 키: WASD 이동(기본 이동이 달리기), Left Shift = 대시(누를 때 1회), Left Ctrl = 조용히 걷기(누르는 동안), Space = 점프.
- 수치(인스펙터 필드): moveSpeed 5.5, sneakSpeed 3, dashSpeed 10 / dashDuration 0.2 / dashCooldown 1.5, jumpHeight 1.0, gravity -20, turnSpeed 720.
- 전이/규칙은 지시서 표 그대로: 점프와 대시는 지면에서만 시작, 쿨다운은 대시 시작 시점부터, 공중 수평 속도는 이륙 시점 속도 유지, 대시 중 방향 고정. IsQuiet 속성 노출(소음 시스템은 만들지 않음).
- 이동 기준은 movementReference(Transform, 비면 월드 축). CharacterController 기반, 이동 방향으로 부드럽게 회전.
- 인스펙터에서 현재 상태 이름이 보이게 한다.

3) 프리팹/씬
- Player_TEMP 프리팹(Prefabs/Characters/): 루트에 CharacterController + PlayerController + PlayerInputReader, 자식에 Visual_TEMP_Capsule(콜라이더 없음).
- Scenes/Sandbox/Sandbox_Player.unity 에서 확인(바닥, 높이 다른 상자들, Player_TEMP).
- 02_HouseRaid 의 PlayerSpawn 에 Player_TEMP 배치. 환경 오브젝트는 수정하지 말고 문제가 있으면 보고만.

4) 단위 테스트: Assets/_Project/Tests/EditMode/
- NutNut.Tests.EditMode.asmdef(NutNut.StateMachine 참조, Editor 전용, UNITY_INCLUDE_TESTS) + StateMachineTests.cs.
- 검증 항목은 지시서 "4) 단위 테스트" 목록 그대로(Start/전이 순서와 인자/같은 상태 무시/예외/Tick/재진입/Current·Previous).
- Packages/manifest.json 은 수정하지 않는다(test-framework 이미 있음).

[범위 밖]
- 카메라, 줍기, 인벤토리, 탈출 지점, 벽타기, 스태미나, 소음 시스템, 애니메이션
- 미래 행동용 빈 상태/확장 포인트, NPC·개 구현
- 기존 Scripts/Core 파일 수정 금지(읽기만. 신규 Core/StateMachine 폴더만 예외), 다른 담당 폴더/씬 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지
- 기존 PlaceholderPing.cs 는 건드리지 않는다

[완료 기준 / 검증]
- EditMode 테스트 전부 통과(Test Runner 또는 Unity MCP run_tests, 통과/실패 개수 보고)
- Sandbox 에서 달리기(기본)/Ctrl 조용히 걷기/Shift 대시/Space 점프 동작, 대시 쿨다운, 공중 점프·대시 불가, 상태 이름 전이 표시, 콘솔 오류·경고 없음
- 02_HouseRaid PlayerSpawn 배치 상태로 Play 시작 시 오류 없음
- Core/StateMachine 코드에 UnityEngine 참조 없음
- 실제 에디터 Play 또는 Unity MCP로 검증. CLI 컴파일만으로 동작 검증 보고 금지. 키 입력 조작감을 확인하지 못했다면 미검증으로 명시.

[커밋 / 보고]
- dev/InGame 커밋·push (코어, 테스트, 플레이어/프리팹/씬을 의미 단위로 나눠 커밋해도 됨)
- 완료 후 Docs/Handoffs/result-template.md 양식 보고서를 Issue #13 댓글에 올림. 미검증 항목 명시.
```
