# 작업 지시서 (Kiro → Codex) — 재웅 3주차 W3-1: 카메라 숄더뷰 전환
## Issue 번호 / 목표
- Issue: #73
- 목표: 약탈 씬의 카메라를 **숄더뷰**(캐릭터 어깨 너머 시점)로 바꾼다. 캐릭터는 화면 가운데 약간 왼쪽에 보이고, 카메라는 캐릭터의 **오른쪽 어깨 뒤**에 있다.
- 이 단계는 **카메라 위치·거리·충돌**까지다. 조준선(크로스헤어), 좌우 어깨 전환, 카메라 흔들림, 이동 떨림 수정(W3-2)은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md`
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Player/Camera/ThirdPersonCamera.cs`
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**카메라 컴포넌트의 직렬화 값 변경만**. 환경·조명·오브젝트는 건드리지 않는다.)
- 프리팹: 없음
- **수정 금지**: `PlayerController`, `States/`, `PlayerInputReader`, `PlayerInteractor`, `Scripts/Core/`, `ProjectSettings`, `Packages`, 다른 담당의 씬(`03_Settlement` 등).
## 관련 API / 선행 작업
- 선행 작업(의존): 재웅 Step 2(카메라), W2-1(밀기), W2-2(벽오르기) 병합 완료(develop 반영됨)
- 현재 `ThirdPersonCamera`(develop 기준): `pivotOffset (0, 1.4, 0)`, `defaultDistance` 4.5(2~8), `initialPitch` 20(-15~70), 마우스 오른쪽 버튼을 누르는 동안 회전, 휠 줌(`zoomSensitivity` 0.5), `SphereCastAll` 충돌, `SmoothDamp` 0.05, `LateUpdate`에서 갱신.
- `PlayerController.MoveDirection`은 `movementReference`(카메라)의 수평 전방을 쓴다. 이 연결은 바꾸지 않는다.
- **주의**: 카메라 값은 두 씬에 **직렬화되어 있어** 스크립트 기본값만 바꿔서는 씬의 카메라가 바뀌지 않는다. 두 씬의 값도 함께 바꾼다.
- 규칙: `AGENTS.md` 6장.
## 구현 범위
### 해야 할 것
- `ThirdPersonCamera`에 숄더뷰 값을 추가한다(인스펙터 조정 가능, 기본값은 시작값):
  - `shoulderOffset`(float, 오른쪽이 +, 기본 **0.55** m): 카메라 **수평 오른쪽(yaw 기준, 피치 무시)** 으로 이동하는 양. 피치를 올려도 옆 오프셋이 기울지 않아야 한다.
  - `defaultDistance` 기본 **3.5**, `minDistance` **2.2**, `maxDistance` **6**, `initialPitch` 기본 **15**(12~18 범위), `pivotOffset`은 필요하면 높이를 조금 올려 어깨 높이에 맞춘다(시작값 `(0, 1.5, 0)`).
  - 거리가 가까워질수록 `shoulderOffset`을 줄여(예: `minDistance`에서 절반 이하) 캐릭터가 화면 밖으로 나가거나 카메라가 캐릭터 안으로 들어가지 않게 한다. 줄이는 방식(곡선)은 구현자가 정하고 보고서에 적는다.
- 위치 계산: 어깨 쪽으로 옮긴 피벗에서 회전 방향의 뒤쪽으로 `currentDistance`만큼 간다. **충돌 검사는 캐릭터 중심 피벗에서 최종 카메라 위치까지** 한다(옆 벽 쪽으로 카메라가 파고들지 않게). 충돌 반지름 `collisionRadius`(0.25)는 유지한다.
- 기존 동작은 유지한다: 마우스 오른쪽 버튼 드래그로 회전(커서 잠금·해제), 휠 줌(UI 위에서는 무시), 피치 제한, `SmoothDamp` 구조. `smoothTime`의 의미를 바꾸지 않는다(떨림 조정은 W3-2).
- 두 씬의 카메라 컴포넌트 값을 새 기본값으로 맞춘다(`Sandbox_Player`, `02_HouseRaid`). 다른 값(`rotationSensitivity`, `zoomSensitivity`)은 그대로 둔다.
### 하지 말아야 할 것 (범위 밖)
- 조준선(크로스헤어)·조준 확대, 좌우 어깨 전환, 카메라 흔들림·FOV 효과
- 이동·점프 떨림 수정과 `smoothTime` 조정(W3-2)
- 플레이어 이동 코드, 입력 코드, 상태 코드 수정
- 마을 카메라(`TownCamera`, 병현 담당) 수정
- 씬의 환경·조명 수정, 공용 inputactions, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋
## 완료 기준 / 검증 방법
- 완료 기준:
  1. 캐릭터가 정면을 볼 때 카메라가 캐릭터의 **오른쪽 어깨 뒤**에 있고, 캐릭터가 화면 가운데에서 **왼쪽**(뷰포트 x < 0.5)에 보인다. 오른쪽 오프셋은 카메라의 수평 오른쪽 방향이다(피치를 바꿔도 옆 오프셋 크기가 같다).
  2. 기본 상태에서 카메라와 캐릭터 피벗 사이 거리가 `defaultDistance`(3.5)와 같고, 휠 줌이 `minDistance`~`maxDistance` 안에서 동작한다.
  3. 마우스 오른쪽 버튼 드래그로 회전해도 캐릭터가 계속 같은 쪽(왼쪽)에 보이고, 회전 중 커서가 잠기고 놓으면 풀린다.
  4. 캐릭터 옆(오른쪽)에 벽이 있어도 카메라가 벽 안으로 들어가지 않는다(카메라 위치가 벽 콜라이더에서 `collisionRadius` 이상 떨어진다). 뒤쪽 벽에서도 동일하다.
  5. 가장 가까이 줌(`minDistance`)해도 카메라가 캐릭터 콜라이더 안으로 들어가지 않고 캐릭터가 화면 안에 있다.
  6. W/A/S/D 이동 방향이 카메라 기준 그대로다(W = 카메라가 보는 수평 전방). `PlayerController` 코드는 변경이 없다.
  7. 줍기(E), 밀기, 벽오르기, 대시, 점프가 숄더뷰에서도 정상 동작한다(기능이 깨지지 않는다).
  8. `Sandbox_Player`와 `02_HouseRaid` 두 씬 모두 새 값이 적용된다.
  9. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 두 씬을 재생하고, 가상 키보드·마우스(`InputSystem.AddDevice`와 `QueueStateEvent`)로 이동·회전·줌을 실제 입력 경로로 재현한다. 카메라 위치나 값을 직접 덮어쓰지 않는다.
  - `Camera.WorldToViewportPoint`로 캐릭터의 화면 위치, 카메라-피벗 거리, 옆 벽 상황의 카메라-벽 거리를 수치로 보고서에 붙인다.
  - 숄더뷰의 시각적 느낌(캐릭터가 화면에서 가려지는지, 시야가 시원한지)은 담당자 확인이 필요하다. 확인하지 못했다면 **사람 확인 필요(미검증)** 으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** 로컬에만 있는 변경이나 이전 커밋 기준의 계측은 완료 보고로 인정하지 않는다.
