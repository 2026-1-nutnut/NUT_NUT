# 작업 지시서 (Kiro → Codex) — 재웅 1주차 Step 3: 물건 줍기

## Issue 번호 / 목표
- Issue: #39
- 목표: 월드에 놓인 아이템 가까이에서 **E를 길게 눌러** 줍는 기능을 만든다. 아이템이 무겁거나 열기 어려울수록 오래 눌러야 하고, 완료되면 `InventoryProvider.Current`로 가져온 인벤토리에 `TryAdd`로 담는다. 카메라(Step 2)와 이동(Step 1)은 그대로 유지한다.
- 이 단계는 **줍는 행동**까지다. 인벤토리 화면(UI)과 탈출 지점은 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/InGame
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영. Step 1, 2, 총명 Step 1, SM-2 병합 포함)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Raid/`, `Assets/_Project/Scripts/Player/`
- 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_Player.unity`, `Assets/_Project/Scenes/02_HouseRaid.unity` (**줍기 확인용 TEMP 아이템 배치와 아래 명시한 구성만**)
- 프리팹: `Assets/_Project/Prefabs/Characters/Player_TEMP.prefab`(줍기 컴포넌트 추가), `Assets/_Project/Prefabs/Items/`(신규 `WorldItem_TEMP.prefab`)

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용, 수정 금지):
  - `Scripts/Core/Inventory/InventoryProvider.cs`: `Current`, `HasInventory`, `OnCurrentChanged`
  - `Scripts/Core/Inventory/IInventory.cs`: `CanAdd`, `TryAdd`
  - `Scripts/Core/Items/ItemData.cs`: `weight`, `openTime`, `noiseOnPickup`, `displayName`
