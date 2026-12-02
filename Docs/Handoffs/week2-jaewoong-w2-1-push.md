# 작업 지시서 (Kiro → Codex) — 재웅 2주차 W2-1: 물건 밀기 (설계 변경 반영)

## Issue 번호 / 목표
- Issue: #44
- 목표: 플레이어가 상자 같은 물건을 **걸어가서 밀 수 있게** 한다. 기획서의 "물건을 밀거나 배치해서 길을 만든다"에 해당하며, 밀어 둔 상자를 발판으로 쓰는 용도의 기반이다.
- 이 단계는 **밀기까지**다. 소음, 벽오르기, 무게에 따른 이동속도, 모델 적용은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`
- **설계 변경 이력**: 처음 지시서는 동적 `Rigidbody`에 `linearVelocity`를 설정하는 방식(질량 제한, 위쪽 접촉 무시, 쓰러짐 방지)이었다. 담당자 플레이 확인에서 상자와 캐릭터가 떨리는 문제가 있어, 구현이 **키네마틱 `Rigidbody` + `BoxCast` + 별도 `PlayerPushState`** 방식으로 바뀌었고 SM이 이 설계를 채택했다(커밋 `d79fdbd`, `74b00dd`). 이 지시서는 새 설계를 기준으로 남은 일을 정한다.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Raid/`, `Assets/_Project/Scripts/Player/` (**이번 단계에 한해 `PlayerController.cs`와 `States/` 수정 허용**. 이미 반영된 `PlayerPushState` 추가와 상태 파일의 `States/` 폴더 이동을 포함한다.)
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**밀기 확인용 TEMP 상자 배치만**)
- 프리팹: `Assets/_Project/Prefabs/Characters/Player_TEMP.prefab`(컴포넌트 추가), `Assets/_Project/Prefabs/Items/`(신규 `Pushable_TEMP.prefab`)
- `ProjectSettings/TagManager.asset`: **레이어 이름 추가 한 건만 SM 승인 완료.** 다른 설정은 변경하지 않는다.