## SM 결정이 필요한 항목
- 없음. 다음은 이 지시서가 정한 시작값이며 인스펙터에서 조정한다: 옆 오프셋 0.55 m, 기본 거리 3.5 m(범위 2.2~6), 기본 피치 15도, 피벗 높이 1.5 m.
- 어깨 전환(좌우 바꾸기)은 이번 주에 하지 않기로 했다. 필요해지면 SM이 별도 지시한다.
## 에셋(모델·텍스처·머티리얼) 처리
- 에셋을 추가하지 않는다. 카메라 설정 값 변경만 한다.
## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 재웅 3주차 W3-1(카메라 숄더뷰 전환) 작업을 진행해줘.
[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #73 본문과 최신 댓글
- Docs/Handoffs/week3-jaewoong-w3-1-shoulder-camera.md
- Docs/Handoffs/week3-dev-roadmap.md
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.
[할 일]
- Scripts/Player/Camera/ThirdPersonCamera.cs 에 숄더뷰 추가: shoulderOffset(오른쪽 +, 기본 0.55, 카메라 yaw 기준 수평 오른쪽이라 피치를 바꿔도 옆 오프셋이 기울지 않게), defaultDistance 3.5 / minDistance 2.2 / maxDistance 6 / initialPitch 15 / pivotOffset 높이 1.5 (모두 인스펙터 조정 가능).
- 거리가 가까워질수록 shoulderOffset 을 줄여 캐릭터가 화면 밖으로 나가거나 카메라가 캐릭터 안으로 들어가지 않게 한다(곡선은 구현자가 정하고 보고서에 적는다).
- 충돌 검사는 캐릭터 중심 피벗에서 최종 카메라 위치까지(옆 벽에 파고들지 않게), collisionRadius 0.25 유지.
- 유지: 마우스 오른쪽 버튼 드래그 회전과 커서 잠금·해제, 휠 줌(UI 위 무시), 피치 제한, SmoothDamp 구조(smoothTime 의미 불변), PlayerController.MoveDirection 연결.
- Sandbox_Player 와 02_HouseRaid 씬은 카메라 컴포넌트의 직렬화 값만 새 기본값으로 맞춘다(스크립트 기본값만 바꾸면 씬 값이 안 바뀐다). 환경·조명·오브젝트는 건드리지 않는다.
[범위 밖]
- 조준선·조준 확대, 좌우 어깨 전환, 카메라 흔들림·FOV, 이동 떨림 수정과 smoothTime 조정(W3-2), TownCamera
- PlayerController / States / PlayerInputReader / PlayerInteractor / Scripts/Core 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (오른쪽 어깨 뒤·캐릭터 화면 왼쪽, 기본 거리 3.5와 줌 범위, 회전 중에도 같은 쪽·커서 처리, 옆·뒤 벽 충돌 시 벽 안으로 안 들어감, 최소 줌에서 캐릭터 안으로 안 들어감, W/A/S/D 방향 불변, 줍기·밀기·벽오르기·대시·점프 유지, 두 씬 모두 적용, 콘솔 깨끗)
- Unity MCP 로 가상 키보드·마우스(AddDevice + QueueStateEvent)로 실제 입력 경로 검증, WorldToViewportPoint·카메라-피벗 거리·카메라-벽 거리 수치를 보고서에 첨부. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 시각적 느낌을 확인하지 못했다면 사람 확인 필요(미검증)로 명시. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #73 댓글에 올림. 미검증 항목 명시.
```