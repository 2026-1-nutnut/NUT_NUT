# 작업 지시서 (Kiro → Codex) — 재웅 3주차 W3-2: 캐릭터 이동 안정화
## Issue 번호 / 목표
- Issue: #74
- 목표: 이동할 때 **화면에서 캐릭터가 떨리는 현상을 없애고**, 이동과 점프가 **밋밋하지 않게** 한다. 증상 두 가지: (1) 움직일 때 떨림 (2) 점프와 이동이 밋밋함(가속·감속이 없고 점프가 일정함).
- 방식: **원인을 먼저 계측으로 확인하고**, 확인된 원인만 고친다. 그다음 가감속과 점프 보정을 추가한다. 모든 값은 인스펙터에서 조정한다.
- 이 단계는 **이동 느낌**까지다. 애니메이션, 소음 값, 무게별 속도, 새 이동 기술은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
- **선행 조건: W3-1(숄더뷰 카메라, Issue #73)이 develop에 병합된 뒤에 시작한다.** 떨림은 카메라 추적과 함께 나타나므로 숄더뷰 카메라 기준으로 진단해야 한다. `ThirdPersonCamera`에 `shoulderOffset`이 없으면 **작업을 시작하지 말고 Issue에 보고한다.**
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Player/` (**이번 단계에 한해 `PlayerController.cs`, `PlayerInputReader.cs`, `MoveInput.cs`, `States/PlayerGroundedState.cs`, `States/PlayerAirborneState.cs`, `States/PlayerDashState.cs`, `Camera/ThirdPersonCamera.cs` 수정 허용**)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**플레이어·카메라 컴포넌트의 직렬화 값 변경만**)
- 프리팹: `Assets/_Project/Prefabs/Characters/Player_TEMP.prefab` (직렬화 값 변경만)
- **수정 금지**: `PlayerPushState`, `PlayerClimbState`와 그 보조 클래스(컴파일 오류 대응 외), `PlayerInteractor`, `Scripts/Core/`, `ProjectSettings`, `Packages`, 공용 inputactions.
## 관련 API / 선행 작업
- 선행 작업(의존): 재웅 Step 1~3, W2-1(밀기), W2-2(벽오르기), W3-1(숄더뷰) 병합
- 현재 구조(develop 기준):
  - `PlayerController`(`Update`에서 입력을 읽고 `Machine.Tick`): 이동 속도 5.5(조용히 걷기 3, 대시 10), `jumpHeight` 1, `gravity` -20, `turnSpeed` 720, `groundStickVelocity` -2. `Move`는 `CharacterController.Move`를 호출하고 이동 방향으로 회전한다.
  - `PlayerGroundedState`: `Owner.Move(Owner.MoveDirection * Owner.GroundedSpeed, deltaTime)`. **입력이 곧바로 목표 속도**이고 가속·감속이 없다.
  - `PlayerAirborneState`: `MoveWithGravity`. 공중에서도 입력이 곧바로 속도다. 점프 높이는 항상 같고, 상승·하강 중력이 같다.
  - `ThirdPersonCamera`(`LateUpdate`): 피벗을 `SmoothDamp`(0.05초)로 따라가고, 충돌 시 거리를 즉시 줄인다.
  - `IsGrounded`는 `character.isGrounded` 또는 `SphereCast`로 판정한다.
- 입력: `PlayerInputReader`가 W/A/S/D, Ctrl(조용히), Space(점프, **누른 프레임만 읽음**), Shift(대시)를 읽는다.
- 규칙: `AGENTS.md` 6장. 새 Input System만 쓴다.
## 구현 범위
### 해야 할 것
1. **떨림 진단 (먼저)**
   - 계측 코드(TEMP)를 만들어 일정 속도 직진 3초 동안 프레임마다 다음을 기록한다: 캐릭터 월드 위치의 프레임 간 이동량 ÷ `deltaTime`(속도), 카메라 기준 **캐릭터 화면 위치**(`WorldToScreenPoint`)의 프레임 간 변화, `IsGrounded` 값 변화 횟수, 카메라와 캐릭터의 상대 위치.
   - 후보 원인을 하나씩 검증한다: (a) 카메라 피벗 `SmoothDamp` 지연과 프레임 시간 변동, (b) `IsGrounded` 깜빡임과 `groundStickVelocity`의 지면 접촉 변동, (c) 회전 방향이 갑자기 바뀌는 `MoveDirection`(카메라 회전 중), (d) `Update`와 카메라 `LateUpdate`의 순서·시간 차이, (e) 카메라 충돌 거리의 즉시 보정.
   - 원인이 **수치로 확인된 것만** 고친다. 어떤 후보가 원인이었는지, 수정 전후 수치를 보고서에 적는다. 추측으로 여러 곳을 한꺼번에 바꾸지 않는다. 카메라 쪽 수정(`ThirdPersonCamera`)이 필요하면 `smoothTime`의 의미와 숄더뷰 값은 유지하고 추적 방식만 고친다.
2. **가감속 추가** (인스펙터 값, 시작값은 아래)
   - `groundAcceleration` 40 m/s², `groundDeceleration` 50 m/s², `airAcceleration` 15 m/s². 목표 속도는 기존 걷기·조용히 걷기 속도를 그대로 쓴다(최대 속도는 바뀌지 않는다).
   - 반대 방향 입력 시 즉시 뒤집지 않고 감속 후 가속한다. 입력이 없으면 감속으로 멈춘다.
   - 장비의 속도 배율(`ItemEquipment.SpeedMultiplier`)과 조용히 걷기 판정(`IsQuiet`)은 그대로 동작한다.
3. **점프 보정** (인스펙터 값, 시작값은 아래)
   - `jumpHeight` 1.2, `fallGravityMultiplier` 1.6(하강 중 중력 배율), `maxFallSpeed` 25.
   - **가변 점프 높이**: Space를 일찍 떼면 상승 속도를 `jumpCutMultiplier`(0.5)배로 줄인다. 이를 위해 `MoveInput`에 `JumpHeld`(누르고 있는 중)를 추가하고 `PlayerInputReader`가 채운다.
   - **코요테 타임** `coyoteTime` 0.1초: 지면을 막 벗어난 뒤에도 이 시간 안에는 점프할 수 있다(점프로 떠난 경우는 해당 없음).
   - **점프 버퍼** `jumpBufferTime` 0.12초: 착지 직전에 누른 Space를 착지 후 이 시간 안이면 점프로 처리한다.
4. 대시, 밀기, 벽오르기 상태와의 연결이 끊기지 않게 한다: 다른 상태에서 `Grounded`로 돌아올 때 수평 속도 초기값을 정한다(대시 종료 → 대시 끝 속도에서 감속, 밀기·오르기 종료 → 0에서 시작).
5. Sandbox 확인용 TEMP 계측 표시(HUD 텍스트 또는 로그)를 둘 수 있다. 이름에 TEMP를 표시하고, 최종 커밋에는 기본값으로 꺼 둔다.
### 하지 말아야 할 것 (범위 밖)
- 이동 최대 속도, 대시 속도·쿨다운, 조용히 걷기 속도 변경(값 조정은 SM 지시 후)
- 더블 점프, 벽 점프 추가, 슬라이드 등 새 이동 기술
- 애니메이션, 사운드, 소음 값, 무게에 따른 이동속도
- `PlayerPushState`, `PlayerClimbState`, `PlayerInteractor` 로직 수정
- 숄더뷰 카메라 값(W3-1)과 `smoothTime` 의미 변경
- `Scripts/Core/`, 공용 inputactions, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. 진단 결과가 보고서에 있다: 후보 (a)~(e) 각각의 수치와 실제 원인으로 확인된 항목, 수정 전후 비교.
  2. 일정 속도 직진 3초에서 **캐릭터의 화면 위치 떨림이 수정 전보다 줄었다**. 화면 위치의 프레임 간 2차 차분(가속도에 해당) 표준편차가 수정 전의 **절반 이하**이고, 정상 속도 구간에서 1 px 이내다(수치를 보고서에 붙인다. 달성하지 못하면 이유를 적고 미완료로 보고한다).
  3. 직진 중 속도(위치 변화 ÷ `deltaTime`)의 변동 계수가 수정 전보다 작거나 같다.
  4. 정지 상태에서 걷기 속도에 도달하는 데 `5.5 ÷ groundAcceleration`(약 0.14초)이 걸리고, 입력을 놓으면 약 0.11초 안에 멈춘다(허용 오차 ±1프레임).
  5. 점프: 최대 높이가 `jumpHeight`(1.2)와 일치하고, Space를 일찍 떼면 더 낮게 뛴다(높이 비율이 `jumpCutMultiplier`에 따라 줄어든다). 하강이 상승보다 빠르다(`fallGravityMultiplier`).
  6. 코요테 타임: 지면을 걸어서 벗어난 뒤 `coyoteTime` 안에 누른 Space는 점프가 되고, 그 시간이 지나면 점프가 되지 않는다. 점프로 떠난 직후에는 두 번째 점프가 되지 않는다.
  7. 점프 버퍼: 착지 `jumpBufferTime` 안쪽에서 누른 Space는 착지 직후 점프로 처리되고, 그보다 일찍 누른 Space는 무시된다.
  8. 조용히 걷기(Ctrl)의 속도와 `IsQuiet`, 대시(속도·지속·쿨다운), 밀기, 벽오르기, 줍기, W3-1 숄더뷰가 그대로 동작한다.
  9. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 `Sandbox_Player`를 재생하고, 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)로 실제 Input System 경로의 이동·점프를 재현한다. 플레이어 위치·속도를 직접 덮어쓰지 않는다. 프레임 시간은 **실제 `Time.deltaTime`** 로 측정한다(`Time.captureFramerate`로 고정한 결과만 보고하지 않는다. 쓴다면 별도로 표기한다).
  - 수정 전(develop)과 수정 후(최종 커밋) 수치를 같은 시나리오로 비교해 보고서에 붙인다.
  - 사람이 직접 달리고 점프하며 느끼는 조작감과 떨림의 체감은 담당자 확인이 필요하다. 확인하지 못했다면 **사람 확인 필요(미검증)** 으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** 로컬에만 있는 변경이나 이전 커밋 기준의 계측은 완료 보고로 인정하지 않는다.
## SM 결정이 필요한 항목
- 없음. 다음은 이 지시서가 정한 시작값이며 인스펙터에서 조정한다: 가속 40, 감속 50, 공중 가속 15, 점프 높이 1.2, 하강 중력 배율 1.6, 최대 낙하 속도 25, 점프 컷 0.5, 코요테 타임 0.1초, 점프 버퍼 0.12초.
- 이 단계에 한해 `PlayerController`, `PlayerInputReader`, `MoveInput`, `Grounded`·`Airborne`·`Dash` 상태, `ThirdPersonCamera` 수정을 허용한다.
## 에셋(모델·텍스처·머티리얼) 처리
- 에셋을 추가하지 않는다. 코드와 직렬화 값만 변경한다. 애니메이션은 이 단계에서 만들지 않는다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 재웅 3주차 W3-2(캐릭터 이동 안정화) 작업을 진행해줘. W3-1(숄더뷰 카메라, Issue #73)이 develop 에 병합된 뒤에 시작한다.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #74 본문과 최신 댓글
- Docs/Handoffs/week3-jaewoong-w3-2-movement-stability.md
- Docs/Handoffs/week3-dev-roadmap.md
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- 병합 후 ThirdPersonCamera 에 shoulderOffset 이 없으면 작업하지 말고 Issue 에 보고한다(W3-1 병합 대기).
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
1) 떨림 진단 먼저: TEMP 계측으로 직진 3초 동안 프레임별 속도(위치 변화/deltaTime), 캐릭터 화면 위치(WorldToScreenPoint) 변화, IsGrounded 변화 횟수, 카메라-캐릭터 상대 위치를 기록. 후보 (a) 카메라 피벗 SmoothDamp 지연 (b) IsGrounded 깜빡임·groundStickVelocity (c) 카메라 회전 중 MoveDirection 급변 (d) Update/LateUpdate 순서 (e) 카메라 충돌 거리 즉시 보정 을 각각 수치로 검증하고, 원인으로 확인된 것만 고친다(추측으로 여러 곳을 한꺼번에 바꾸지 않는다). 카메라를 고친다면 smoothTime 의미와 숄더뷰 값은 유지.
2) 가감속: groundAcceleration 40 / groundDeceleration 50 / airAcceleration 15 (인스펙터). 최대 속도는 기존 그대로. 반대 입력은 감속 후 가속. ItemEquipment.SpeedMultiplier 와 IsQuiet 유지.
3) 점프: jumpHeight 1.2, fallGravityMultiplier 1.6, maxFallSpeed 25, jumpCutMultiplier 0.5(Space 일찍 떼면 상승 속도 감소; MoveInput 에 JumpHeld 추가, PlayerInputReader 가 채움), coyoteTime 0.1, jumpBufferTime 0.12.
4) 대시·밀기·벽오르기에서 Grounded 로 돌아올 때 수평 속도 초기값 정리(대시 종료는 대시 끝 속도에서 감속, 밀기·오르기 종료는 0).
5) TEMP 계측 표시는 이름에 TEMP, 최종 커밋에서 기본 꺼짐.
- 수정 허용(이번 단계 한정): PlayerController, PlayerInputReader, MoveInput, States/PlayerGroundedState·PlayerAirborneState·PlayerDashState, Camera/ThirdPersonCamera. 씬은 Sandbox_Player, 02_HouseRaid 의 플레이어·카메라 직렬화 값만.
[범위 밖]
- 최대 속도·대시 값 변경, 더블 점프·벽 점프·슬라이드, 애니메이션·사운드·소음 값·무게별 속도
- PlayerPushState / PlayerClimbState / PlayerInteractor 수정, 숄더뷰 값·smoothTime 의미 변경, 문서 파일 커밋
- Scripts/Core / ProjectSettings / Packages / 공용 inputactions 변경 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (진단 보고, 화면 위치 떨림 2차 차분 표준편차가 수정 전의 절반 이하·1px 이내, 속도 변동 계수 감소, 가속 약 0.14초·감속 약 0.11초, 점프 높이 1.2·일찍 떼면 낮음·하강이 더 빠름, 코요테 타임, 점프 버퍼, 조용히 걷기·대시·밀기·벽오르기·줍기·숄더뷰 유지, 콘솔 깨끗)
- Unity MCP 로 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 실제 Input System 경로 검증, 수정 전(develop)과 수정 후(최종 커밋)를 같은 시나리오로 비교한 수치를 보고서에 첨부. 프레임 시간은 실제 deltaTime 으로 측정(captureFramerate 고정 결과는 별도 표기). 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 조작감·떨림 체감은 사람 확인 필요(미검증)로 명시. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #74 댓글에 올림. 미검증 항목 명시.
```