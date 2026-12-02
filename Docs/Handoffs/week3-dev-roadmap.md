# 3주차 개발 로드맵
기획서 v0.12의 3주차 주제는 "약탈 AI·소음·경계 단계·압수"를 포함한 인게임 완성도다. 이번 3주차는 아래 범위로 정했다. 지시서는 1·2주차와 같이 **단계별로 하나씩** 발행하고, 앞 단계가 검증된 뒤에 다음 단계를 만든다. 이번 주는 양이 많아 **서로 독립인 첫 단계를 한꺼번에 발행**한다.
## 이번 3주차 범위 (SM 결정)
- **적대 AI는 한 묶음으로 이번 주에 한다**: 순찰, 소리 감지, 추격, 소음 시스템, 경계 4단계, 발각 시 절반 압수와 추방.
- 가방 종류별 칸 수, 그리드 UI 축소, 칸이 늘면 **아래로** 늘어나는 레이아웃을 만든다. 가방 **획득 경로(드랍·구매)는 이번 주 범위 밖**이고, `BagData`와 교체 API까지만 한다.
- **판매가 = 구매가의 60%는 상점에서 파는 물품에만** 적용한다. 약탈 전리품은 기존 시세표(`ScrapPriceTable` 3종)를 유지한다.
- 인벤토리 UI를 실제 플레이 가능한 수준으로 올린다. **버리기는 인벤토리에서 드래그로 바로 버린다.** 월드에 떨어뜨리는 쪽은 재웅, UI 쪽은 총명이다.
- 줍기 가능한 대상에 흰 테두리를 표시하고, 줍는 동안 게이지를 보여 준다. **현재 줍기는 E를 누르면 즉시 끝난다(`PlayerInteractor`).** 줍는 데 시간이 걸리게 하는 것은 재웅 W3-3이고(`ItemData.openTime`을 줍는 시간으로 쓴다. 아이템마다 이미 값이 다르다), 흰 테두리와 게이지 UI는 총명 W3-3이다.
- 카메라는 숄더뷰로 바꾸고, 캐릭터 이동을 안정화한다(떨림 제거, 점프와 이동이 밋밋한 느낌 개선).
- 하루 흐름을 `GameManager`로 통합하고 모든 씬을 연결한다.
- 영욱은 **효과음 파일만** 추가한다. 씬을 직접 만지면 충돌이 나므로 씬 연결은 각 담당자가 한다.
- 실제 에셋을 구매한 뒤에 데모 맵에 적용한다(구매 전에는 시작하지 않는다).
## 하루 흐름 (확정)
```
03_Settlement  MorningNest  (아침: 상점, 이정표)
   → 구역 선택  RaidSignpostController.OnRaidZoneSelected(zoneId)
   → 02_HouseRaid  NightRaid
   → 탈출 / 발각 / 기절  (GameManager.EndRaid(reason))
   → 03_Settlement  EveningSort  (정리, 판매)
   → 취침  NestSleepController.OnSleepRequested  (GameManager.RequestSleep())
   → Day + 1  → 03_Settlement  MorningNest
```
- 씬 전환은 `SceneLoader` 한 곳에서만 한다(`AGENTS.md` 6장). 직접 `SceneManager.LoadScene`을 부르지 않는다.
- 지속 서비스(`GameManager`, `SceneLoader`)는 `Resources/Services` 프리팹으로 유지한다. 씬 간 인스펙터 참조는 만들지 않는다.
- 인벤토리는 `InventoryProvider.Current`로 접근한다.
## 단계표
### 재웅 (`dev/InGame`)
| 단계 | 내용 | 선행 | Issue |
| --- | --- | --- | --- |
| W3-1 | 카메라 숄더뷰 전환 | 없음 | #73 |
| W3-2 | 캐릭터 이동 안정화 (떨림 진단·제거, 가감속, 점프 보정) | W3-1 병합 | #74 |
| W3-3 | 시간이 걸리는 줍기 (`ItemData.openTime`만큼 걸림, 진행도 이벤트) | W3-2 병합 | 미발행 |
| W3-4 | 월드 버리기 (앞에 놓기, 공간이 없으면 머리 위에서 떨어뜨리기) | 총명 W3-4 UI 이벤트 | 미발행 |
| W3-5 | 인게임 인벤토리 연결 (`02_HouseRaid`에 `PlayerInventory`, 인벤토리 UI, 줍기 연동) | 병현 W3-2, 총명 W3-5 | 미발행 |
| W3-6 | 소음 시스템 + 경계 4단계 | 없음 | 미발행 |
| W3-7 | 개 AI (순찰, 소리 감지, 추격) | W3-6 | 미발행 |
| W3-8 | 사람 AI (일상 활동, 시야와 소리 감지, 추격). **Sandbox_Player에서 구현 진행 중**, 지시서는 현재 구현 정리 + 남은 범위(`02_HouseRaid` 이식, 경계 단계·발각 연결 지점, 임시 코드 정리) | W3-6(소음은 구현에 포함, 경계 4단계 분리 여부 SM 확인) | #105 |
| W3-9 | 발각: 가방 절반 랜덤 압수 + 추방 (`EndRaid(Caught)`) | W3-7, 병현 W3-1 | 미발행 |
| W3-10 | 약탈 종료 후 마을 복귀 (탈출 지점 → `EndRaid(Extracted)`) | 병현 W3-1 | 미발행 |
| W3-11 | 데모 맵 에셋 적용 | 에셋 구매 완료 | 미발행 |
### 총명 (`dev/Inventory`)
| 단계 | 내용 | 선행 | Issue |
| --- | --- | --- | --- |
| W3-1 | `BagData` + 가방 교체 API + 시작 가방 축소 + UI 셀 축소 + 칸이 늘면 아래로 확장 | 없음 | #71 |
| W3-2 | 아이템 시세 확정 + 상점 물품 판매가 60% (데이터) | 없음 | #72 |
| W3-3 | 줍기 가능 흰 테두리 + 줍기 게이지 UI | UI는 바로 시작 가능, 실제 진행값 통합은 재웅 W3-3 병합 후 | 미발행 |
| W3-4 | 인벤토리에서 드래그로 버리기 (UI 이벤트) | W3-1 | 미발행 |
| W3-5 | 인벤토리 UI 플레이 가능 수준으로 개선 (윤주 아트 반영) | W3-1~4, 윤주 UI 아트 | 미발행 |
| W3-6 | 설정창 (Esc, 볼륨·화면·마우스 감도, 값 저장). BGM·효과음 볼륨과 감도의 실제 적용은 영욱·재웅이 연결 | 없음 | #103 |
### 병현 (`dev/Nest`)
| 단계 | 내용 | 선행 | Issue |
| --- | --- | --- | --- |
| W3-1 | `GameManager` 개편 (하루 흐름, `Instance`, `StartRaid`·`EndRaid`·`RequestSleep`) | 없음 | #75 |
| W3-2 | 마을을 하루 흐름에 연결 (취침·이정표 연결, `TownDayLoop_TEMP` 제거) | W3-1 | #112 (완료) |
| W3-3 | 마을 에셋 배치와 그래픽 작업 (`03_Settlement`). 다람쥐 적용, 큰나무집 배치, 밤 조명, 임시 점프·대시 | 윤주 마을 에셋 | #78 (완료) |
| W3-4 | 창고 뭉치기와 수량 숫자, 가방 8열 맞춤 | 총명 PR #97 | #119 (완료) |
| W3-5 | 전체 씬 연결 (가방 `Services` 이전, 약탈구역 이동, 디버그 약탈 완료) | 총명 #111 | #124 (완료) |
| W3-6 | 마을 구조물 1차 배치(청설모집, 보조집 2, 상점), 표지판 교체, Nest "들어가기"·Rent "대화" 상호작용 지점, "Nest/Rent" 글자 문제 원인 정리 | W3-5 | #128 (1차 커밋·push 완료, 병현 확인 중) |
| W3-7 | 에셋 위치 세부 조정, 다리·강·나무들·땅 추가 (병현이 다음 차시로 정함, 세부 범위는 시작 때 정한다) | W3-6 | 미발행 |

