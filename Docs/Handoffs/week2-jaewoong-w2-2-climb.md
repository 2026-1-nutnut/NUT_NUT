# 작업 지시서 (Kiro → Codex) — 재웅 2주차 W2-2: 벽오르기

## Issue 번호 / 목표
- Issue: #64
- 목표: 플레이어가 **표시한 오브젝트에 한해** 벽을 오를 수 있게 한다. 기획서의 "끈끈이 주먹: 벽을 탈 수 있다(특정 위치에서만 빠르게 상하 이동 가능)"에 해당하는 프로토타입이다. 스태미나는 없다.
- 이 단계는 **오르기까지**다. 끈끈이 주먹 아이템 구매·해금, 소음, 오르기 애니메이션, 임의의 벽 자동 감지는 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
- **선행 조건: W2-1 물건 밀기(Issue #44)가 develop에 병합된 뒤에 시작한다.** 이 단계는 W2-1에서 바뀐 `PlayerController`의 상태 등록 구조와 `States/` 폴더 위에 만든다. 병합 후에도 `Scripts/Player/States/PlayerPushState.cs`가 없으면 **작업을 시작하지 말고 Issue에 보고한다.**

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Player/`, `Assets/_Project/Scripts/Raid/` (**이번 단계에 한해 `PlayerController.cs`와 `States/` 수정 허용**. `PlayerGroundedState`의 전환 조건 추가를 포함한다.)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**오르기 확인용 TEMP 오브젝트 배치만**)
- 프리팹: `Assets/_Project/Prefabs/Characters/Player_TEMP.prefab`(컴포넌트 추가), `Assets/_Project/Prefabs/Items/`(신규 `Climbable_TEMP.prefab`)
- `ProjectSettings`는 변경하지 않는다(레이어 추가가 필요하면 보고서에 적고 SM 승인을 받는다).

## 관련 API / 선행 작업
- 선행 작업(의존): 재웅 Step 1(이동·StateMachine), Step 2(카메라), W2-1(물건 밀기) 병합
- 기존 구조(W2-1 이후):
  - `PlayerController`: `StateMachine<PlayerController>`에 `Grounded` / `Airborne` / `Dash` / `Push` 상태를 등록한다. `MoveDirection`(카메라 기준 방향), `CurrentInput`(`MoveInput`), `VerticalVelocity`, `IsGrounded`, `Move(...)`를 제공한다.
  - `PlayerPusher`: `OnControllerColliderHit`에서 접촉한 `Pushable`과 면 법선을 기록하고, `PlayerGroundedState`가 이동 입력이 상자 안쪽 30도 이내이면 `PlayerPushState`로 전환한다. **벽오르기는 같은 방식으로 만든다.**
  - `MoveInput`: `Move`(Vector2, 입력 원본), `SneakHeld`, `JumpPressed`, `DashPressed`
- 입력 규칙: 새 Input System만. 새 키는 만들지 않는다(기존 이동 입력 W/A/S/D와 Space를 쓴다).
- 규칙: `AGENTS.md` 6장.

## 구현 범위

### 해야 할 것
- `ClimbableSurface` (`Scripts/Raid/`, `MonoBehaviour`, 전역 네임스페이스, 콜라이더가 있는 오브젝트에 붙인다): **오를 수 있는 오브젝트의 표시**다. 이 컴포넌트가 붙은 오브젝트만 오를 수 있다.
  - 인스펙터: `climbSpeed`(기본 2 m/s), `lateralSpeedRatio`(기본 0.5, 옆 이동은 `climbSpeed`에 이 비율을 곱한다), `mantleDuration`(기본 0.35 s), `jumpOffSpeed`(기본 4 m/s, 벽에서 뛰어내릴 때 벽 바깥 방향 속도).
  - 오를 수 있는 높이는 콜라이더 `bounds`의 위쪽 끝까지다. 꼭대기 위치를 직접 지정하고 싶으면 선택 필드 `topAnchor`(Transform)를 두고, 비어 있으면 `bounds` 기준으로 계산한다.
  - 읽기 전용 속성으로 위쪽 끝 높이와 옆 이동 가능 범위를 제공한다(상태가 쓴다).
- `PlayerClimber` (`Scripts/Player/`, `MonoBehaviour`): `Player_TEMP` 루트에 붙인다. `PlayerPusher`와 같은 구조다.
  - `OnControllerColliderHit`에서 접촉한 `ClimbableSurface`와 접촉면 법선을 기록한다. `ClimbableSurface`가 없으면 무시한다.
  - 읽기용 `TryGetClimbContact(out ClimbableSurface surface, out Vector3 normal)`와 `ClearClimbContact()`를 제공한다.
- `PlayerClimbState` (`Scripts/Player/States/`, `State<PlayerController>`): 오르는 동안의 상태다. 이름은 `"Climb"`.
  - **진입**: `PlayerGroundedState`에서, 접촉 중인 `ClimbableSurface`가 있고 이동 입력이 벽 안쪽 방향의 **30도 이내**이면 전환한다. 밀기 전환보다 `ClimbableSurface`가 우선하지 않는다(접촉한 대상이 `Pushable`이면 기존대로 밀기).
  - **붙어 있는 동안**: 중력을 쓰지 않는다. 플레이어는 벽을 바라보고(`-normal` 방향) 벽면에 붙는다. 입력 원본 `CurrentInput.Move`를 쓴다: **W = 위, S = 아래, A/D = 벽면을 따라 옆으로**. 카메라 방향과 무관하다. 속도는 `ClimbableSurface.climbSpeed`, 옆 이동은 `climbSpeed * lateralSpeedRatio`. 옆 이동은 벽 콜라이더 범위를 벗어나지 않게 막는다.
  - **꼭대기**: 플레이어 발 위치가 위쪽 끝에 닿으면 `mantleDuration` 동안 위쪽 면 위로 올라서는 이동을 하고 `Grounded`로 돌아간다. 올라선 뒤에는 위쪽 면 위에 서 있어야 한다(`IsGrounded`).
  - **바닥**: 아래로 내려가 발이 지면에 닿으면 `Grounded`로 돌아간다.
  - **뛰어내리기**: `Space`(`JumpPressed`)를 누르면 벽에서 떨어져 `Airborne`으로 전환하고, 벽 바깥 방향으로 `jumpOffSpeed`의 수평 속도와 위쪽 속도를 준다.
  - **취소**: 접촉한 벽이 사라지거나(비활성화·파괴) 플레이어가 벽 범위를 벗어나면 `Airborne`으로 돌아간다.
  - 나갈 때 접촉 기록을 지운다.
- `PlayerController` 수정: `PlayerClimber` 참조(`GetComponent`, 없으면 오르기 기능만 꺼지고 일반 이동은 동작), `PlayerClimbState` 등록, 상태가 쓸 접근자 추가. `PlayerPusher`가 없는 플레이어에서도 동작하는 기존 방식을 유지한다.
- 프리팹과 씬:
  - `Climbable_TEMP.prefab`(`Prefabs/Items/`): 루트에 `BoxCollider`와 `ClimbableSurface`, 자식에 `Visual_TEMP_Cube`. 높이 약 3 m의 벽 모양. 로직이 메시에 직접 의존하지 않게 한다.
  - `Player_TEMP.prefab`: 루트에 `PlayerClimber` 추가. 기존 구성은 유지한다.
  - `Sandbox_Player.unity`: 오를 수 있는 벽 1개, **같은 크기의 일반 벽 1개**(오르기가 안 되는 비교용), 벽 옆에 밀 수 있는 상자 1개(밀어서 발판으로 쓰는 확인용). 이름에 TEMP를 표시한다.
  - `02_HouseRaid.unity`: `PlayerSpawn` 근처에 `Climbable_TEMP` 1개를 배치한다. 기존 환경, 조명, 카메라는 건드리지 않는다.

### 하지 말아야 할 것 (범위 밖)
- **스태미나**, 끈끈이 주먹 아이템·구매·해금, 오르는 능력의 조건 판정
- 임의의 벽을 자동으로 감지해 오르는 기능(표시한 `ClimbableSurface`만 오른다)
- 공중에서 벽 잡기, 모서리 이동, 천장 매달리기
- 소음, 적 반응, 오르기 애니메이션·사운드
- 가방 무게에 따른 오르기 속도 변화
- `ThirdPersonCamera`, `PlayerInteractor`, `PlayerInputReader`, `Pushable`, `PlayerPusher` 수정(밀기 전환 조건을 건드리지 않는다), `Scripts/Core/` 수정
- 공용 inputactions, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋
- 02의 환경 오브젝트와 조명 수정

## 완료 기준 / 검증 방법
- 완료 기준:
  1. `ClimbableSurface`가 붙은 벽 쪽으로 입력 방향 30도 이내로 걸어가면 `PlayerClimbState`로 전환된다. 일반 벽에서는 전환되지 않는다.
  2. 오르는 동안 W는 위, S는 아래, A/D는 옆으로 움직이고, 카메라를 돌려도 이 방향은 그대로다. 속도가 `climbSpeed`, 옆 이동이 `climbSpeed * lateralSpeedRatio`와 일치한다.
  3. 오르는 동안 중력이 적용되지 않아 입력이 없으면 제자리에 붙어 있다.
  4. 옆 이동이 벽 콜라이더 범위를 벗어나지 않는다.
  5. 꼭대기에 닿으면 올라서는 이동을 하고 `Grounded`로 돌아가며, 위쪽 면 위에서 `IsGrounded`가 참이다.
  6. 아래로 내려가 지면에 닿으면 `Grounded`로 돌아간다.
  7. `Space`로 뛰어내리면 `Airborne`이 되어 벽 바깥 방향으로 날아간다.
  8. 벽 옆의 밀 수 있는 상자를 벽 쪽으로 밀어 발판으로 쓸 수 있다(밀기 동작이 오르기 때문에 깨지지 않는다).
  9. `PlayerClimber`가 없는 플레이어에서도 일반 이동이 동작한다.
  10. Step 1 이동(달리기·조용히 걷기·대시·점프), Step 2 카메라, Step 3 줍기, W2-1 밀기가 그대로 동작한다.
  11. 스태미나 관련 필드나 코드가 없다.
  12. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)를 넣어 실제 Input System 경로로 이동·오르기를 재현한다. 플레이어 위치나 상태를 직접 덮어쓰지 않는다.
  - 상태 이름 전이, 오르는 속도, 높이 변화, 꼭대기 도달 후 위치를 수치로 보고서에 붙인다.
  - 사람이 실제로 오를 때의 느낌(벽에 붙는 위치, 모서리 걸림, 올라서는 연출)은 담당자 확인이 필요하다. 확인하지 못했다면 미검증으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** 로컬에만 있는 변경이나 이전 커밋 기준의 계측은 완료 보고로 인정하지 않는다.

## SM 결정이 필요한 항목
- 없음. 다음은 이 지시서가 정한 초기 값이며 인스펙터에서 조정한다: 진입 조건(벽 안쪽 30도 이내 자동 진입), 오르는 속도, 옆 이동 비율, 맨틀링 시간, 뛰어내리기 속도.
- 이 단계에 한해 `PlayerController.cs`와 `States/` 수정을 허용한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Cube)로 만든다. 외형은 로직 오브젝트의 **자식**으로 분리하고 이름에 TEMP를 표시한다. 머티리얼은 인스펙터에서 교체 가능하게 둔다.
- 오르기 애니메이션은 이 단계에서 만들지 않는다. 이후 `StateMachine.OnStateChanged`와 상태 이름 `"Climb"`로 연결한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 2주차 W2-2(벽오르기) 작업을 진행해줘. W2-1(물건 밀기, Issue #44)이 develop 에 병합된 뒤에 시작한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #64 본문과 최신 댓글
- Docs/Handoffs/week2-jaewoong-w2-2-climb.md
- Docs/Handoffs/week2-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- 병합 후 Scripts/Player/States/PlayerPushState.cs 가 없으면 작업하지 말고 Issue 에 보고한다(W2-1 병합 대기).
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Raid/ClimbableSurface.cs: 오를 수 있는 오브젝트 표시. climbSpeed(2) / lateralSpeedRatio(0.5) / mantleDuration(0.35) / jumpOffSpeed(4), 선택 topAnchor. 위쪽 끝 높이와 옆 이동 범위를 읽기 전용으로 제공.
- Scripts/Player/PlayerClimber.cs: PlayerPusher 와 같은 구조. OnControllerColliderHit 에서 ClimbableSurface 접촉과 법선을 기록, TryGetClimbContact / ClearClimbContact.
- Scripts/Player/States/PlayerClimbState.cs (Name "Climb"): PlayerGroundedState 에서 접촉 중이고 입력이 벽 안쪽 30도 이내면 진입(Pushable 접촉이면 기존 밀기 유지). 중력 없음, 벽을 바라보고 붙음. CurrentInput.Move 원본으로 W=위 / S=아래 / A·D=옆(카메라 무관), 옆 이동은 콜라이더 범위 내. 꼭대기에서 mantleDuration 동안 올라서고 Grounded. 지면에 닿으면 Grounded. Space 로 벽 바깥 방향 jumpOffSpeed 로 Airborne. 벽 소멸/범위 이탈 시 Airborne.
- PlayerController.cs / PlayerGroundedState.cs 수정(이번 단계에 한해 허용): PlayerClimber 참조(없으면 오르기만 꺼짐), PlayerClimbState 등록, 접근자.
- Prefabs/Items/Climbable_TEMP.prefab(BoxCollider + ClimbableSurface, 자식 Visual_TEMP_Cube, 높이 약 3m), Player_TEMP 에 PlayerClimber 추가.
- Sandbox_Player: 오를 수 있는 벽 1, 같은 크기 일반 벽 1, 벽 옆 밀 수 있는 상자 1. 02_HouseRaid: PlayerSpawn 근처 Climbable_TEMP 1개. 환경·조명·카메라는 건드리지 않는다.

[범위 밖]
- 스태미나, 끈끈이 주먹 아이템·해금, 임의 벽 자동 감지, 공중 벽 잡기, 모서리·천장, 소음, 적 반응, 애니메이션·사운드, 무게별 속도
- ThirdPersonCamera / PlayerInteractor / PlayerInputReader / Pushable / PlayerPusher / Scripts/Core 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~12 통과 (표시한 벽만 진입·일반 벽 불가, W/S/A/D 방향·카메라 무관·속도 일치, 중력 없음, 옆 이동 범위, 꼭대기 올라서기, 바닥 복귀, Space 뛰어내리기, 상자 밀어 발판 사용, PlayerClimber 없을 때 일반 이동, 기존 기능 유지, 스태미나 없음, 콘솔 깨끗)
- Unity MCP 로 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 실제 Input System 경로 검증, 수치를 보고서에 첨부. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 실제 오를 때의 느낌을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #64 댓글에 올림. 미검증 항목 명시.
```