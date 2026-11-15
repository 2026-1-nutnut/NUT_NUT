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
| 2b | (취소) 마을 카메라는 병현이 직접 만들기로 바꿨다. 병현 Step 3으로 이관 | - |
| 3 | 물건 줍기: E 홀드, 무게/개방 시간에 따른 소요 시간, 인벤토리 `TryAdd` 호출 (Issue #39) | Step 1, 2 / 총명 Step 1 / SM-2 (모두 병합 완료) |
| 4 | 탈출 지점: `ExtractionPoint` 도달 시 `GameManager.AdvancePhase()` | Step 3 |

### 병현
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 마을 그레이박싱: 상점, 둥지, 집세 납부 지점 | 없음 |
| 2 | 상점 가격 계산 틀: 매입 시세 3테이블(오름/내림/유지, 일자별), 구매가 일일 ±15% 변동, 장비 되팔기 60% (Issue #42) | Step 1 (병합 완료) |
| 3 | 마을 기반: TEMP 플레이어 캡슐, 쿼터뷰 카메라(인스펙터 조정), E 상호작용, 패널 열림 중 이동 잠금(`TownInputLock`) (Issue #53) | Step 1 (Step 2 이후 같은 브랜치에서) |
| 4 | 상점(독립 시스템): 두더지 대사, P·E로 열기, 매입/구입 카테고리, 판매·구매·재고, 간이 UI, 마을 I 키 인벤토리 (Issue #59) | Step 2, 3 / SM-2 |
| 5 | 먼저 5-0(상점 [판매] 문구, 구입 행 확대·좌클릭 구매, F1 디버그 패널), 이어서 둥지 취침(마을 안 둥지 내부, N 키, 확인 팝업·암전)과 이정표(약탈 구역 선택, M 키) (Issue #61. 둥지 범위는 2주차 W2-2와 SM 조정 필요) | Step 3, 4 |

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
1. **인벤토리 접근점**: `Scripts/Core/`의 정적 클래스 `InventoryProvider`로 한다 (SM-2, Issue #22, 완료). 줍기(재웅 Step 3)와 상점(병현 Step 4)은 이것으로 인벤토리를 가져온다.
2. **카메라·조명·`AudioListener`·`EventSystem`**: 지역 씬이 각자 갖는다. 씬이 하나씩만 로드되므로 겹치지 않는다. `EventSystem`은 공용 프리팹(`Prefabs/Common/EventSystem`, `InputSystemUIInputModule`)을 쓴다.
3. **인벤토리 UI 캔버스**: 지역 씬마다 프리팹으로 둔다. `InventoryProvider.Current`와 `OnCurrentChanged`에 연결한다.
4. **`PlayerInventory`**: 상시 서비스 프리팹에 둔다. 총명 Step 1이 병합된 뒤 통합 단계에서 추가한다.
5. **씬 로더와 상시 서비스는 지금 구현한다** (SM-3, Issue #23).
6. `PlayerInventory`는 `Awake`에서 `InventoryProvider`에 자신을 등록한다(총명 Step 1에서 구현됨). 씬에 `PlayerInventory`가 있으면 줍기·판매 코드가 `InventoryProvider.Current`로 바로 접근한다. 실제 게임에서는 상시 서비스 프리팹에 넣는 SM 통합 작업이 남아 있다.

### 확인된 전제
- 카메라는 Cinemachine 없이 직접 스크립트로 만든다. `Packages/manifest.json`에 Cinemachine이 없고 패키지 변경은 SM 합의 사항이다.
- 마을 카메라는 병현이 직접 만든다(병현 Step 3, 쿼터뷰, 세부 값은 인스펙터에서 조정). 재웅 Step 2b는 없어졌다.
- 브랜치 매핑은 재웅 `dev/InGame`, 병현 `dev/Nest`, 총명 `dev/Inventory`이고, 씬 소유는 `02_HouseRaid` 재웅, `03_Settlement` 병현이다.
- 재웅의 조작 키(WASD 이동·기본 달리기, Left Shift 대시, Left Ctrl 조용히 걷기, Space 점프)와 이동 수치는 초기 값이며 인스펙터에서 조정한다.
- StateMachine 코어는 `Scripts/Core/StateMachine/`에 두고 SM 합의를 마쳤다. 새 폴더 추가에 한정되며, 이 코드의 공개 시그니처는 공통 API로 취급한다. 기존 Core 파일은 계속 SM 소유다.
## 병현 마을·상점 설계 결정 (기획 확정)
- **독립 시스템:** 상점은 총명의 인벤토리 UI와 연결하지 않고 병현의 독립 시스템으로 만든다. UI는 간이로 만들고 로직과 표시를 분리해, 나중에 덮어쓰거나 지우고 총명의 UI와 연결할 수 있게 한다. 목표는 마을 활동이 돌아가는지 확인하는 것이다.
- **플레이어와 카메라:** 마을은 TEMP 캡슐이 돌아다니며 E 키로 상호작용한다. 카메라는 쿼터뷰이며 값은 인스펙터에서 조정한다(Step 3).
- **키:** I 인벤토리(약탈, 총명), P 상점(디버그 열기), N 둥지로 이동(디버그), M 약탈 구역 이정표(디버그), F1 디버그 패널(아이템·도토리 추가), E 상호작용. R은 총명 인벤토리의 아이템 회전에 이미 쓰이므로 겹치지 않게 N을 쓴다.
- **상점 구조:** 좌측 상단에 카테고리 두 개. [판매]는 전리품(골동품)을 파는 곳이고, [구입]은 안에 [약탈 아이템]과 [둥지 강화물품] 하위 탭을 둔다. 상점 하나에서 모두 처리한다.
- **판매(매입):** 가방과 볼주머니의 아이템을 하나씩 골라서 판다. 당일 시세는 고정이고 날짜가 바뀔 때만 변한다. 판 뒤에도 시세는 변하지 않는다.
- **장비 되팔기:** 카탈로그 원가의 60%. 당일 구매가가 아니라 원가 기준이다. 카탈로그에 없는 장비는 팔 수 없다.
- **구매:** 구입 목록의 물건에 마우스를 올리면 그 물건이 커지고, 좌클릭 한 번에 1개를 사며 바로 인벤토리에 들어온다([구매] 버튼은 없다). 가방이 가득 차면 "가방이 가득 찼습니다!"를 띄우고 도토리는 차감하지 않는다. 약탈 아이템은 재고 무제한이고, 둥지 강화물품은 하루 재고(기본 3, 카탈로그 `dailyStock`)이며 날짜가 바뀌면 되돌아온다.
- **구매가 변동:** 물품마다 매일 원가의 ±15% 안에서 랜덤이다. 전날 가격에 누적되지 않고 원가에서 다시 계산한다.
- **두더지 대사:** 상점 화면 왼쪽의 두더지(임시 상자)가 모든 안내를 말한다. 도토리 부족, 재고 소진, 판매 불가, 가방 가득, 판매 성공(물건 원가 300 이상, 500 이상은 별도 대사), 구매 성공 대사를 쓴다. 시스템 메시지는 가방이 가득 찼을 때의 "가방이 가득 찼습니다!"(가로 중앙, 화면 아래쪽 절반) 하나뿐이다. 대사는 `ShopDialogueSet` 데이터이고, 물건별 대사는 나중에 추가할 수 있도록 구조만 둔다.
- **상점 화면:** 판매 불가 아이템은 회색으로 표시하고 누르면 두더지가 거절한다. 같은 아이템은 묶어서 보여주되 묶지 않을 아이템은 아이템 기획 후 정한다. 마을에서도 I 키로 인벤토리(총명)를 열 수 있고, 이 패널은 이동을 잠그지 않는다.
- **건물 배치:** 땅을 위에서 본 기준(위=+Z, 오른쪽=+X)으로 둥지는 왼쪽 위, 상점은 오른쪽 위다.
- **Day 연동:** SM이 통합 단계에서 `GameManager`의 Day를 `SettlementShop.SetDay`로 전달한다. 병현이 SM에게 전달한다.
- **하루 마치기:** 둥지의 침대에서 취침 상호작용으로 한다. 둥지 내부는 마을(`03_Settlement`) 안의 **땅 바깥 별도 공간**에 만들고(걸어 들어갈 만큼 큰 실제 크기 건물은 만들지 않는다), 지붕이 있는 둥근 집이되 안에서는 지붕이 보이지 않는다. 침대와 창고는 서로 마주 본다(창고 기능은 이후). 디버그 N 키와 E 상호작용으로 마을과 둥지를 오가고, 취침은 E → 확인 팝업 → 암전 순서다. 취침은 이벤트(`OnSleepRequested`)만 노출하고 `GameManager` 연결은 SM이 한다. 취침 뒤에는 둥지에서 다시 시작한다. 2주차 W2-2(`01_Nest` 씬 상호작용)와 범위가 겹치므로 병현이 SM에게 확인한다.
- **약탈 구역 선택:** 마을의 이정표(표지판)에서 구역을 고른다. M 키 또는 E로 열고 [출발]을 누르면 선택 이벤트가 발생한다. 해금된 구역(가정집)만 난이도(쉬움/보통/어려움)와 수익(낮음/보통/높음)을 보여주고, 나머지는 "잠금"으로만 표시한다. 선택은 이벤트(`OnRaidZoneSelected`)만 노출하고 씬 전환 연결은 SM이 한다.

## 공통 제약
- 입력은 **새 Input System만** 쓴다(`activeInputHandler: 1`). `UnityEngine.Input` 사용 금지.
- 네임스페이스는 SM의 Core API와 같이 쓰지 않는다(전역).
- 1차 구현은 Unity 기본 프리미티브로 만들고 임시 오브젝트에 `TEMP`를 붙인다. 외형은 로직 오브젝트의 자식으로 분리한다.
- 검증은 반드시 에디터 Play 또는 Unity MCP로 하고, CLI 컴파일만으로 동작 검증을 보고하지 않는다.