## 관련 API / 선행 작업
- 선행 작업(의존): 재웅 Step 1(이동), Step 2(카메라) 병합 완료. Step 3(줍기, Issue #39)와는 독립이다.
- `PlayerController`는 `CharacterController` 기반이다. `CharacterController`는 물리 객체를 자동으로 밀지 못하므로 `OnControllerColliderHit`로 접촉 정보를 기록한다. 이 메시지는 `CharacterController`가 붙은 같은 오브젝트(`Player_TEMP` 루트)의 컴포넌트가 받는다.
- 입력 규칙: 새 Input System만. 이 단계는 새 입력이 필요 없다(이동 입력이 곧 밀기다).
- 규칙: `AGENTS.md` 6장.

## 현재 구현 (이미 `dev/InGame`에 반영됨, 이 지시서가 인정하는 설계)
- `PlayerPusher`(`Scripts/Player/`): `OnControllerColliderHit`에서 `Pushable`이 붙은 오브젝트(`GetComponentInParent`)와 접촉면 법선을 기록한다. `Pushable`이 없으면 무시한다.
- `PlayerGroundedState`: 접촉 중이고 이동 입력이 **상자 안쪽 방향의 30도 이내**이면 `PlayerPushState`로 전환한다.
- `PlayerPushState`: 입력이 안쪽 30도 안에 있는 동안 상자와 플레이어가 **같은 허용 거리만큼** 이동한다. 지면을 벗어나거나 입력이 벗어나면 `Grounded`/`Airborne`으로 돌아가고, 나갈 때 속도 곡선을 초기화한다.
- `Pushable`(`Scripts/Raid/`): 키네마틱 `Rigidbody`를 `MovePosition`으로 움직인다. 속도는 `startSpeed`에서 `maxSpeed`까지 `timeToMaxSpeed` 동안 곡선으로 오르고(전체 시간의 70% 지점에서 최대 속도의 절반), 벽 같은 장애물은 `obstacleMask` 레이어에 대한 `BoxCast`로 검사해 앞에 `clearance`(기본 0.01 m)를 남기고 멈춘다. 곡선 계산은 `startSpeed`가 `maxSpeed`의 절반 이상이어도 깨지지 않게 보호되어 있다.
- 무게감은 질량이 아니라 **상자마다 `maxSpeed`, `startSpeed`, `timeToMaxSpeed` 값**으로 표현한다. 밀 수 없는 물건은 `Pushable`을 붙이지 않는 것으로 구분한다.

## 구현 범위 (남은 일)

### 해야 할 것
- `Pushable`에 이벤트 `event Action<float> OnPushed`를 추가한다. 상자가 실제로 이동한 프레임에 이동 속도(허용 거리 / `deltaTime`)를 전달하고, 이동하지 않은 프레임(벽 앞에서 허용 거리 0)에는 발생시키지 않는다. 소음 시스템이 없으므로 값만 노출한다.
- `Pushable_TEMP.prefab`(`Prefabs/Items/`): 루트에 키네마틱 `Rigidbody`(`Interpolate` 켜짐), `Pushable`, `BoxCollider`. 자식에 `Visual_TEMP_Cube` 임시 비주얼. 로직이 메시에 직접 의존하지 않게 한다. `Sandbox_Player`의 `TEMP_PushBox_*`와 같은 구성으로 맞춘다.
- `Player_TEMP.prefab`: 루트에 `PlayerPusher`를 추가한다. 기존 구성은 유지한다.
- 레이어: 장애물 마스크용 레이어 이름을 정리한다. 보고서에 로컬 `TagManager.asset`의 이름이 `ObstacelTest`로 적혀 있다(철자 확인). 의미가 드러나는 이름(예: `PushObstacle`)으로 확정하고, `Pushable_TEMP`의 `obstacleMask` 기본값과 Sandbox·02의 벽이 같은 레이어를 쓰게 한다. 레이어 번호와 이름은 보고서에 적는다.
- `Sandbox_Player.unity`: 현재 상자 배치를 유지하고, 벽 가까운 상자와 모서리 쪽 상자를 확인할 수 있게 둔다. 확인용 오브젝트 이름에 TEMP를 표시한다.
- `02_HouseRaid.unity`: `PlayerSpawn` 근처에 `Pushable_TEMP` 인스턴스를 1~2개 배치하고, 02의 벽·가구 중 상자를 막아야 하는 것에 위 레이어를 지정한다. 기존 환경, 조명, 카메라는 건드리지 않는다. 레이어 지정이 환경 수정에 해당하면 **수정하지 말고 보고서에 적는다**.
- `Tests/PushItem.mat`: 머티리얼이 `Tests/` 폴더에 있다. 테스트용이면 이름에 TEMP를 표시하고, 프리팹 비주얼이 쓰는 머티리얼은 `Art/` 아래 적절한 폴더로 옮길지 보고서에 제안만 한다(이동은 하지 않는다).

### 하지 말아야 할 것 (범위 밖)
- 소음 발생·청취, 적 반응, 경계 단계
- 벽오르기(다음 단계), 당기기·들기, 물건 배치 UI
- 질량 기반 제한·속도 차이 (새 설계에서 제외됨), 무게에 따른 이동속도 변화
- 모델·애니메이션 적용
- `ThirdPersonCamera`, `PlayerInteractor`, `PlayerInputReader` 수정, `Scripts/Core/` 수정
- 공용 inputactions 변경, `TagManager.asset`의 레이어 이름 추가 외 `ProjectSettings` 변경, `Packages` 변경, 문서 파일 커밋
- 02의 환경 오브젝트와 조명 수정

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 상자에 입력 방향 30도 이내로 걸어 들어가면 `PlayerPushState`로 전환되고 상자가 밀린다. 이동 방향이 카메라 기준이므로 카메라를 돌린 뒤에도 보는 방향으로 밀린다.
  2. 밀기 중 플레이어와 상자가 같은 허용 거리만큼 이동한다(떨림 없음, 사람이 확인).
  3. 입력을 놓거나 방향이 벗어나면 `Grounded`로 돌아가고 속도 곡선이 초기화된다. 다시 밀면 `startSpeed`부터 시작한다.
  4. 벽 앞에서는 상자가 `clearance`를 남기고 멈추고, 플레이어도 같은 거리만 이동한다. 모서리와 얇은 장애물에서도 뚫고 지나가지 않는다.
  5. `Pushable`이 없는 물리 객체는 밀리지 않는다.
  6. `OnPushed`가 상자가 실제로 이동한 프레임에만 발생하고 값이 이동 속도와 일치한다. 벽 앞에서는 발생하지 않는다.
  7. 상자마다 `maxSpeed`/`startSpeed`/`timeToMaxSpeed`를 다르게 하면 밀리는 속도 곡선이 달라진다.
  8. `startSpeed >= maxSpeed * 0.5`처럼 극단값을 넣어도 속도가 `NaN`이 되거나 멈추지 않는다.
  9. `Pushable_TEMP` 프리팹을 `Sandbox_Player`와 `02_HouseRaid`에 놓고 위 1~6이 같게 동작한다. `Player_TEMP` 프리팹에 `PlayerPusher`가 들어 있다.
  10. Step 1 이동(달리기·조용히 걷기·대시·점프), Step 2 카메라, Step 3 줍기가 그대로 동작한다. `PlayerPusher`가 없는 플레이어에서도 일반 이동이 동작한다.
  11. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)를 넣어 실제 Input System 경로로 이동·밀기를 재현한다. 상자 위치와 속도를 직접 덮어쓰지 않는다.
  - 상자 이동 거리, 속도, 벽 앞 정지 거리, `OnPushed` 값을 수치로 보고서에 붙인다.
  - 사람이 실제로 밀 때의 느낌(떨림, 끼임, 그림자 떨림)은 담당자 확인이 필요하다. 확인하지 못했다면 미검증으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** 로컬에만 있는 변경이나 이전 커밋 기준의 계측은 완료 보고로 인정하지 않는다.

