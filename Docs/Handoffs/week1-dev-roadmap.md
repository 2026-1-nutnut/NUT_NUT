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
| 2 | 숄더뷰 카메라(드래그로 시야 확장) + 마을 세미탑뷰 카메라 | Step 1 |
| 3 | 물건 줍기: E 홀드, 무게/개방 시간에 따른 소요 시간, 인벤토리 `TryAdd` 호출 | Step 1, 2 / 총명 Step 1 / 인벤토리 획득 방식 결정 |
| 4 | 탈출 지점: `ExtractionPoint` 도달 시 `GameManager.AdvancePhase()` | Step 3 |

### 병현
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 마을 그레이박싱: 상점, 둥지, 집세 납부 지점 | 없음 |
| 2 | 상점 로직 틀 + 가격 랜덤(오름/내림/유지 3테이블, 일자별) | Step 1 (SM 공통 API는 병합 완료) |
| 3 | 판매·구매 로직과 간이 UI | Step 2 / 총명 Step 1 / 인벤토리 획득 방식 결정 |

### 총명
| Step | 내용 | 선행 |
| --- | --- | --- |
| 1 | 그리드 인벤토리 코어: `IInventory` 구현(가방 그리드, 볼주머니, 도토리, 이벤트) | SM 공통 API (병합 완료, PR #12) |
| 2 | 인벤토리 UI 기본 틀: 가방 그리드, 볼주머니 슬롯, 도토리 표시, 토글 | Step 1 |
| 3 | 슬롯 클릭 선택 + hover 세부 정보 | Step 2 |

## 결정이 필요한 항목 (SM)
1. **인벤토리 인스턴스를 어떻게 얻고 씬 사이에서 유지하는가.** 현재 `IInventory`에는 구현체를 얻는 경로가 없다. 줍기(재웅 Step 3)와 상점(병현 Step 3)이 같은 인스턴스를 써야 하고, 02 → 03 씬 전환 후에도 유지돼야 한다. 공통 API 변경이라 SM이 정한다. Step 3 지시서 발행 전까지 필요하다.
2. **카메라는 Cinemachine 없이 직접 스크립트로 만든다.** `Packages/manifest.json`에 Cinemachine이 없고 패키지 변경은 SM 합의 사항이다. 직접 스크립트로 가는 전제로 Step 2를 쓴다.
3. **마을 세미탑뷰 카메라는 재웅이 스크립트를 만들고 병현이 03 씬에 붙인다.** 담당이 정해지지 않았던 항목이라 이렇게 가정했다.

## 공통 제약
- 입력은 **새 Input System만** 쓴다(`activeInputHandler: 1`). `UnityEngine.Input` 사용 금지.
- 네임스페이스는 SM의 Core API와 같이 쓰지 않는다(전역).
- 1차 구현은 Unity 기본 프리미티브로 만들고 임시 오브젝트에 `TEMP`를 붙인다. 외형은 로직 오브젝트의 자식으로 분리한다.
- 검증은 반드시 에디터 Play 또는 Unity MCP로 하고, CLI 컴파일만으로 동작 검증을 보고하지 않는다.
