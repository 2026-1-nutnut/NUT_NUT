# 작업 지시서 (Kiro → Codex) — 재웅 1주차 Step 2: 3인칭 카메라

## Issue 번호 / 목표
- Issue: #31
- 목표: 배틀그라운드 같은 **3인칭 추적 카메라**를 직접 스크립트로 만든다. 우클릭을 누른 채 마우스를 움직이면 플레이어를 중심으로 카메라가 회전하고, 마우스 휠로 줌인·줌아웃한다. 플레이어의 이동 방향은 이 카메라 기준이 된다.
- 마을용 세미탑뷰 카메라는 이 단계에 포함하지 않는다(별도 단계로 분리).
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영, Step 1 병합 포함)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Player/Camera/` (신규 폴더)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**카메라 설정과 플레이어 인스턴스의 `movementReference` 연결만**)
- 프리팹: 변경하지 않는다(`Player_TEMP`에는 씬 인스턴스 오버라이드로만 연결)

## 관련 API / 선행 작업
- 관련 공통 API: 없음. 기존 `PlayerController`의 `movementReference`(인스펙터 필드)에 카메라 Transform을 연결한다. `PlayerController`는 수정하지 않는다.
- 선행 작업(의존): 재웅 Step 1(Issue #13, PR #30) 병합 완료
- 규칙: `AGENTS.md` 6장. 카메라는 지역 씬이 각자 갖는다. 카메라가 플레이어를 참조하는 것은 **같은 씬 안의 참조**라서 인스펙터로 연결해도 된다.
- 입력 규칙: `activeInputHandler: 1`(신규 Input System만). `UnityEngine.Input` 사용 금지.

## 구현 범위

### 해야 할 것
- `ThirdPersonCamera` (`MonoBehaviour`, 전역 네임스페이스): 카메라 오브젝트에 붙인다. 이름이 `UnityEngine.Camera`와 겹치지 않게 한다.
  - **추적 대상**: `target`(Transform, 인스펙터 필드). 대상의 위치에 `pivotOffset`(기본 `(0, 1.4, 0)`)을 더한 점을 회전 중심으로 삼는다.
  - **회전(우클릭)**: 우클릭을 **누르고 있는 동안** 마우스 이동량으로 카메라가 중심점을 기준으로 회전한다. 좌우 이동 = yaw, 상하 이동 = pitch. 마우스를 위로 올리면 시선이 위로 향하고(카메라가 낮아짐), 아래로 내리면 시선이 아래로 향한다(카메라가 높아짐). 우클릭을 떼면 그 각도를 유지한다(자동 복귀 없음).
  - **줌(마우스 휠)**: 마우스 휠을 돌리면 카메라와 중심점 사이 거리가 바뀐다. **휠 위 = 줌인, 휠 아래 = 줌아웃(더 넓게 보임)**. 우클릭 회전 중에도 줌이 된다. 마우스 이동이나 좌클릭 드래그는 줌에 영향을 주지 않는다. `zoomSensitivity`는 휠 입력 단위당 거리(m)이다.
  - **UI 위 보호**: 포인터가 UI 위에 있는 동안에는(`EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()`) 줌하지 않는다. `EventSystem`이 없는 씬에서는 그냥 동작해야 한다(null 안전).
  - **커서**: 우클릭 회전 중에는 커서를 잠그고 숨긴다(`CursorLockMode.Locked`, 숨김). 우클릭을 떼거나 컴포넌트가 비활성화·파괴될 때 반드시 원래대로 되돌린다(`None`, 표시).
  - **충돌 보정**: 중심점에서 원하는 카메라 위치로 `SphereCast`를 쏴서 벽·바닥에 막히면 그 앞까지 거리를 줄인다. 추적 대상 자신의 콜라이더는 무시한다. 충돌 레이어는 `collisionMask`(LayerMask, 인스펙터)로 둔다. 가정집 실내에서 벽을 뚫고 보이지 않게 하는 용도다.
  - **부드러움**: 추적 위치와 줌 거리는 `smoothTime`(기본 0.05초)으로 부드럽게 따라가고, 회전은 지연 없이 즉시 반영한다.
  - 갱신은 `LateUpdate`에서 한다(플레이어는 `Update`에서 이동한다).
- 입력은 **스크립트 안의 `InputAction` 필드**로 선언하고 `OnEnable`에서 Enable, `OnDisable`에서 Disable한다. 공용 `InputSystem_Actions.inputactions`는 수정하지 않는다. 기본 바인딩(초기 값):

| 동작 | 입력 |
| --- | --- |
| 회전 누르기 | 마우스 오른쪽 버튼 (누르는 동안) |
| 회전 이동량 | 마우스 delta |
| 줌 | 마우스 휠 (`<Mouse>/scroll/y`) |

- 인스펙터 필드와 **초기 값**(조정을 전제로 한다):

| 항목 | 초기 값 |
| --- | --- |
| pivotOffset | (0, 1.4, 0) |
| defaultDistance / minDistance / maxDistance | 4.5 m / 2 m / 8 m |
| initialPitch / minPitch / maxPitch | 20° / -15° / 70° (양수 = 아래를 내려다봄) |
| rotationSensitivity | 0.15 °/pixel |
| zoomSensitivity | 0.02 m/pixel |
| smoothTime | 0.05 s |
| collisionRadius | 0.25 m |

- 시작할 때 yaw는 `target`이 바라보는 방향의 뒤쪽에서 시작하도록 초기화한다. `target`이 비어 있으면 오류 로그를 남기고 아무것도 하지 않는다.
- **이동 기준 연결**: 씬의 `Player_TEMP` 인스턴스의 `PlayerController.movementReference`에 이 카메라의 Transform을 연결한다(씬 인스턴스 오버라이드). 연결 후 카메라를 회전시킨 뒤 W를 누르면 **카메라가 바라보는 방향으로** 이동해야 한다.
- 씬 작업:
  - `Sandbox_Player.unity`: 기존 고정 카메라 대신(또는 그 카메라에) `ThirdPersonCamera`를 붙이고 `target`을 플레이어에 연결한다. 확인용으로 카메라와 플레이어 사이에 막을 벽을 하나 둔다.
  - `02_HouseRaid.unity`: **기존 `Main Camera`**에 `ThirdPersonCamera`를 붙이고 `target`을 `PlayerSpawn` 아래 `Player_TEMP`에 연결한다. 기존 환경 오브젝트, 조명, 카메라의 `AudioListener`는 건드리지 않는다.

### 하지 말아야 할 것 (범위 밖)
- 마을 세미탑뷰 카메라(별도 단계), 좌우 어깨 전환, 조준·확대 시점, 카메라 흔들림, 쿼터뷰
- Cinemachine 등 패키지 추가(`Packages` 변경 금지), `PlayerController` 수정, 프리팹 수정
- 줍기, 인벤토리, 탈출 지점, 애니메이션
- 공용 inputactions 수정, ProjectSettings 변경, 문서 파일 커밋
- 02의 환경 오브젝트·조명 수정

## 완료 기준 / 검증 방법
- 완료 기준: Sandbox와 `02_HouseRaid`에서 아래가 확인된다.
  1. 우클릭을 누른 채 마우스를 움직이면 카메라가 플레이어를 중심으로 회전하고, 거리는 유지된다. 우클릭을 떼면 각도가 유지된다.
  2. pitch가 `minPitch`~`maxPitch` 범위를 벗어나지 않는다.
  3. 휠 아래 = 줌아웃, 위 = 줌인이고 마우스 이동·좌클릭 드래그는 줌에 영향이 없으며 거리가 `minDistance`~`maxDistance` 범위를 벗어나지 않는다.
  4. 카메라를 90° 회전한 뒤 W를 누르면 플레이어가 카메라가 바라보는 방향으로 이동한다.
  5. 카메라와 플레이어 사이에 벽이 있으면 카메라가 벽 앞까지 당겨지고, 벽이 없어지면 원래 거리로 돌아온다. 추적 대상 자신의 콜라이더에는 걸리지 않는다.
  6. 회전 중 커서가 잠기고 숨겨지며, 우클릭을 떼면 복원된다. Play를 중지하거나 컴포넌트를 끄면 잠긴 채로 남지 않는다.
  7. `EventSystem`이 없는 씬에서 휠 줌이 오류 없이 동작한다.
  8. 플레이어가 이동·점프·대시하는 동안 카메라가 부드럽게 따라온다. Step 1의 이동 동작(달리기·조용히 걷기·대시·점프)이 그대로 유지된다.
  9. `target`이 비어 있으면 오류 로그만 남고 예외가 나지 않는다.
  10. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 가상 마우스(`InputSystem.AddDevice<Mouse>()`와 `QueueStateEvent`)를 넣어 실제 Input System 경로로 확인한다. 회전·줌 입력을 코드로 직접 덮어쓰지 않는다.
  - 카메라 위치, 거리, yaw/pitch 값을 수치로 보고서에 붙인다.
  - **사람이 실제 마우스로 조작할 때의 감도·조작감은 확인할 수 없으면 미검증으로 적는다.** CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.

## SM 결정이 필요한 항목
- 없음. (줌 입력을 마우스 휠로 확정했다. 처음에는 좌클릭 드래그로 정했으나 사용자 요청으로 바뀌었다. 휠 입력 단위는 환경마다 다를 수 있어 `zoomSensitivity`는 실제 마우스로 확인해 조정한다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 에셋 없음. 카메라 스크립트와 씬 설정만 다룬다. 확인용 벽은 Unity 기본 Cube로 만들고 이름에 TEMP를 표시한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 1주차 Step 2(3인칭 카메라) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #31 본문과 최신 댓글
- Docs/Handoffs/week1-jaewoong-step2-camera.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Assets/_Project/Scripts/Player/Camera/ThirdPersonCamera.cs: 배틀그라운드식 3인칭 추적 카메라. target(Transform)+pivotOffset 중심으로 회전, 우클릭 누르는 동안 마우스 이동량으로 yaw/pitch 회전(위로 올리면 시선이 위로, 떼면 각도 유지), 마우스 휠로 줌(휠 위=줌인, 아래=줌아웃, 우클릭 회전 중에도 가능), min/max 거리·pitch 클램프, 회전 중 커서 잠금·숨김(해제·비활성화 시 복원), SphereCast 벽 충돌 보정(target 자신 콜라이더 무시, collisionMask), smoothTime 으로 추적·줌만 부드럽게, LateUpdate 갱신.
- 입력은 스크립트 내 InputAction 필드(새 Input System만, UnityEngine.Input 금지, 공용 inputactions 수정 금지). 포인터가 UI 위면 줌하지 않되 EventSystem 이 없어도 null 안전.
- 씬 인스턴스의 PlayerController.movementReference 에 카메라 Transform 연결(PlayerController·프리팹 수정 금지). 카메라를 돌린 뒤 W 가 카메라 방향으로 이동해야 한다.
- Sandbox_Player.unity: ThirdPersonCamera 설정 + 확인용 벽(TEMP). 02_HouseRaid.unity: 기존 Main Camera 에 붙이고 target 을 PlayerSpawn 아래 Player_TEMP 로 연결. 환경·조명·AudioListener 는 건드리지 않는다.

[범위 밖]
- 마을 세미탑뷰 카메라, 어깨 전환, 조준 시점, 카메라 흔들림, Cinemachine/패키지 추가, 줍기, 인벤토리, 탈출 지점, 애니메이션
- 다른 담당 폴더/씬 수정 금지, Core 읽기만, 문서 파일 커밋 금지, ProjectSettings / Packages 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~10 통과 (회전·거리 유지·각도 유지, pitch/거리 클램프, 줌 방향, 카메라 기준 이동, 벽 충돌 보정, 커서 잠금 복원, EventSystem 없는 씬, Step 1 이동 유지, target 비었을 때, 콘솔 깨끗)
- Unity MCP 로 가상 마우스 입력(AddDevice<Mouse> + QueueStateEvent)으로 실제 Input System 경로 검증, 수치를 보고서에 첨부. 실제 마우스 조작감을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #31 댓글에 올림. 미검증 항목 명시.
```