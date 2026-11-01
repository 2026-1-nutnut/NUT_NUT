# 작업 지시서 (Kiro → Codex) — 재웅 1주차 Step 1: 플레이어 이동

## Issue 번호 / 목표
- Issue: #13
- 목표: 다람쥐 플레이어의 기본 이동(걷기, 달리기, 대시, 점프)을 구현한다. 카메라, 줍기, 인벤토리는 이후 단계이므로 이 단계에 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop @ e94a6c9

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Player/`
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`(신규), `Assets/_Project/Scenes/02_HouseRaid.unity`(Player 프리팹 배치만)
- 프리팹: `Assets/_Project/Prefabs/Characters/`

## 관련 API / 선행 작업
- 관련 공통 API: 없음 (이 단계는 Core API를 사용하지 않는다)
- 선행 작업(의존): 없음

## 구현 범위

### 해야 할 것
- `Player_TEMP` 프리팹: 루트에 `CharacterController`와 이동 스크립트, 자식에 임시 비주얼(`Visual_TEMP_Capsule`)을 둔다.
- 이동 4종:
  - **걷기**: 기본 이동.
  - **달리기**: 키를 누르고 있는 동안 걷기보다 빠르게.
  - **대시**: 눌렀을 때 바라보는(이동 중인) 방향으로 짧게 급가속. 지속 시간과 쿨다운이 있다. 대시 중에는 방향을 바꾸지 않는다.
  - **점프**: 지면에서만 가능. 중력은 직접 적용한다.
- 이동 방향은 `movementReference`(Transform, 인스펙터 필드) 의 수평 방향을 기준으로 한다. 값이 비어 있으면 월드 축 기준으로 동작한다. 카메라는 Step 2에서 연결한다.
- 캐릭터는 이동 방향으로 부드럽게 회전한다.
- 수치는 전부 인스펙터 필드로 노출한다. 아래는 조정을 전제로 한 **초기 값**이다.

| 항목 | 초기 값 |
| --- | --- |
| walkSpeed | 3 m/s |
| runSpeed | 5.5 m/s |
| dashSpeed / dashDuration / dashCooldown | 10 m/s / 0.2 s / 1.5 s |
| jumpHeight | 1.0 m |
| gravity | -20 m/s² |

- 입력은 **새 Input System**으로 처리한다. 프로젝트는 `activeInputHandler: 1`(신규만 활성)이라 `UnityEngine.Input`을 쓰면 오류가 난다.
  - `Assets/InputSystem_Actions.inputactions`는 공용이라 수정하지 않는다.
  - 스크립트 안에 `InputAction` 필드로 선언해 기본 바인딩을 넣는다. `OnEnable`에서 Enable, `OnDisable`에서 Disable.
  - 기본 키(초기 값): 이동 WASD, 달리기 Left Shift(누르는 동안), 점프 Space, 대시 Left Ctrl.
- `Sandbox_Player.unity`: 바닥, 높이가 다른 상자 몇 개(점프 확인용), `Player_TEMP` 배치.
- `02_HouseRaid.unity`: `PlayerSpawn` 위치에 `Player_TEMP` 인스턴스를 배치하고 그레이박스 위에서 이동·점프가 되는지 확인한다. 바닥이나 벽에 콜라이더가 없어 이동이 안 되면 **씬 환경을 고치지 말고 보고서에 적는다**.

### 하지 말아야 할 것 (범위 밖)
- 카메라(Step 2), 줍기(Step 3), 인벤토리, 탈출 지점
- 벽타기, 스태미나, 소음, 애니메이션
- `Assets/_Project/Scripts/Core/` 수정, 공용 inputactions 수정, ProjectSettings/Packages 변경
- 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  - Sandbox에서 걷기 / 달리기 / 대시 / 점프가 각각 동작한다.
  - 대시는 쿨다운 중 재사용되지 않고, 점프는 공중에서 다시 되지 않는다.
  - `movementReference`를 비워도 동작한다.
  - `02_HouseRaid`의 `PlayerSpawn`에 배치된 상태로 Play가 오류 없이 시작된다.
  - 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - 에디터에서 Play하고 실제 키 입력으로 4종 동작을 확인한다. 확인한 항목과 못 한 항목을 구분해서 보고한다.
  - Unity MCP로 콘솔 오류, 프리팹 구조(컴포넌트, 자식 비주얼), 씬 배치를 확인할 수 있다.
  - **컴파일 성공만으로 동작 검증으로 보고하지 않는다.** 키 입력 조작감은 사람이 Play에서 확인해야 하므로, 못 했다면 미검증으로 적는다.

## SM 결정이 필요한 항목
- 없음. (조작 키와 수치는 초기 값이며 인스펙터에서 바꿀 수 있게 만든다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Capsule 등)로 만든다. 실제 모델·텍스처는 나중에 교체.
- 외형(메시/머티리얼)은 로직 GameObject의 **자식 오브젝트**로 분리한다. 로직은 부모, 비주얼은 자식.
- 로직 코드가 특정 메시·머티리얼에 직접 의존하지 않게 한다.
- 임시 프리미티브는 이름에 TEMP를 표시한다(예: `Visual_TEMP_Capsule`).
- 애니메이션은 이 단계에서 연결하지 않는다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 1주차 Step 1(플레이어 이동) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #13 본문과 최신 댓글
- Docs/Handoffs/week1-jaewoong-step1-movement.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop

[할 일]
- Assets/_Project/Scripts/Player/ 에 이동 스크립트 구현: 걷기, 달리기(누르는 동안), 대시(지속시간+쿨다운), 점프(지면에서만).
- CharacterController 기반. 이동 기준은 movementReference(Transform, 비면 월드 축). 수치는 전부 인스펙터 필드(초기 값은 지시서 표 참고).
- 입력은 새 Input System만 사용(UnityEngine.Input 금지). 스크립트 내 InputAction 필드로 선언, 공용 inputactions 수정 금지.
- Player_TEMP 프리팹(Prefabs/Characters/): 루트에 로직, 자식에 Visual_TEMP_Capsule.
- Sandbox_Player.unity 에서 확인하고, 02_HouseRaid 의 PlayerSpawn 에 프리팹 배치.

[범위 밖]
- 카메라, 줍기, 인벤토리, 탈출 지점, 벽타기, 스태미나, 애니메이션
- 다른 담당 폴더/씬 수정 금지, Core 읽기만, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지
- 02_HouseRaid 의 환경 오브젝트는 수정하지 말고 문제가 있으면 보고만

[완료 기준 / 검증]
- Sandbox 에서 4종 이동 동작, 대시 쿨다운, 공중 점프 불가, 콘솔 오류 없음
- 실제 에디터 Play 또는 Unity MCP로 검증. CLI 컴파일만으로 동작 검증 보고 금지. 키 입력 조작감을 확인하지 못했다면 미검증으로 명시.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #13 댓글에 올림. 미검증 항목 명시.
```
