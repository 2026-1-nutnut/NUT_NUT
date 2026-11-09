# 작업 지시서 (Kiro → Codex) — 재웅 2주차 W2-1: 물건 밀기

## Issue 번호 / 목표
- Issue: #44
- 목표: 플레이어가 상자 같은 물건을 **걸어가서 밀 수 있게** 한다. 기획서의 "물건을 밀거나 배치해서 길을 만든다"에 해당하며, 밀어 둔 상자를 발판으로 쓰는 용도의 기반이다. 무거운 물건은 밀리지 않는다.
- 이 단계는 **밀기까지**다. 소음, 벽오르기, 무게에 따른 이동속도, 모델 적용은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Raid/`, `Assets/_Project/Scripts/Player/`
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**밀기 확인용 TEMP 상자 배치만**)
- 프리팹: `Assets/_Project/Prefabs/Characters/Player_TEMP.prefab`(컴포넌트 추가), `Assets/_Project/Prefabs/Items/`(신규 `Pushable_TEMP.prefab`)

## 관련 API / 선행 작업
- 선행 작업(의존): 재웅 Step 1(이동), Step 2(카메라) 병합 완료. Step 3(줍기, Issue #39)와는 독립이다.
- `PlayerController`는 `CharacterController` 기반이다. `CharacterController`는 물리 객체를 자동으로 밀지 못하므로 `OnControllerColliderHit`로 직접 처리한다. 이 메시지는 `CharacterController`가 붙은 같은 오브젝트(`Player_TEMP` 루트)의 컴포넌트가 받는다.
- Unity 6에서는 `Rigidbody.velocity`가 deprecated이므로 `linearVelocity`를 쓴다.
- 입력 규칙: 새 Input System만. 이 단계는 새 입력이 필요 없다(이동 입력이 곧 밀기다).
- 규칙: `AGENTS.md` 6장.

## 구현 범위

### 해야 할 것
- `Pushable` (`Scripts/Raid/`, `MonoBehaviour`, 전역 네임스페이스, `[RequireComponent(typeof(Rigidbody))]`): 밀 수 있는 오브젝트에 붙인다.
  - 인스펙터: `maxPushMass`(기본 20), `pushSpeed`(기본 2.5 m/s, 질량이 `referenceMass`일 때의 속도), `referenceMass`(기본 5).
  - 시작 시 회전을 고정해 상자가 쓰러지지 않고 미끄러지게 한다(`Rigidbody.constraints`의 X/Z 회전 고정, `freezeTipping` 체크, 기본 켜짐).
  - `event Action<float> OnPushed`(밀리는 속도 전달). 소음 시스템이 없으므로 값만 노출한다.
- `PlayerPusher` (`Scripts/Player/`, `MonoBehaviour`): `Player_TEMP` 루트에 붙인다. `PlayerController`는 수정하지 않는다.
  - `OnControllerColliderHit(ControllerColliderHit hit)`에서 `hit.collider.attachedRigidbody`에 `Pushable`이 있을 때만 처리한다. 없으면 무시한다.
  - 다음 경우는 밀지 않는다: 오브젝트가 키네마틱이거나, 질량이 `maxPushMass`보다 크거나, 접촉 방향이 아래쪽이다(`hit.moveDirection.y < -0.3f`, 플레이어가 위에서 밟는 경우).
  - 밀리는 방향은 `hit.moveDirection`의 **수평 성분**을 정규화한 값이다. 속도는 `pushSpeed * (referenceMass / mass)`를 `pushSpeed` 이하로 제한한 값으로 `linearVelocity`의 수평 성분에 설정한다(수직 성분은 건드리지 않는다).
  - 밀고 있지 않을 때는 아무 것도 하지 않아서 물리 마찰로 자연스럽게 멈춘다.
- 프리팹과 씬:
  - `Pushable_TEMP.prefab`(`Prefabs/Items/`): 루트에 `Rigidbody`(질량 5), `Pushable`, 박스 콜라이더. 자식에 `Visual_TEMP_Cube` 임시 비주얼. 로직이 메시에 직접 의존하지 않게 한다.
  - `Player_TEMP.prefab`: 루트에 `PlayerPusher` 추가. 기존 구성은 유지한다.
  - `Sandbox_Player.unity`: 가벼운 상자(질량 5), `maxPushMass`를 넘는 무거운 상자(질량 50), 벽 가까이 놓은 상자를 각각 배치한다.
  - `02_HouseRaid.unity`: `PlayerSpawn` 근처에 가벼운 상자 1~2개를 배치한다. 기존 환경, 조명, 카메라는 건드리지 않는다.

### 하지 말아야 할 것 (범위 밖)
- 소음 발생·청취, 적 반응, 경계 단계
- 벽오르기(다음 단계), 당기기·들기, 물건 배치 UI
- 무게에 따른 이동속도 변화, 밀 때 플레이어 감속
- 모델·애니메이션 적용
- `PlayerController`, `PlayerInputReader`, `ThirdPersonCamera`, `PlayerInteractor` 수정, `Scripts/Core/` 수정
- 공용 inputactions, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋
- 02의 환경 오브젝트와 조명 수정

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 가벼운 상자에 W로 걸어 들어가면 상자가 플레이어 이동 방향으로 밀린다. 이동 방향이 카메라 기준이므로 카메라를 돌린 뒤에도 보는 방향으로 밀린다.
  2. 질량이 `maxPushMass`보다 큰 상자는 밀리지 않는다.
  3. 플레이어가 상자 위에 올라서거나 위에서 밟을 때(아래쪽 접촉) 상자가 수평으로 끌려가지 않는다.
  4. 상자가 쓰러지지 않고 바닥을 미끄러진다(`freezeTipping` 켜짐). 끄면 물리대로 쓰러질 수 있다.
  5. 질량이 다른 두 상자(허용 범위 안)는 가벼운 쪽이 더 빠르게 밀린다.
  6. 벽에 붙은 상자는 벽 쪽으로 밀리지 않고 오류도 없다.
  7. `OnPushed`가 밀리는 동안 발생하고 밀지 않을 때는 발생하지 않는다.
  8. `Pushable`이 없는 물리 객체(예: 일반 Rigidbody)는 밀리지 않는다.
  9. Step 1 이동, Step 2 카메라, Step 3 줍기가 그대로 동작한다.
  10. 콘솔에 오류와 경고가 없다(`Rigidbody.velocity` deprecated 경고 포함).
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)를 넣어 실제 Input System 경로로 이동·밀기를 재현한다. 상자 위치와 속도를 직접 덮어쓰지 않는다.
  - 상자 이동 거리, 속도, 질량별 차이를 수치로 보고서에 붙인다.
  - 사람이 실제로 밀 때의 느낌(마찰, 끼임)은 확인할 수 없으면 미검증으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (수치는 초기 값이며 인스펙터에서 조정한다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Cube)로 만든다. 외형은 로직 오브젝트의 **자식**으로 분리하고 이름에 TEMP를 표시한다. 머티리얼은 인스펙터에서 교체 가능하게 둔다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 2주차 W2-1(물건 밀기) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #44 본문과 최신 댓글
- Docs/Handoffs/week2-jaewoong-w2-1-push.md
- Docs/Handoffs/week2-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Raid/Pushable.cs: [RequireComponent(Rigidbody)], maxPushMass(20) / pushSpeed(2.5) / referenceMass(5), freezeTipping(X/Z 회전 고정), event Action<float> OnPushed.
- Scripts/Player/PlayerPusher.cs: Player_TEMP 루트에 추가. OnControllerColliderHit 에서 Pushable 이 붙은 Rigidbody 만 처리. 키네마틱·질량 초과·아래쪽 접촉(hit.moveDirection.y < -0.3)은 무시. 방향은 hit.moveDirection 의 수평 성분, 속도는 min(pushSpeed, pushSpeed*referenceMass/mass)로 linearVelocity 수평 성분만 설정(Rigidbody.velocity 는 deprecated 이므로 쓰지 않는다).
- Prefabs/Items/Pushable_TEMP.prefab(Rigidbody 질량 5, Pushable, 박스 콜라이더, 자식 Visual_TEMP_Cube). Player_TEMP 에 PlayerPusher 추가.
- Sandbox_Player: 가벼운 상자(5), 무거운 상자(50), 벽 가까운 상자. 02_HouseRaid: PlayerSpawn 근처 가벼운 상자 1~2개. 환경·조명·카메라는 건드리지 않는다.

[범위 밖]
- 소음, 적 반응, 벽오르기, 당기기·들기, 밀 때 감속, 무게 이동속도, 모델·애니메이션
- PlayerController / PlayerInputReader / ThirdPersonCamera / PlayerInteractor / Scripts/Core 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~10 통과 (밀림 방향·카메라 기준, 질량 초과 불가, 위에서 밟을 때 무시, 쓰러지지 않음, 질량별 속도 차, 벽 앞 안정, OnPushed, Pushable 없는 객체 무시, Step 1·2·3 유지, 콘솔 깨끗)
- Unity MCP 로 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 실제 Input System 경로 검증, 수치를 보고서에 첨부. 실제 밀 때의 느낌을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #44 댓글에 올림. 미검증 항목 명시.
```