# 작업 지시서 (Kiro → Codex) — 재웅 3주차 W3-8: 사람 AI (현재 구현 정리 + 남은 범위)
## Issue 번호 / 목표
- Issue: #105
- 목표: 집에 사는 **사람 NPC(중년 남성)** 가 일상 활동, 시야, 소리 감지, 추격을 하고 그 결과 다람쥐를 잡는 것까지 `02_HouseRaid`에서 안정적으로 돌아가게 한다.
- 이 지시서는 두 부분이다. **(1) 현재 구현 정리**: `Sandbox_Player`에서 이미 만든 것. **(2) 남은 범위**: 이 Issue를 끝내려면 더 해야 하는 것.
- **이 구현은 아직 커밋 전이라 GitHub에 없다.** (1)은 재웅의 중간 보고와 작업 트리(`dev/InGame`)의 C# 소스를 읽고 정리한 것이다. 수치는 코드의 기본값이고, 동작은 **재웅 보고 기준, Kiro 미검증**이다. push 후 Kiro가 코드와 대조한다.
- 전체 단계표: `Docs/Handoffs/week3-dev-roadmap.md` (재웅 W3-6, W3-8, W3-9)
## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)
- **시작 조건 (커밋 정리)**: 작업 트리에 **W3-1·W3-2(카메라·이동)** 변경과 **W3-8** 변경이 섞여 있다(`ThirdPersonCamera`, `PlayerController`, `MoveInput`, `PlayerInputReader`, `PlayerInteractor`, `States/*`, `PlayerMovementProbe_TEMP` 등). **Issue별로 커밋을 나눠 push한다.** W3-1·W3-2는 #73·#74에, W3-8은 이 Issue에 연결한다. 한 커밋에 섞지 않는다.
- 새 파일은 `.meta`와 함께 커밋한다(GUID 보존). FBX·JPG 등은 Git LFS 대상이다.
## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Enemy/`(신규), `Assets/_Project/Scripts/Raid/Noise/`(신규), `Assets/_Project/Scripts/Raid/RaidDoor.cs`(신규, 아래 "확인 필요" 참조)
- 파일(Player, **이번 단계에 한해 허용**): `PlayerCaptureResponse.cs`, `States/PlayerCapturedState.cs`, `States/PlayerDoorHangState.cs`, 그리고 이들을 등록하는 `PlayerController.cs`
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`(이미 사용), `Assets/_Project/Scenes/02_HouseRaid.unity`(**AI용 오브젝트 추가만**. 기존 환경·조명·카메라의 구성은 바꾸지 않는다.)
- 에셋: `Assets/_Project/Art/Characters/NPC_MiddleAgedMan/`(모델, 애니메이터 컨트롤러), `Assets/_Project/Scenes/HouseRaid/`(작업 트리의 집 프리팹·데이터. 폴더 위치가 `Scenes/` 아래인 것이 맞는지 재웅이 확인한다.)
- **수정 금지**: `Scripts/Core/`, `ProjectSettings`, `Packages`, 공용 inputactions, `Assets/Settings/`, 다른 담당 폴더와 씬. `Assets/LowPolyInteriors/`는 아래 SM 합의 전에는 커밋하지 않는다.
## 관련 API / 선행 작업
- 선행 작업(의존):
  - 재웅 W3-6(소음 시스템 + 경계 4단계): **소음 쪽은 이 구현에 이미 들어 있다**(`NoiseBus`). 경계 4단계는 아직 없다. W3-6을 따로 발행할지 이 Issue에 합칠지는 **SM 확인 항목**이다.
  - 병현 W3-1(Issue #75, PR #104): `GameManager.EndRaid(RaidEndReason)`. 현재 `develop`의 `GameManager`에는 아직 없다. **W3-9에서 쓴다.** 이 Issue는 호출하지 않는다.
- 사용하는 기존 코드(수정 최소): `PlayerInteractor.OnPickedUp`, `ItemData.noiseOnPickup`, `ItemEquipment.OnMovementNoise`, `ClimbableSurface`(문), `StateMachine<T>`(`Scripts/Core/StateMachine/`)
- 규칙: `AGENTS.md` 6장. 입력은 새 Input System만. 다른 씬·서비스 오브젝트를 인스펙터로 참조하지 않는다(`HouseNavigation.Current`는 같은 씬 안에서만 쓰는 정적 접근점이다).## 현재 구현 정리 (Sandbox_Player 기준, 이미 있음)
기준: 작업 트리의 C# 소스(기본값)와 재웅의 중간 보고. 동작 검증은 재웅 보고 기준이다.
### 구성
| 위치 | 파일 | 역할 |
| --- | --- | --- |
| `Scripts/Enemy/` | `NpcBrain`(`.cs`, `.Combat.cs`, `.Hearing.cs`, partial) | NPC의 두뇌. `StateMachine<NpcBrain>`: Think, Move, Door, Arrive, Perform(일상), Investigate, Chase, Attack, Hold, Recover(위협 대응) |
| | `NpcNeeds`, `NpcTypes` | 욕구 6종(배고픔, 방광, 에너지, 재미, 위생, 집안일), 자세(서기·앉기·눕기), 문 정책 |
| | `ActivitySpot`, `RoomZone` | 방마다 하는 일(스마트 오브젝트)과 방 영역 |
| | `DoorPassage`, `HouseNavigation` | 문 통과 처리, 런타임 NavMesh와 문 링크 |
| | `NpcAnimatorBridge` | 상태를 애니메이터(`NPC_MiddleAgedMan.controller`)에 전달 |
| | `RaidDoorNpcAccess`(TEMP), `Editor/NpcSandboxSetup_TEMP` | 임시 어댑터, Sandbox 구성 도구 |
| `Scripts/Raid/Noise/` | `NoiseBus`, `PlayerNoiseEmitter` | 정적 소음 이벤트 채널, 다람쥐의 소음 연결 |
| `Scripts/Raid/` | `RaidDoor` | 문 열기(다람쥐가 손잡이에서 연다). NPC도 같은 `TryOpen`을 쓴다 |
| `Scripts/Player/` | `PlayerCaptureResponse`, `States/PlayerCapturedState`, `States/PlayerDoorHangState` | 잡혔을 때의 반응, 문에 매달리기 |
### 일상 활동 (순찰을 대체한 부분)
- 욕구 6종이 0~100(100이 충족)으로 시간에 따라 줄고(분당 3.5, 2.5, 2, 6, 2.5, 4), 활동이 회복시킨다. 방마다 `ActivitySpot`이 있고, NPC는 **욕구의 급함 × 방 선호 ÷ 이동 거리 + 약간의 무작위**로 스팟을 고른다(쿨다운, 최근 방 감점, 같은 방 감점, 층 이동 비용, 한 층에 오래 있으면 다른 층 점수 상승).
- 스팟 23개, 1·2층, 계단 이동(재웅 보고). 한 활동은 5~22초(배율 0.4)이고 같은 방에서 이어서 다른 활동을 할 수 있다.
- **문**: 방에 들어갈 때와 복도로 나갈 때 `DoorPolicy`(열어 둠 / 닫음 / 확률)를 방마다 따른다. 닫힌 문은 NPC가 손잡이에서 열고(`RaidDoor.TryOpen`), 닫을 때는 문이 스치는 범위에 사람이 있는지 검사한다.
- **길찾기**: `HouseNavigation`이 집 콜라이더로 **런타임에 NavMesh를 만든다**(AI Navigation 2.0.13, 사람 크기 에이전트 반지름 0.25 / 높이 1.75). `ProjectSettings`에 에이전트 타입을 추가하지 않기 위해서다. 문마다 NavMesh 링크를 놓고, 문이 열리고 닫힐 때 바뀐 부분만 갱신한다(전체 재빌드는 문당 약 50 ms 끊김, 부분 갱신은 몇 ms).
### 시야
- 거리 13 m, 각도 130°. 다람쥐가 조용히 걸으면 거리 ×0.65. 곁눈 쪽은 천천히 알아챈다(정면에서 바라보면 `noticeTime` 1.0초 기준, 가까울수록 약 3배 빠르고 가장자리일수록 느림).
- 시야 밖(특히 등 뒤)은 **1.2 m 안에서 움직이는 다람쥐만** 느낀다(천천히).
- 다람쥐를 잡았다 놓은 뒤 8초는 진정 상태라 바로 앞에서만 반응한다.
### 추격과 잡기
- 추격 속도 2.8 m/s, 잡기 시작 거리 2.0 m, 잡을 수 있는 높이 발 위 2.1 m(**공중에 뜬 다람쥐도 잡는다**), 다람쥐의 속도로 0.3초 앞을 노린다.
- 사이에 가구가 있으면 **돌아와서** 공격한다(가슴에서 닿는 길이 없으면 책상 밑처럼 낮은 위치에서 손을 뻗는 경로도 본다).
- 시야에서 놓치면 1.5초 뒤 마지막으로 본 곳을 3.5초 둘러본 다음(가까울 때만 걸어감) **하던 일로 돌아간다**(`ResumeDailyLife`).
- **잡힌 뒤**(`PlayerCaptureResponse`): 잡힘 → 기절 1.15초 → 던져짐(속도 2.6) → 회복 후 2.5초 면역. **압수·추방은 아직 없다.**
### 소리
- `NoiseBus.Emit(position, loudness, duration, source, kind)` 정적 이벤트. 보내는 쪽(`PlayerNoiseEmitter`): **줍기** = `ItemData.noiseOnPickup` × 1, **발소리** = `ItemEquipment.OnMovementNoise` 값 × 0.08.
- 듣는 쪽(`NpcBrain.Hearing`): 소리 하나하나를 따로 판정한다(쌓이지 않음). **들린 크기 = 소음 × (1 − 거리 / 14) × 벽 하나당 0.5**. 벽 판정은 직선(레이캐스트, 0.4 m 안의 겹친 벽은 하나, 최대 4개)과 **문을 돌아서 오는 경로**(닫힌 문은 벽처럼 감쇠) 중 더 큰 값을 쓴다. 자고 있으면(눕기+활동 중) ×0.4.
- **1.5 이상**이면 확인하러 걸어가고(속도 1.7), **6 이상**이면 뛰어간다(추격 속도). 소리 난 곳에서 약 0.6 m 어긋난 지점으로 가서 3초 둘러보고, 시야에 다람쥐가 있으면 추격, 없으면 하던 일로 돌아간다. 이미 반응 중에는 더 큰 소리만 방향을 바꾼다.
- 코드 기준 계산 예: 주크박스(25)를 5 m에서 줍기 = 25 × (1−5/14) ≈ 16.1 → 뛰어옴. 반지(6) 3 m = 4.7 → 걸어옴, 벽 1개를 사이에 두면 2.4 → 걸어옴. 도토리(1)는 0 m에서도 1.0 → **반응 없음**.
- **발소리**: 기본 신발은 1 × 0.08 = 0.08로, 바로 옆에서도 임계값 1.5에 한참 못 미친다. 지금은 발소리로 확인하러 오지 않는다(의도인지 아래에서 확인).
### 확인된 검증 기준 (재웅 보고 기준)
- 8배속 Play 56분 동안 NPC가 끼인 횟수 0
- 아이템 줍기 소음 → 확인하러 옴, 시야 → 추격 → 잡기
### 임시 코드 (정리 대상)
- `Editor/NpcSandboxSetup_TEMP`(Sandbox 전용 구성 도구, 이 도구가 만든 오브젝트는 씬에 남음), `RaidDoorNpcAccess`(`RaidDoor`의 비공개 필드를 **리플렉션**으로 읽고 고치는 어댑터), `NpcBrain`의 디버그 HUD(`showDebugHud`)·`logDecisions`·`StuckReports`, `PlayerNoiseEmitter`의 디버그 HUD(기본 켜짐)## 구현 범위 (남은 것)
### 해야 할 것
1. **커밋 정리와 push (먼저)**: 위 "시작 조건"대로 W3-1·W3-2와 W3-8 변경을 나눠 커밋·push한다. 아래 "커밋에 넣지 말 것"을 지킨다. 이 단계가 끝나야 Kiro가 코드를 읽고 위 "현재 구현 정리"를 대조할 수 있다.
2. **`02_HouseRaid`로 옮기기**: 지금은 `Sandbox_Player`에만 있다(`NpcSandboxSetup_TEMP`가 만든 구성). `02_HouseRaid`의 집에 `HouseNavigation`, `RoomZone`, `ActivitySpot`, `DoorPassage`, NPC를 배치한다. 02의 집 구조가 Sandbox와 다르면 방·스팟을 02 기준으로 새로 놓는다. 기존 환경·조명·카메라 구성은 바꾸지 않는다. 다람쥐 시작 위치(`PlayerSpawn`)와 NPC 시작 위치가 겹치거나 시작하자마자 들키는 일이 없게 한다.
3. **경계 4단계와의 연결 지점**: `NpcBrain`이 현재 경계 단계를 읽어 행동을 바꿀 수 있는 **연결 지점만** 만든다(예: 단계 값을 읽는 속성과 변경 이벤트). 단계를 계산하는 쪽은 W3-6이다. 기획서의 단계는 1 조용함(개만 깨어 있음) → 2 뒤척임(개 순찰) → 3 깨어남(불이 켜지고 집주인이 일어나 돌아다님) → 4 수색(손전등, 이 단계에서 잡히면 절반 압수)이다. **W3-6을 합치기로 SM이 정하면** 단계 계산(소음이 쌓여 단계가 오름)과 단계별 NPC 행동 변화까지 이 Issue에 포함한다.
4. **발각 연결 지점(W3-9용)**: 지금은 잡히면 기절 후 던져져 계속 플레이된다. W3-9가 이 순간에 압수와 `GameManager.EndRaid(RaidEndReason.Caught)`를 붙일 수 있도록, **다람쥐가 잡혔다는 이벤트**(누가, 언제, 어느 단계에서)를 하나 만든다. **`EndRaid` 호출과 압수는 이 Issue에서 하지 않는다**(W3-9). W3-9 전까지는 지금의 잡기·던지기 동작을 유지한다.
5. **임시 코드 정리**:
   - `RaidDoorNpcAccess`(리플렉션 어댑터)를 없앤다. `RaidDoor`가 직접 `IsOpen`, `Close()` 같은 공개 접근을 제공하게 하고 NPC가 그것을 쓴다(`RaidDoor`는 재웅 소유 `Scripts/Raid/`다). 리플렉션이 남지 않아야 한다.
   - `NpcSandboxSetup_TEMP`는 Sandbox 구성 도구이므로 Editor 전용으로 남기거나 지운다. 어느 쪽이든 02에 배치된 결과는 도구 없이 씬에 남아 있어야 한다.
   - 디버그 HUD(`NpcBrain.showDebugHud`, `PlayerNoiseEmitter`의 HUD)는 **기본 꺼짐**으로, `StuckReports`와 `logDecisions`는 개발용으로만 남기거나(이름에 TEMP) 지운다. 최종 커밋에서 콘솔과 화면에 디버그 출력이 기본으로 나오지 않는다.
6. **소리 값 확인**: 발소리가 지금은 임계값에 닿지 않는다(위 "소리"). 의도라면 그대로 두고, 아니면 어떤 값으로 바꿀지 **기획 확인**을 받아 `footstepScale`과 임계값을 조정한다. 바꾼 값은 보고서에 적는다. 값은 모두 인스펙터에 있다.
7. **검증과 보고**: 아래 완료 기준을 `02_HouseRaid`에서 확인하고 `result-template.md` 양식으로 이 Issue에 보고한다.
### 커밋에 넣지 말 것 (작업 트리에서 발견, 재웅이 확인)
- `Packages/manifest.json`, `Packages/packages-lock.json`: 로컬 `com.coplaydev.unity-mcp` 추가분이다. 커밋하지 않는다(`AGENTS.md`).
- `ProjectSettings/TagManager.asset`: 레이어 `ObstacelTest`(철자 포함)가 추가되었다. 이 단계에 필요하지 않으면 되돌린다. 필요하면 SM 합의 후에만 커밋한다.
- `Assets/Settings/Mobile_RPAsset.asset`: 공용 URP 에셋이 바뀌었다. 의도한 변경이 아니면 되돌린다.
- `Assets/LowPolyInteriors/`의 **데모 씬**(`Demo_*.unity` 3개)과 `M_LPI_Glass.mat` 변경: 의도가 아니면 되돌린다.
- `ProjectSettings/SceneTemplateSettings.json`, `ProjectSettings/Packages/com.unity.ai.assistant/Settings.json`, `Docs/Collaboration/Hackathon-*`, `.worktrees/`: 이 단계와 무관하다.
- `Assets/_Project/Art/Characters/Squirrel/`(다람쥐 모델): W3-8 범위가 아니다. 누구의 작업인지(윤주 #48 등) 확인하고, 이 Issue 커밋에는 넣지 않는다.
- `PlayerMovementProbe_TEMP`와 `ThirdPersonCamera`·이동 변경: #73·#74 커밋으로 분리한다.
### 하지 말아야 할 것 (범위 밖)
- 발각 시 가방 절반 압수와 추방, `EndRaid` 호출(W3-9). 개 AI(W3-7). 약탈 종료·마을 복귀(W3-10).
- 경계 단계의 화면·음악·조명 연출(불 켜기, 손전등 모델 등). 단계별 NPC 행동은 SM 결정에 따라서만.
- 실제 모델 교체, 애니메이션 추가 제작, 새 NPC 종류, 새 이동 기술
- `Scripts/Core/`, `ProjectSettings`, `Packages`, 공용 inputactions 변경, 다른 담당 폴더, 문서 파일 커밋## 완료 기준 / 검증 방법
- 완료 기준:
  1. **커밋이 Issue별로 나뉘어** `dev/InGame`에 push되어 있고(W3-1·W3-2와 W3-8 분리), 최신 `develop`을 병합해도 충돌이 없다. "커밋에 넣지 말 것" 목록의 파일이 포함되지 않았다(변경 파일 목록으로 확인).
  2. `02_HouseRaid`를 재생하면 NPC가 일상 활동을 한다: 스팟 선택, 이동, 문 열기·닫기, 계단 이동. NavMesh가 런타임에 만들어지고 `BuildReport`에 방·스팟·문 개수가 나온다(수치를 보고서에 붙인다).
  3. **8배속 재생 56분 동안 끼임 0**: `02_HouseRaid`에서 `StuckCount == 0`이고 `StuckReports`가 비어 있다. 방 방문 횟수와 활동 횟수도 함께 붙인다(Sandbox 결과도 있으면 같이).
  4. **소리**: 계산값과 실제 반응이 일치한다. 주크박스(25)를 5 m에서 줍으면 뛰어오고, 반지(6) 3 m는 걸어오고, 벽 1개를 사이에 두면 같은 소음이 절반으로 줄고, 닫힌 문 너머는 줄어들고, 도토리(1)는 반응이 없다. `HeardNoise`·`LastPerceived`와 반응(걷기/뛰기/무반응)을 표로 붙인다.
  5. **시야**: 정면 13 m 안에서 알아채고, 130° 밖과 등 뒤 1.2 m 밖에서는 알아채지 못한다. 조용히 걸으면 거리가 0.65배로 줄어든다. 알아챔 → 추격 → 잡기 → 던져짐 → 면역 2.5초와 진정 8초가 이어진다. 놓치면 수색 3.5초 뒤 하던 일로 돌아간다.
  6. 가구가 사이에 있을 때 돌아와서 잡고, 공중(높이 2.1 m 이내)의 다람쥐를 잡는다(각각 1회 이상 재현).
  7. 경계 단계 **연결 지점**이 있고 `NpcBrain`이 값을 읽는다. SM이 W3-6을 합치기로 했다면 단계 1~4가 소음에 따라 오르고 단계별 NPC 행동 변화가 확인된다.
  8. **잡혔다는 이벤트**가 한 번 발생하고, `EndRaid`·압수는 호출되지 않는다. 기존 잡기·던지기 동작은 그대로다.
  9. 임시 코드 정리: 리플렉션(`System.Reflection`)과 `RaidDoorNpcAccess`가 코드에 없다(검색 결과를 붙인다). 디버그 HUD가 기본 꺼짐이다.
  10. 기존 기능(줍기, 밀기, 벽오르기, 문 열기, 인벤토리, 이동·카메라)이 그대로 동작한다. 콘솔에 오류와 경고가 없다.
  11. **빌드 확인(미검증 허용)**: 런타임 NavMesh는 Read/Write가 켜진 메시가 필요하다. 플레이어 빌드에서도 NavMesh가 만들어지는지는 에디터로 확인할 수 없다. 확인하지 못했다면 **빌드 확인 필요(미검증)** 으로 적는다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 `02_HouseRaid`를 재생하고, 가상 키보드·마우스(`InputSystem.AddDevice`와 `QueueStateEvent`)로 다람쥐를 움직이고 줍기(E)를 눌러 실제 Input System 경로로 재현한다. NPC나 다람쥐의 위치·상태를 직접 덮어쓰지 않는다. 56분 시험은 `Time.timeScale = 8`로 돌려도 되지만 결과에 배속을 적는다.
  - 수치(들린 크기, 상태 전이, 카운터)는 `NpcBrain`의 공개 값과 로그로 확인해 보고서에 붙인다.
  - 사람이 보는 움직임의 자연스러움, 문 열고 닫는 연출, 애니메이션 전환, 추격의 긴장감은 담당자 확인이 필요하다. 확인하지 못했다면 **사람 확인 필요(미검증)** 으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**
  - **최종 코드를 push하고 그 커밋 기준으로 검증한 결과를 보고한다.** 로컬에만 있는 변경이나 이전 커밋 기준의 계측은 완료 보고로 인정하지 않는다.
## SM 결정이 필요한 항목
1. **순찰을 일상 활동으로 대체해도 되는가.** 로드맵 W3-8은 "순찰"인데 구현은 욕구 기반 일상 활동이다. 기획서의 경계 단계(1·2단계는 개만, 3단계에 집주인이 일어남)와 "처음부터 깨어서 활동하는 NPC"가 어떻게 이어지는지도 정해야 한다. 선택지: (가) 일상 활동으로 대체하고 단계와 무관하게 깨어 있음 (나) 3단계 전에는 침대에서 자고(이미 `asleepHearing` 0.4와 눕기 자세가 있다) 3단계에 일어나 일상 활동 시작
2. **W3-6(소음 + 경계 4단계)을 따로 발행할지, 이 Issue에 합칠지.** 소음 쪽은 이미 이 구현에 들어 있어 W3-6에는 경계 4단계만 남는다. 제안: 따로 발행(단계 계산과 개·불·음악 연출은 W3-6·W3-7의 일)하고 이 Issue는 연결 지점까지. 합치면 위 7번 기준이 늘어난다.
3. **(a) `Assets/LowPolyInteriors/` FBX 메타 2,331개를 Read/Write 켬으로 변경**: 빌드에서 런타임 NavMesh를 만들려면 필요하다(재웅 보고). 공용 에셋 변경이다. 작업 트리의 diff는 약 18만 줄인데, Read/Write(`isReadable`) 외에 Unity 버전 재직렬화(`serializedVersion` 22200 → 24200, `AssetOrigin` 추가)가 함께 들어 있다. 제안: 실제로 NavMesh에 쓰는 FBX만 Read/Write를 켜고, 재직렬화만 된 변경은 되돌리거나 별도 PR로 분리한다. 대안으로 NavMesh를 에디터에서 굽고 문 링크만 런타임에 놓는 방법도 있다(문이 열릴 때 부분 갱신이 불가능해지는 점을 감안). 폴더 메타 `Assets/LowPolyInteriors.meta`가 추적되지 않고 있어 GUID 보존 확인도 필요하다.
4. **(b) `Sandbox_Player`의 2층 문 2개(`Door_2F_8`, `Door_2F_9`) `openAngle`을 120°(방 안쪽으로 열림)로 변경.** 같은 문 프리팹을 `02_HouseRaid`에서도 쓰면 02 값도 맞춰야 한다.
5. **`NoiseBus`를 공통 API(`Scripts/Core/`)로 올릴지.** 지금은 `Scripts/Raid/Noise/`에 두었고 코드 주석에도 SM 합의 후 승격한다고 적혀 있다. 개 AI(W3-7), 경계 단계(W3-6), 영욱의 소리 연출이 같은 채널을 쓰게 될 가능성이 크다.
6. **`RaidDoor`(문 열기)**: 로드맵과 Issue에 없는 기능이 함께 들어와 있다(`ClimbableSurface`를 문에 쓰는 방식). 이 Issue에서 함께 보고해도 되는지, 별도 Issue로 분리할지 확인한다.
7. **발소리 값**: 현재 발소리는 임계값에 닿지 않는다(위 "소리"). 의도인지 기획 확인이 필요하다.
## 에셋(모델·텍스처·머티리얼) 처리
- NPC 모델(`NPC_MiddleAgedMan.fbx`)은 이미 실제 모델이다. 로직과 외형을 분리한 구조(`NpcBrain`은 애니메이터에 `NpcAnimatorBridge`로만 연결)를 유지해 모델·컨트롤러를 교체할 수 있게 한다.
- 모델의 출처와 라이선스, `LowPolyInteriors`(에셋 스토어 구매본 "DOLLHOUSE - Modular Low Poly Interiors")의 사용 범위를 이 Issue에 적는다. FBX·텍스처는 Git LFS 대상이다(`.gitattributes` 확인).
- 애니메이션을 새로 만들지 않는다. 필요한 클립이 없으면 보고서에 적는다.## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 재웅 3주차 W3-8(사람 AI: 현재 구현 정리 + 남은 범위) 작업을 진행해줘. 이미 Sandbox_Player 에서 구현이 많이 진행된 상태이므로 새로 쓰지 말고, 현재 구현을 읽고 남은 범위만 한다.
[먼저 읽을 것]
- AGENTS.md (특히 3장 보고 규칙, 5장 브랜치, 6장 씬 통합 규칙)
- GitHub Issue #105 본문과 최신 댓글
- Docs/Handoffs/week3-jaewoong-w3-8-human-ai.md (현재 구현 정리 + 남은 범위)
- Docs/Handoffs/week3-dev-roadmap.md (재웅 W3-6, W3-8, W3-9)
- Docs/Planning/game-design-v0.12.md 의 약탈 AI·소음·경계 단계 부분
- 작업 트리의 Assets/_Project/Scripts/Enemy/, Scripts/Raid/Noise/, Scripts/Raid/RaidDoor.cs, Scripts/Player/PlayerCaptureResponse.cs (현재 구현, 다시 쓰지 않는다)
[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- 작업 트리에 미커밋 변경이 많다. 먼저 git status 로 확인하고, W3-1·W3-2(카메라·이동: ThirdPersonCamera, PlayerController, MoveInput, PlayerInputReader, PlayerInteractor, States/*, PlayerMovementProbe_TEMP)와 W3-8(Enemy, Raid/Noise, RaidDoor, PlayerCaptureResponse 등) 변경을 Issue 별로 나눠 커밋한다(#73/#74 와 #105 를 한 커밋에 섞지 않는다). git add 는 파일을 하나씩 지정하고 새 파일은 .meta 와 함께 커밋한다.
- 커밋하지 않는다: Packages/manifest.json, Packages/packages-lock.json(로컬 unity-mcp), ProjectSettings/TagManager.asset(ObstacelTest 레이어, 필요하면 SM 합의 후), Assets/Settings/Mobile_RPAsset.asset(의도 아니면 되돌림), Assets/LowPolyInteriors/ 의 데모 씬·M_LPI_Glass.mat·FBX 메타 전체(SM 합의 전), ProjectSettings/SceneTemplateSettings.json, Docs/Collaboration/, .worktrees/, Art/Characters/Squirrel/(범위 밖, 누구 작업인지 확인).
[할 일 - 남은 범위]
1) 위 커밋 정리와 push (먼저).
2) 02_HouseRaid 이식: HouseNavigation, RoomZone, ActivitySpot, DoorPassage, NPC 를 02 의 집에 배치(02 구조가 Sandbox 와 다르면 방·스팟을 02 기준으로). 기존 환경·조명·카메라는 건드리지 않는다. 다람쥐 시작 위치와 NPC 시작 위치가 겹치거나 시작하자마자 들키지 않게 한다.
3) 경계 4단계 연결 지점만: NpcBrain 이 현재 경계 단계를 읽고 변경을 받는 속성·이벤트. 단계 계산은 W3-6. SM 이 W3-6 을 합치기로 하면 단계 계산(소음이 쌓여 1 조용함 -> 2 뒤척임 -> 3 깨어남 -> 4 수색)과 단계별 NPC 행동 변화까지 포함(Issue 댓글의 SM 결정을 확인).
4) 발각 연결 지점(W3-9용): 다람쥐가 잡혔다는 이벤트(누가, 언제, 어느 단계)를 하나 만든다. EndRaid(Caught) 호출과 압수는 하지 않는다(W3-9). 지금의 잡기·던지기 동작 유지.
5) 임시 코드 정리: RaidDoorNpcAccess(리플렉션 어댑터) 삭제 + RaidDoor 에 IsOpen/Close() 같은 공개 접근 추가해 NPC 가 사용(리플렉션 없음). NpcSandboxSetup_TEMP 는 Editor 전용 유지 또는 삭제(02 배치 결과는 씬에 남김). 디버그 HUD(NpcBrain.showDebugHud, PlayerNoiseEmitter HUD)는 기본 꺼짐, StuckReports/logDecisions 는 개발용으로만 남기거나 삭제.
6) 소리 값 확인: 발소리(1 x 0.08)가 임계값 1.5 에 못 미친다. 의도면 유지, 아니면 기획 확인을 받아 footstepScale/임계값 조정(값은 인스펙터, 바꾼 값은 보고서에).
[범위 밖]
- 발각 시 절반 압수·추방과 EndRaid 호출(W3-9), 개 AI(W3-7), 약탈 종료·마을 복귀(W3-10), 경계 단계 연출(불·손전등·음악), 새 모델·애니메이션 제작, 새 NPC 종류
- Scripts/Core, ProjectSettings, Packages, 공용 inputactions, 다른 담당 폴더·씬, 문서 파일 커밋 금지
[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (커밋 분리·충돌 없음·제외 파일 미포함, 02 에서 일상 활동·NavMesh·BuildReport 수치, 8배속 56분 끼임 0(StuckCount 0·StuckReports 비어 있음), 소음 표(주크박스 5m 뜀 / 반지 3m 걸음 / 벽 1개 절반 / 닫힌 문 감쇠 / 도토리 무반응), 시야 13m·130°·등 뒤 1.2m·조용히 걷기 0.65배·추격·잡기·던져짐·면역 2.5초·진정 8초·수색 후 복귀, 가구 사이 돌아와서 잡기와 공중 잡기, 경계 단계 연결 지점, 잡힘 이벤트(EndRaid·압수 호출 없음), 리플렉션·RaidDoorNpcAccess 없음·HUD 기본 꺼짐, 기존 기능 유지·콘솔 깨끗, 빌드 확인은 못 하면 미검증)
- Unity MCP 로 02_HouseRaid 재생, 가상 키보드·마우스(AddDevice + QueueStateEvent)로 실제 Input System 경로 검증, NPC·다람쥐 위치·상태를 직접 덮어쓰지 않는다. 8배속 시험은 배속을 보고서에 적는다. 수치는 NpcBrain 공개 값과 로그로 첨부. 반드시 push 한 최종 커밋 기준으로 검증하고 로컬 변경은 완료로 인정하지 않는다. 움직임·연출·애니메이션 체감은 사람 확인 필요(미검증), 플레이어 빌드의 런타임 NavMesh 는 빌드 확인 필요(미검증)로 명시. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋 / 보고]
- dev/InGame 커밋·push, develop 대상 PR 은 담당자가 직접 만들고 병합한다(AGENTS.md 5장).
- 완료 후 Docs/Handoffs/result-template.md 양식 보고서를 Issue #105 댓글에 올림(구현 내용·변경 파일 / 검증 방법·실제 결과 / 미검증·미완료 / 외부 연결 참조 / 커밋 hash·push 브랜치 / 남은 문제). 미검증 항목 명시. 문서 파일은 커밋하지 않는다.
```