## SM 결정이 필요한 항목
- 완료: 키네마틱 + `BoxCast` + `PlayerPushState` 설계 채택, `TagManager.asset` 레이어 이름 추가 승인, `PlayerController`·`States/` 수정 허용.
- 레이어 이름 확정 후 `Docs/`에 기록할 필요가 있으면 알려 달라.

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Cube)로 만든다. 외형은 로직 오브젝트의 **자식**으로 분리하고 이름에 TEMP를 표시한다. 머티리얼은 인스펙터에서 교체 가능하게 둔다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 2주차 W2-1(물건 밀기) 마무리 작업을 진행해줘. 설계는 이미 키네마틱 Rigidbody + BoxCast + PlayerPushState 로 채택되었다(커밋 d79fdbd, 74b00dd). 남은 일만 한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #44 본문과 최신 댓글(Kiro 검증 결과 포함)
- Docs/Handoffs/week2-jaewoong-w2-1-push.md
- Docs/Handoffs/week2-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Pushable 에 event Action<float> OnPushed 추가: 상자가 실제로 이동한 프레임에만(허용 거리 > 0) 이동 속도(허용 거리 / deltaTime)를 전달.
- Prefabs/Items/Pushable_TEMP.prefab: 키네마틱 Rigidbody(Interpolate), Pushable, BoxCollider, 자식 Visual_TEMP_Cube. Sandbox 의 TEMP_PushBox 와 같은 구성.
- Player_TEMP.prefab 루트에 PlayerPusher 추가.
- 장애물 레이어 이름 확정(ObstacelTest 철자 정리 → 의미 있는 이름, 예: PushObstacle). TagManager.asset 은 이 레이어 이름 추가 한 건만 허용(SM 승인 완료). Pushable_TEMP 의 obstacleMask 기본값과 Sandbox·02 의 벽이 같은 레이어를 쓰게 한다.
- 02_HouseRaid: PlayerSpawn 근처에 Pushable_TEMP 1~2개. 환경 수정이 필요한 레이어 지정은 하지 말고 보고서에 적는다.
- Tests/PushItem.mat 은 이동하지 말고 위치 제안만 보고.

[범위 밖]
- 소음, 적 반응, 벽오르기, 당기기·들기, 질량 기반 제한·속도 차이, 무게 이동속도, 모델·애니메이션
- ThirdPersonCamera / PlayerInteractor / PlayerInputReader / Scripts/Core 수정 금지, 문서 파일 커밋 금지
- TagManager.asset 의 레이어 이름 추가 외 ProjectSettings 변경 금지, Packages / 공용 inputactions 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (30도 이내 밀기·카메라 기준, 떨림 없음(사람 확인), 해제 시 초기화, 벽 앞 정지·모서리, Pushable 없는 객체 무시, OnPushed, 상자별 곡선 차이, 극단값 안전, 프리팹·02 동일 동작, Step 1·2·3 유지, 콘솔 깨끗)
- Unity MCP 로 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 실제 Input System 경로 검증, 수치를 보고서에 첨부. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 실제 밀 때의 느낌을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #44 댓글에 올림. 미검증 항목 명시.
```