#### 병현 다음 차시 후보 (순서 미정, 목록만 기록. 위 W3-7에 넣은 것은 제외)
- 나머지 구조물 배치(집1·2, 굴집, 다람쥐집, 발코니, 나무발판 등. 프리팹은 `PF_Town_*`로 만들어 둠)
- "대화"(청설모집 앞 캡슐) 상호작용 내용 정하기 (병현 집 안쪽 구성 전에 정한다)
- 병현 집 안쪽 구성과 이웃집 구성 (원래보다 한 차시 더 뒤로 미룸)
- 이정표 위치 이동(병현이 직접), 다리 제작과 `BridgeSpawn` 이동(약탈 후 복귀 위치)
- 카메라 수정
- 문 높이 = 다람쥐 키 × 1.5 기준의 측정값 보고(W3-3 미보고 항목)
- 총명 `ShopCatalog_Main.asset`이 `Data/Shop`에 생기면 `03_Settlement`의 `ShopLogic` 카탈로그 교체
- W3-2에서 보류한 것: 단계별 상호작용 제한·안내, 해 지는 로딩 화면, 다람쥐 야행성 설정, `GameManager.startPhase` 기본값을 `MorningNest`로 변경(씬 통합 때)
- `TownPlayerTemp`를 재웅 `PlayerController`로 교체, 신규 `Animation/Town/` 폴더의 담당 정하기
- `ShopSceneSetup_TEMP`(에디터 임시 스크립트)의 `PlayerInventory_TEMP` 생성 코드 정리
- 정리 요청(타인 몫): `LowPolyInteriors` FBX Read/Write 켜기(올바른 위치는 `.meta`의 `animations:` 블록 안 4칸 들여쓰기 `isReadable`, 재웅), 총명 PR #97·#99 Kiro 교차 검증 댓글 없음, 총명 `dev/SceneIntegration`(`RaidExtraction` 등)과 재웅 W3-10(탈출 지점) 정리
### 윤주 (제작, 코드 아님)
| 작업 | 내용 | Issue |
| --- | --- | --- |
| 인벤토리 UI | 인벤토리 UI 아트(패널, 슬롯, 테두리, 게이지, 아이콘 정리) | #76 |
| 마을 에셋 | 마을 에셋 제작 | #77 |
### 영욱 (제작, 코드 아님)
| 작업 | 내용 | Issue |
| --- | --- | --- |
| 효과음 | 실제로 플레이하며 적재적소에 효과음 파일 추가 (파일만, 씬 연결은 각 담당자) | #79 |
## 단계 간 인터페이스
- **버리기 (총명 ↔ 재웅)**: 총명의 `BagGridUI`가 `OnDropRequested(InventoryPlacement)` 형태의 이벤트를 올리고, 재웅의 월드 버리기 코드가 이를 구독해 인벤토리에서 제거하고 `WorldItem`을 만든다. 이벤트 이름·시그니처는 총명 W3-4 지시서에서 확정한다. 총명은 월드 쪽 코드를 만들지 않는다.
- **`WorldItem` 런타임 생성 (재웅)**: 현재 `WorldItem`은 `[SerializeField] ItemData item`만 가진다. 월드 버리기(W3-4)에서 재웅이 런타임 초기화(`Initialize(ItemData)`)를 추가한다.
- **줍기 UI (총명 ← 재웅)**: 재웅 W3-3이 `PlayerInteractor`를 시간이 걸리는 줍기로 바꾸고 `OnPickupProgress(0~1)`를 발생시킨다. 총명 W3-3은 `PlayerInteractor.OnTargetChanged`, `OnPickupProgress`를 **구독만** 한다. `PlayerInteractor`는 총명이 수정하지 않는다.
- **약탈 종료 (재웅 → 병현)**: 재웅은 탈출·발각·기절 시 `GameManager.EndRaid(reason)`만 부른다. 씬 전환과 단계 전환은 `GameManager`가 한다.
- **취침과 이정표 (병현)**: `NestSleepController.OnSleepRequested`는 `GameManager.RequestSleep()`로, `RaidSignpostController.OnRaidZoneSelected(zoneId)`는 `GameManager.StartRaid(zoneId)`로 연결한다(병현 W3-2).
- **설정 값 (총명 → 영욱·재웅)**: 총명 W3-6의 `GameSettings`가 `BgmVolume`, `SfxVolume`, `MouseSensitivity`와 `OnChanged`를 제공한다. 영욱은 `SoundManager`(#47) 병합 후 BGM·효과음 볼륨에 곱하고(마스터는 `AudioListener.volume`으로 이미 적용되므로 곱하지 않는다), 재웅은 `ThirdPersonCamera`의 회전 감도에 `MouseSensitivity`를 곱한다. 설정창이 열려 있는지는 `SettingsController.IsOpen`으로 안다.
- **효과음 (영욱 → 담당자)**: 영욱은 `Assets/_Project/Audio/SFX/`에 파일만 넣는다. 담당자가 자기 씬·코드에서 `SoundManager.PlaySfx`로 연결한다.
## 소유 범위와 이번 주 한시 허가
| 담당 | 이번 주 폴더 | 비고 |
| --- | --- | --- |
| 재웅 | `Scripts/Player/`, `Scripts/Raid/`, `Prefabs/Characters/`, `Prefabs/Items/` | `Sandbox_Player`, `02_HouseRaid` 씬. W3-6 이후 `Scripts/Enemy/`(신규) |
| 총명 | `Scripts/Inventory/`, `Scripts/UI/Inventory/`, `Scripts/Settings/`·`Scripts/UI/Settings/`(W3-6, 신규), `Data/Items/`, `Data/Bags/`(신규), `Prefabs/UI/` | `Sandbox_Inventory`, `Sandbox_Items` 씬. `Data/Shop/`은 W3-2에서 **신규 에셋 추가만**(SM 합의 후, 아래 "확인 필요") |
| 병현 | `Scripts/Settlement/`, `Data/Shop/`, `Data/Nest/` | `03_Settlement` 씬 |
| 병현 (이번 주 한시) | `Scripts/Core/GameManager.cs`, `Scripts/Core/SceneLoader.cs`, `Scripts/Core/DayPhase.cs` | SM 허용(`DayPhase`는 `GameManager` 개편에 필요한 범위만). `Resources/Services.prefab`, `00_Bootstrap.unity`는 SM 합의 후(아래 "확인 필요" 참조) |
| 영욱 | `Assets/_Project/Audio/SFX/` | 파일만. 씬·프리팹·코드 수정 금지 |
| 윤주 | `Assets/_Project/Art/` | 인벤토리 UI 아트, 마을 에셋 |
## 확인 필요 (SM)
- 병현의 `GameManager.cs`, `SceneLoader.cs` 수정은 SM이 허용했다. `DayPhase.cs`(같은 `Scripts/Core/`)도 `GameManager` 개편에 필요하면 함께 수정한다. **`Resources/Services.prefab`과 `00_Bootstrap.unity` 수정은 아직 SM 확정 전**이다. 지시서에는 "SM 합의 후"로 적고, 합의 전에는 병현이 해당 파일을 건드리지 않고 Issue에 보고한다(`Services.prefab`에 직렬화된 `currentPhase: 1`은 코드에서 덮어쓰는 방식으로 우회할 수 있다).
- 총명 W3-6 설정창은 `Services.prefab`·씬을 수정하지 않고 `RuntimeInitializeOnLoadMethod`로 스스로 생성한다(`AGENTS.md` 6장의 "지속 서비스는 `Services` 프리팹"과 다른 방식). SM이 이견이 있으면 알려 준다.
- 총명 W3-2가 병현 폴더 `Data/Shop/`에 신규 에셋 `ShopCatalog_Main.asset`을 추가하는 것은 SM 합의 후 진행한다. 합의 전에는 만들지 않고 Issue에 보고한다. 이 카탈로그를 씬에 연결하는 것은 병현 W3-2다.
- 재웅 W3-8 사람 AI(#105): 순찰을 일상 활동으로 대체하는 것, W3-6 분리·합침, `Assets/LowPolyInteriors` FBX 메타 Read/Write 변경, `NoiseBus` 공통 API 승격 등은 `week3-jaewoong-w3-8-human-ai.md`의 "SM 결정이 필요한 항목"에 정리했다.
- 시작 가방 크기와 UI 셀 크기(4×3칸, 셀 약 75%)는 지시서 작성자의 제안이다. 총명이 플레이 느낌을 보고 확정한다.
- 상점 비-장비 품목의 판매가를 **항상 정확히 60%** 로 고정하려면 `SettlementShop.GetSellPrice` 분기 변경이 필요하다(병현 코드). 이번 주는 `baseValue`를 맞추는 데이터 방식으로 하고, 코드 변경은 SM 판단 후 병현 W3-2에 넣는다.
- 숄더뷰 값(옆 오프셋 0.5~0.6 m, 기본 거리 3.2~4 m, 피치 12~18도)은 시작값이다. 어깨 전환(좌우 바꾸기)은 하지 않는다.
## 공통 제약
- 입력은 새 Input System만 쓴다. `UnityEngine.Input` 사용 금지.
- 검증은 Unity MCP 또는 에디터 Play로 하고, **가상 키보드·마우스(`InputSystem.AddDevice`와 `QueueStateEvent`)로 실제 입력 경로를 재현**한다. 상태나 위치를 직접 덮어쓰지 않는다.
- **push한 최종 커밋 기준**으로 검증한 결과만 완료로 인정한다. 로컬에만 있는 변경은 인정하지 않는다.
- 사람이 직접 해 봐야 아는 항목(조작감, 시각)은 "Codex 보고 기준, Kiro 미검증"이 아니라 **"사람 확인 필요(미검증)"** 으로 적는다.
- 공통 API(`IInventory` 등)는 바꾸지 않는다. 필요하면 Issue에 보고하고 SM 합의를 받는다.
- 씬 통합 규칙은 `AGENTS.md` 6장을 따른다.
- PR은 담당자가 `develop` 대상으로 직접 만들고 병합한다(`AGENTS.md` 5장).