- 선행 작업(의존): Step 1(PR #30), Step 2(PR #33), 총명 Step 1(PR #38), SM-2(PR #26) 모두 병합 완료
- 참고: 총명의 `PlayerInventory`는 `Awake`에서 `InventoryProvider`에 **스스로 등록**한다. 따라서 씬에 `PlayerInventory`가 있으면 줍기가 바로 연결된다. 줍기 코드는 `PlayerInventory`나 `GridInventory`를 **직접 참조하지 않고** `InventoryProvider.Current`(`IInventory`)만 쓴다.
- 총명의 `InventorySceneItem_TEMP`(Sandbox 전용 임시 아이템)는 재사용하지도 수정하지도 않는다. 이 단계에서 만드는 `WorldItem`이 실제 줍기용이다.
- 규칙: `AGENTS.md` 6장. 다른 씬이나 상시 서비스 오브젝트를 인스펙터로 참조하지 않는다.
- 입력 규칙: `activeInputHandler: 1`(신규 Input System만). `UnityEngine.Input` 사용 금지.

## 구현 범위

### 해야 할 것
- `WorldItem` (`Scripts/Raid/`, `MonoBehaviour`, 전역 네임스페이스): 월드에 놓인 아이템 하나를 나타낸다.
  - `item`(`ItemData`, 인스펙터 필드), 콜라이더(트리거 허용), 읽기 전용 `Item`.
  - 줍기 완료 시 오브젝트를 제거한다(`Destroy`). 프로토타입에서는 리스폰하지 않는다.
- `PlayerInteractor` (`Scripts/Player/`, `MonoBehaviour`): `Player_TEMP` 루트에 붙인다. `PlayerController`와 입력 리더(`PlayerInputReader`)는 수정하지 않는다.
  - **대상 선택**: 매 프레임 `interactRadius`(기본 1.5 m) 안의 `WorldItem` 중 **가장 가까운 하나**를 대상으로 삼는다(`Physics.OverlapSphereNonAlloc`, 트리거 콜라이더 포함, `itemMask`로 레이어 제한, 플레이어 자신 제외). 할당을 만들지 않는다.
  - **입력**: 스크립트 안의 `InputAction` 필드로 선언한다. 기본 바인딩은 키보드 **E**(누르고 있는 동안). 공용 inputactions는 수정하지 않는다.
  - **줍기 진행**: 대상이 있고 E를 누르고 있는 동안 진행도가 0에서 1로 올라간다. 걸리는 시간은 아래 수식을 따른다.

    `duration = max(minPickupTime, item.openTime + item.weight * weightTimePerUnit)`

    | 항목 | 초기 값 |
    | --- | --- |
    | interactRadius | 1.5 m |
    | minPickupTime | 0.3 s |
    | weightTimePerUnit | 0.5 s (무게 1당) |

    수식과 수치는 조정을 전제로 한 **초기 값**이며 인스펙터 필드다.
  - **취소**: E를 떼거나, 대상이 범위를 벗어나거나, 가장 가까운 대상이 바뀌거나, 대상이 사라지면 진행도를 0으로 되돌리고 아이템은 그대로 둔다.
  - **완료**: 진행도가 1이 되면 `InventoryProvider.Current.TryAdd(item)`을 호출한다. 성공하면 `WorldItem`을 제거하고, 실패하면 아이템을 남기고 실패로 처리한다.
  - **가방이 가득 찬 경우**: 줍기를 **시작하기 전에** `CanAdd(item)`을 확인한다. 담을 수 없으면 진행도를 올리지 않고 실패로 알린다(시간을 다 쓴 뒤에 실패하지 않게 한다). 완료 시점의 `TryAdd`가 최종 판정이다.
  - **인벤토리 없음**: `InventoryProvider.HasInventory`가 false이면 예외 없이 경고 로그를 남기고 줍기를 시작하지 않는다. `OnCurrentChanged`로 나중에 등록되는 경우도 정상 동작해야 한다(`Current`를 매번 읽는다).
  - **완료 후 재시작**: 줍기가 끝난 뒤 E를 계속 누르고 있어도 다음 아이템이 **자동으로 줍히지 않는다.** E를 한 번 뗐다가 다시 눌러야 새 줍기가 시작된다.
  - 줍는 동안 이동과 카메라는 막지 않는다(이동 제한은 이후 필요하면 별도 단계).
- 공개 읽기 전용 상태와 이벤트(UI와 이후 소음 시스템이 쓸 수 있게 값만 노출한다. UI는 만들지 않는다):
  - `WorldItem Target`, `float Progress`(0~1), `bool IsPicking`
  - `event Action<WorldItem> OnTargetChanged`, `event Action<float> OnPickupProgress`, `event Action<ItemData> OnPickedUp`, `event Action<ItemData, string> OnPickupFailed`(사유 문자열)
  - `ItemData.noiseOnPickup`은 소음 시스템이 없으므로 사용하지 않는다. `OnPickedUp`으로 `ItemData`가 전달되므로 이후 연결할 수 있다.
- 확인용 임시 피드백: 대상 이름과 진행도를 `OnGUI`로 화면에 표시하는 TEMP 표시를 둔다(`showDebugPrompt` 인스펙터 체크, 기본 켜짐, 이름과 주석에 TEMP 표시). 실제 UI는 이후 단계에서 이벤트를 받아 만든다.
- 프리팹과 씬:
  - `WorldItem_TEMP.prefab`(`Prefabs/Items/`): 루트에 `WorldItem`과 콜라이더, 자식에 `Visual_TEMP_...` 임시 비주얼(프리미티브). 로직이 메시나 머티리얼에 직접 의존하지 않게 한다.
  - `Player_TEMP.prefab`: 루트에 `PlayerInteractor` 추가. 기존 구성은 유지한다.
  - `Sandbox_Player.unity`: `WorldItem_TEMP`를 3개 이상 배치한다. 서로 다른 `ItemData`(`Data/Items/TEMP_Test*` 에셋)를 쓰고, 두 개는 서로 가깝게 둬서 "가장 가까운 대상" 선택을 확인할 수 있게 한다. 줍기를 사람이 확인할 수 있게 **`PlayerInventory`가 씬에 있어야 한다**(이미 없으면 TEMP 오브젝트로 추가).
  - `02_HouseRaid.unity`: `PlayerSpawn` 근처에 `WorldItem_TEMP`를 2~3개 배치한다. 기존 환경, 조명, 카메라는 건드리지 않는다. **02에는 `PlayerInventory`를 추가하지 않는다**(통합 단계에서 상시 서비스에 추가). 따라서 02 단독 Play에서는 줍기 시도 시 "인벤토리 없음" 경고가 나는 것이 정상이다.
- 테스트용 `ItemData`는 기존 `Data/Items/TEMP_Test*.asset`을 쓰고 **수정하지 않는다**(SM 소유). 무게별 시간 차이를 확인하려면 검증 코드에서 `ScriptableObject.CreateInstance<ItemData>()`로 만든 임시 아이템을 쓴다(저장하지 않는다).

### 하지 말아야 할 것 (범위 밖)
- 인벤토리 화면(UI), 슬롯, hover, 드래그, 줍기 진행 바 UI (총명 Step 2·3 및 이후 단계)
- 탈출 지점(Step 4), 소음 시스템, 아이템 스폰·리스폰·루트 테이블, 컨테이너(서랍, 상자) 열기
- 볼주머니 직접 조작(인벤토리 쪽 기능이다. 줍기는 `TryAdd`만 호출한다)
- `PlayerInventory`, `GridInventory`, `InventorySceneItem_TEMP` 수정 (총명 소유), `Scripts/Core/` 수정
- `PlayerController`, `PlayerInputReader`, `ThirdPersonCamera` 수정
- 공용 inputactions, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋
- 02의 환경 오브젝트와 조명 수정, 02에 `PlayerInventory` 추가

## 완료 기준 / 검증 방법
- 완료 기준: 아래가 확인된다.
  1. 아이템에 `interactRadius` 안으로 다가가 E를 누르고 있으면 진행도가 0에서 1로 올라가고, 수식의 `duration`이 지난 뒤 `TryAdd`가 호출되어 인벤토리에 항목이 늘고 `WorldItem`이 사라진다. `OnPickedUp`이 발생한다.
  2. 진행 중에 E를 떼면 진행도가 0으로 돌아가고 아이템과 인벤토리는 그대로다.
  3. 진행 중에 범위를 벗어나거나 더 가까운 다른 아이템이 생기면 취소된다.
  4. 무거운 아이템이 가벼운 아이템보다 오래 걸리고, 측정한 시간이 수식의 `duration`과 일치한다(오차는 프레임 단위 이내).
  5. 두 아이템이 겹쳐 있으면 가장 가까운 것이 대상이 되고, 하나를 줍고 나면 다음 대상으로 바뀐다.
  6. 줍기 완료 후 E를 계속 누르고 있어도 다음 아이템이 자동으로 줍히지 않는다. 뗐다가 다시 누르면 시작된다.
  7. 가방이 가득 차 `CanAdd`가 false이면 진행도가 오르지 않고 `OnPickupFailed`가 발생하며 아이템은 남는다.
  8. `InventoryProvider.Current`가 null이면 예외 없이 경고 로그만 남고 줍기가 시작되지 않는다. 이후 인벤토리가 등록되면 정상 동작한다.
  9. Step 1 이동(달리기, 조용히 걷기, 대시, 점프)과 Step 2 카메라(우클릭 회전, 휠 줌, 카메라 기준 이동)가 그대로 동작한다.
  10. 줍기 코드가 `PlayerInventory`·`GridInventory`·다른 씬 오브젝트를 직접 참조하지 않고 `InventoryProvider`만 쓴다.
  11. 콘솔에 의도한 경고(8번) 외의 오류·경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 가상 키보드(`InputSystem.AddDevice<Keyboard>()`와 `QueueStateEvent`)를 넣어 실제 Input System 경로로 E 홀드를 재현한다. 줍기 상태나 진행도를 코드로 직접 덮어쓰지 않는다.
  - 소요 시간, 진행도, 인벤토리 항목 수를 수치로 보고서에 붙인다.
  - 사람이 실제 키보드로 줍는 느낌은 확인할 수 없으면 미검증으로 적는다. **CLI 컴파일 통과만으로 동작 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (줍는 시간 수식 `openTime + weight * weightTimePerUnit`과 수치는 초기 값이다. `ItemData.openTime`의 정확한 의미는 SM-1 지시서에 "무거울수록 길어짐 계산에 사용"이라고만 적혀 있어, 합산 방식은 이 지시서가 정한 것이다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Cube/Sphere 등)로 만든다. 실제 모델은 나중에 교체.
- 외형은 로직 오브젝트의 **자식**으로 분리하고 이름에 TEMP를 표시한다(예: `Visual_TEMP_Cube`). 머티리얼은 인스펙터에서 교체 가능하게 둔다.
- 줍기 애니메이션과 효과음은 이 단계에서 만들지 않는다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 재웅 1주차 Step 3(물건 줍기) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #39 본문과 최신 댓글
- Docs/Handoffs/week1-jaewoong-step3-pickup.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/InGame 에서 작업:
    git checkout dev/InGame
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Scripts/Raid/WorldItem.cs: ItemData 를 가진 월드 아이템(콜라이더), 줍기 완료 시 제거.
- Scripts/Player/PlayerInteractor.cs: Player_TEMP 루트에 추가. interactRadius(1.5m) 안의 가장 가까운 WorldItem 을 OverlapSphereNonAlloc 으로 대상 선택. E 키(스크립트 내 InputAction, 새 Input System만)를 누르고 있는 동안 진행도 0→1, duration = max(minPickupTime 0.3s, item.openTime + item.weight * weightTimePerUnit 0.5s). 완료 시 InventoryProvider.Current.TryAdd(item), 성공하면 WorldItem 제거.
- 취소: E 해제 / 범위 이탈 / 가까운 대상 변경 / 대상 소멸 → 진행도 0, 아이템 유지. 시작 전 CanAdd 확인(가득 차면 진행 안 하고 실패 이벤트). InventoryProvider 에 인벤토리가 없으면 예외 없이 경고 후 시작 안 함. 완료 후 E 를 계속 눌러도 자동 재시작 금지(뗐다 다시 눌러야 함).
- 공개: Target, Progress, IsPicking, 이벤트 OnTargetChanged / OnPickupProgress / OnPickedUp(ItemData) / OnPickupFailed(ItemData, string). TEMP OnGUI 디버그 표시(showDebugPrompt).
- Prefabs/Items/WorldItem_TEMP.prefab(자식에 Visual_TEMP 프리미티브), Player_TEMP 에 PlayerInteractor 추가. Sandbox_Player: WorldItem_TEMP 3개 이상(서로 다른 TEMP_Test ItemData, 두 개는 가깝게) + PlayerInventory. 02_HouseRaid: PlayerSpawn 근처 WorldItem_TEMP 2~3개(PlayerInventory 는 추가하지 않음).
- 줍기 코드는 PlayerInventory/GridInventory 를 직접 참조하지 말고 InventoryProvider.Current(IInventory)만 사용.

[범위 밖]
- 인벤토리 UI·진행 바 UI, 탈출 지점, 소음 시스템, 스폰/리스폰, 컨테이너, 볼주머니 직접 조작
- PlayerInventory/GridInventory/InventorySceneItem_TEMP(총명), Scripts/Core, PlayerController, PlayerInputReader, ThirdPersonCamera 수정 금지
- 기존 Data/Items/TEMP_Test*.asset 수정 금지, 02 환경·조명 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages / 공용 inputactions 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~11 통과 (E 홀드로 줍기 완료·제거, 중간 해제/이탈/대상 변경 시 취소, 무게별 시간이 수식과 일치, 가장 가까운 대상 선택, 자동 재시작 금지, 가방 가득 참, 인벤토리 없음, Step 1·2 유지, InventoryProvider 만 사용, 콘솔 깨끗)
- Unity MCP 로 가상 키보드(AddDevice<Keyboard> + QueueStateEvent)로 E 홀드를 재현해 실제 Input System 경로 검증, 수치를 보고서에 첨부. 실제 키보드 조작감을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/InGame 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #39 댓글에 올림. 미검증 항목 명시.
```