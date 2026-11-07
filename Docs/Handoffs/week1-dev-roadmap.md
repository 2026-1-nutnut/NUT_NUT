# 1주차 개발 로드맵 (재웅 / 병현 / 총명)

SM 공통 API(Issue #8)는 별도로 진행 중이다. 이 문서는 나머지 세 담당의 **단계 분할과 소유 범위**를 정한다.
지시서는 한 번에 주지 않고 **단계(Step)별로 하나씩** 발행한다. 이전 단계가 끝나고 교차 검증된 뒤 다음 단계 지시서를 만든다.

## 1주차 데모 목표
가정집(02_HouseRaid)에서 다람쥐 이동 → E 홀드로 줍기 → 가방/볼주머니에 담김 → 탈출 → 마을(03_Settlement) 상점에서 판매 → 도토리 증가 → GameManager가 Day 진행.

## 소유 범위 (이 밖은 수정 금지)

| 담당 | 폴더 | 씬 / 프리팹 |
| --- | --- | --- |
| 재웅 | `Assets/_Project/Scripts/Player/`, `Assets/_Project/Scripts/Raid/`, `Assets/_Project/Scripts/Core/StateMachine/`(신규, SM 합의), `Assets/_Project/Tests/EditMode/`(신규) | `02_HouseRaid.unity`, `Prefabs/Characters/`, `Prefabs/Items/`(Step 3부터) |
| 병현 | `Assets/_Project/Scripts/Settlement/`(신규), `Assets/_Project/Data/Shop/`(신규) | `03_Settlement.unity`, `Prefabs/Environment/` |
| 총명 | `Assets/_Project/Scripts/Inventory/`(신규), `Assets/_Project/Scripts/UI/Inventory/`(신규) | `Prefabs/UI/` (씬은 샌드박스만) |
| SM | `Assets/_Project/Scripts/Core/`(단, `Core/StateMachine/`은 재웅이 신규 추가), `Assets/_Project/Data/Items/`, `Assets/_Project/Resources/`, `Assets/_Project/Prefabs/Common/` | `00_Bootstrap.unity`(진입 씬) |

- 개인 확인용 씬은 `Assets/_Project/Scenes/Sandbox/Sandbox_<영역>.unity` 로 만든다. 통합 씬(`02`, `03`)에는 자기 소유 단계에서만 배치한다.
- `Assets/InputSystem_Actions.inputactions`, `ProjectSettings`, `Packages`는 공용이므로 수정하지 않는다.

## 단계표

### SM
| Step | 내용 | 선행 |
| --- | --- | --- |
| SM-1 | 공통 API: `ItemData`, `IInventory`, `GameManager` 뼈대 | 완료 (Issue #8, PR #12) |
| SM-2 | 인벤토리 접근점 `InventoryProvider` (Issue #22) | 완료 (PR #26) |
| SM-3 | 씬 로더와 상시 서비스 (Issue #23) | SM-2 병합 후 |

### 재웅
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 재사용 가능한 제네릭 StateMachine 코어(`Core/StateMachine/`) + 플레이어 이동 상태: 기본 이동(달리기)·조용히 걷기·대시·점프 (이후 NPC·개도 같은 코어 사용) | 없음 |
| 2 | 3인칭 카메라: 우클릭 회전(플레이어 중심), 마우스 휠 줌, 벽 충돌 보정 (Issue #31) | Step 1 (병합 완료) |
| 2b | 마을 세미탑뷰 카메라 (병현이 03 씬에 배치) | Step 2 |
| 3 | 물건 줍기: E 홀드, 무게/개방 시간에 따른 소요 시간, 인벤토리 `TryAdd` 호출 (Issue #39) | Step 1, 2 / 총명 Step 1 / SM-2 (모두 병합 완료) |
| 4 | 탈출 지점: `ExtractionPoint` 도달 시 `GameManager.AdvancePhase()` | Step 3 |

### 병현
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 마을 그레이박싱: 상점, 둥지, 집세 납부 지점 | 없음 |
| 2 | 상점 로직 틀 + 가격 랜덤(오름/내림/유지 3테이블, 일자별) | Step 1 (SM 공통 API는 병합 완료) |
| 3 | 판매·구매 로직과 간이 UI | Step 2 / 총명 Step 1 / SM-2 (Issue #22) |

### 총명
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 그리드 인벤토리 코어: `IInventory` 구현(가방 그리드, 볼주머니, 도토리, 이벤트) | SM 공통 API (병합 완료, PR #12) |
| 2 | 인벤토리 UI 기본 틀: 가방 그리드, 볼주머니 슬롯, 도토리 표시, 토글 | Step 1 |
| 3 | 슬롯 클릭 선택 + hover 세부 정보 | Step 2 |

## 씬 통합 방식: single 모드 + 상시 서비스 (확정)
- 지역 씬(`02_HouseRaid`, `03_Settlement`)은 한 번에 하나만 로드하고 single 모드로 교체한다. 동시에 로드할 일이 없어서 additive를 쓰지 않는다. 낮/밤 변형처럼 겹쳐야 할 때만 그 부분에 additive를 도입한다.
- 씬을 넘어 유지돼야 하는 `GameManager`, `SceneLoader`, 이후 `PlayerInventory`는 상시 서비스 프리팹(`Resources/Services`)에 두며 게임 시작 시 자동 생성된다. 어느 씬에서 Play해도 생성되므로 각자 씬에서 단독 테스트가 된다.
- 규칙 원문은 `AGENTS.md` 6장이다. 요약: 다른 씬이나 상시 서비스 오브젝트를 인스펙터로 참조하지 않는다. `SceneManager.LoadScene`을 직접 호출하지 않는다. 씬 전환은 `SceneLoader`가 `GameManager.OnSceneTransitionRequested`를 받아 처리한다.
- Step 1 세 개(이동, 마을 그레이박싱, 인벤토리 코어)는 씬 통합 방식과 무관하게 진행할 수 있다.

## 확정된 결정 (SM)
1. **인벤토리 접근점**: `Scripts/Core/`의 정적 클래스 `InventoryProvider`로 한다 (SM-2, Issue #22, 완료). 줍기(재웅 Step 3)와 상점(병현 Step 3)은 이것으로 인벤토리를 가져온다.
2. **카메라·조명·`AudioListener`·`EventSystem`**: 지역 씬이 각자 갖는다. 씬이 하나씩만 로드되므로 겹치지 않는다. `EventSystem`은 공용 프리팹(`Prefabs/Common/EventSystem`, `InputSystemUIInputModule`)을 쓴다.
3. **인벤토리 UI 캔버스**: 지역 씬마다 프리팹으로 둔다. `InventoryProvider.Current`와 `OnCurrentChanged`에 연결한다.
4. **`PlayerInventory`**: 상시 서비스 프리팹에 둔다. 총명 Step 1이 병합된 뒤 통합 단계에서 추가한다.
5. **씬 로더와 상시 서비스는 지금 구현한다** (SM-3, Issue #23).
6. `PlayerInventory`는 `Awake`에서 `InventoryProvider`에 자신을 등록한다(총명 Step 1에서 구현됨). 씬에 `PlayerInventory`가 있으면 줍기·판매 코드가 `InventoryProvider.Current`로 바로 접근한다. 실제 게임에서는 상시 서비스 프리팹에 넣는 SM 통합 작업이 남아 있다.

### 확인된 전제
- 카메라는 Cinemachine 없이 직접 스크립트로 만든다. `Packages/manifest.json`에 Cinemachine이 없고 패키지 변경은 SM 합의 사항이다.
- 마을 세미탑뷰 카메라는 재웅이 스크립트를 만들고 병현이 03 씬에 붙인다.
- 브랜치 매핑은 재웅 `dev/InGame`, 병현 `dev/Nest`, 총명 `dev/Inventory`이고, 씬 소유는 `02_HouseRaid` 재웅, `03_Settlement` 병현이다.
- 재웅의 조작 키(WASD 이동·기본 달리기, Left Shift 대시, Left Ctrl 조용히 걷기, Space 점프)와 이동 수치는 초기 값이며 인스펙터에서 조정한다.
- StateMachine 코어는 `Scripts/Core/StateMachine/`에 두고 SM 합의를 마쳤다. 새 폴더 추가에 한정되며, 이 코드의 공개 시그니처는 공통 API로 취급한다. 기존 Core 파일은 계속 SM 소유다.
## 공통 제약
- 입력은 **새 Input System만** 쓴다(`activeInputHandler: 1`). `UnityEngine.Input` 사용 금지.
- 네임스페이스는 SM의 Core API와 같이 쓰지 않는다(전역).
- 1차 구현은 Unity 기본 프리미티브로 만들고 임시 오브젝트에 `TEMP`를 붙인다. 외형은 로직 오브젝트의 자식으로 분리한다.
- 검증은 반드시 에디터 Play 또는 Unity MCP로 하고, CLI 컴파일만으로 동작 검증을 보고하지 않는다.
