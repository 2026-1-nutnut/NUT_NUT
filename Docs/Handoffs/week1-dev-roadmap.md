# 1주차 개발 로드맵 (재웅 / 병현 / 총명)

SM 공통 API(Issue #8)는 별도로 진행 중이다. 이 문서는 나머지 세 담당의 **단계 분할과 소유 범위**를 정한다.
지시서는 한 번에 주지 않고 **단계(Step)별로 하나씩** 발행한다. 이전 단계가 끝나고 교차 검증된 뒤 다음 단계 지시서를 만든다.

## 1주차 데모 목표
가정집(02_HouseRaid)에서 다람쥐 이동 → E 홀드로 줍기 → 가방/볼주머니에 담김 → 탈출 → 마을(03_Settlement) 상점에서 판매 → 도토리 증가 → GameManager가 Day 진행.

## 소유 범위 (이 밖은 수정 금지)

| 담당 | 폴더 | 씬 / 프리팹 |
| --- | --- | --- |
| 재웅 | `Assets/_Project/Scripts/Player/`, `Assets/_Project/Scripts/Raid/` | `02_HouseRaid.unity`, `Prefabs/Characters/` |
| 병현 | `Assets/_Project/Scripts/Settlement/`(신규), `Assets/_Project/Data/Shop/`(신규) | `03_Settlement.unity`, `Prefabs/Environment/` |
| 총명 | `Assets/_Project/Scripts/Inventory/`(신규), `Assets/_Project/Scripts/UI/Inventory/`(신규) | `Prefabs/UI/` (씬은 샌드박스만) |
| SM | `Assets/_Project/Scripts/Core/`, `Assets/_Project/Data/Items/` | 통합 씬, `00_Bootstrap.unity` |

- 개인 확인용 씬은 `Assets/_Project/Scenes/Sandbox/Sandbox_<영역>.unity` 로 만든다. 통합 씬(`02`, `03`)에는 자기 소유 단계에서만 배치한다.
- `Assets/InputSystem_Actions.inputactions`, `ProjectSettings`, `Packages`는 공용이므로 수정하지 않는다.

## 단계표

### 재웅
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 플레이어 이동: 걷기·달리기·대시·점프 | 없음 |
| 2 | 숄더뷰 카메라(드래그로 시야 확장) + 마을 세미탑뷰 카메라 | Step 1 / 카메라·조명 소유 규칙 결정 |
| 3 | 물건 줍기: E 홀드, 무게/개방 시간에 따른 소요 시간, 인벤토리 `TryAdd` 호출 | Step 1, 2 / 총명 Step 1 / 인벤토리 접근점 결정 |
| 4 | 탈출 지점: `ExtractionPoint` 도달 시 `GameManager.AdvancePhase()` | Step 3 |

### 병현
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 마을 그레이박싱: 상점, 둥지, 집세 납부 지점 | 없음 |
| 2 | 상점 로직 틀 + 가격 랜덤(오름/내림/유지 3테이블, 일자별) | Step 1 (SM 공통 API는 병합 완료) |
| 3 | 판매·구매 로직과 간이 UI | Step 2 / 총명 Step 1 / 인벤토리 접근점 결정 |

### 총명
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 그리드 인벤토리 코어: `IInventory` 구현(가방 그리드, 볼주머니, 도토리, 이벤트) | SM 공통 API (병합 완료, PR #12) |
| 2 | 인벤토리 UI 기본 틀: 가방 그리드, 볼주머니 슬롯, 도토리 표시, 토글 | Step 1 / UI 캔버스 위치 결정 |
| 3 | 슬롯 클릭 선택 + hover 세부 정보 | Step 2 |

## 씬 통합 방식: additive scene (확정)
- 상시 씬 `00_Bootstrap`이 공용 상태를 들고, `02_HouseRaid`와 `03_Settlement`를 additive로 로드·언로드한다. 공용 요소(플레이어, 인벤토리 UI)는 프리팹이다.
- 규칙 원문은 `AGENTS.md` 6장이다. 요약: 다른 씬 오브젝트를 인스펙터로 참조하지 않는다. `SceneManager.LoadScene`을 직접 호출하지 않는다. 씬 로드는 SM의 씬 로더가 `GameManager.OnSceneTransitionRequested`를 받아 처리한다.
- 이 결정으로 확정된 것: 씬 사이 인벤토리 유지는 `DontDestroyOnLoad` 없이 상시 씬에 두는 방식이다.
- Step 1 세 개(이동, 마을 그레이박싱, 인벤토리 코어)는 씬 통합 방식과 무관하게 진행할 수 있다.

## 결정이 필요한 항목 (SM)
1. **인벤토리 접근점.** 씬 간 참조가 안 되므로 줍기(재웅 Step 3)와 상점(병현 Step 3)이 런타임에 인벤토리를 찾을 경로가 필요하다. `Scripts/Core/`에 정적 접근점을 추가하는 안을 권한다. 공통 API 변경이라 SM이 정한다. 두 Step 3 지시서 발행 전까지 필요하다.
2. **카메라·조명·`AudioListener`·`EventSystem` 소유.** 02와 03이 각자 카메라·조명·`AudioListener`를 갖고 한 번에 하나만 로드하는 방식, `EventSystem`은 `00_Bootstrap`에만 두는 방식을 권한다. 재웅 Step 2 지시서 발행 전까지 필요하다.
3. **인벤토리 UI 캔버스 위치.** 상시 씬에 둘지, 별도 additive 씬으로 둘지 정한다. 총명 Step 2 지시서 발행 전까지 필요하다.
4. **씬 로더와 접근점의 구현 담당·시기.** `Scripts/Core/`는 SM 소유라 SM 작업으로 별도 지시서를 만든다. 02 또는 03을 단독으로 Play할 때 `00_Bootstrap`을 자동으로 로드하는 도우미도 여기에 포함한다. 그 전에는 Sandbox 씬에서 확인한다.

### 가정 (틀리면 알려주세요)
- 카메라는 Cinemachine 없이 직접 스크립트로 만든다. `Packages/manifest.json`에 Cinemachine이 없고 패키지 변경은 SM 합의 사항이다.
- 마을 세미탑뷰 카메라는 재웅이 스크립트를 만들고 병현이 03 씬에 붙인다. 담당이 정해지지 않았던 항목이다.
- 브랜치 매핑은 재웅 `dev/InGame`, 병현 `dev/Nest`, 총명 `dev/Inventory`이고, 씬 소유는 `02_HouseRaid` 재웅, `03_Settlement` 병현이다.

## 공통 제약
- 입력은 **새 Input System만** 쓴다(`activeInputHandler: 1`). `UnityEngine.Input` 사용 금지.
- 네임스페이스는 SM의 Core API와 같이 쓰지 않는다(전역).
- 1차 구현은 Unity 기본 프리미티브로 만들고 임시 오브젝트에 `TEMP`를 붙인다. 외형은 로직 오브젝트의 자식으로 분리한다.
- 검증은 반드시 에디터 Play 또는 Unity MCP로 하고, CLI 컴파일만으로 동작 검증을 보고하지 않는다.
