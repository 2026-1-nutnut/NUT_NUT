# 작업 지시서 (Kiro → Codex) — 병현 1주차 Step 3: 마을 기반 (TEMP 플레이어 캡슐, 쿼터뷰 카메라, 상호작용)

## Issue 번호 / 목표
- Issue: #53
- 목표: `03_Settlement`에서 **캡슐이 걸어 다니고, 쿼터뷰 카메라가 따라가고, 상호작용 지점 근처에서 E 키로 상호작용이 호출되는** 마을 기반을 만든다. 이후 단계(상점, 둥지, 이정표)가 이 위에서 동작하는지 확인하기 위한 임시 기반이다.
- 이 단계의 상호작용은 **로그와 화면 안내 문구**만 낸다. 상점·둥지·이정표 기능은 이후 단계에서 상호작용 이벤트에 연결한다.
- 재웅의 `PlayerController`, `ThirdPersonCamera`는 쓰지 않는다. 마을용 임시 구현이며, 나중에 교체하거나 삭제할 수 있게 만든다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: `dev/Nest`
- 기준 커밋(base): `origin/develop` @ `75ec302`
- 같은 브랜치에서 Step 2(Issue #42)를 먼저 끝낸 뒤 이어서 진행한다. Step 2와 이 단계 모두 `03_Settlement.unity`를 수정하므로 **동시에 작업하지 않는다.** 시작 전 최신 `origin/develop`을 반영한다.

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/Town/` (신규. `Scripts/Settlement/` 바로 아래의 상점 파일, `Nest/` 폴더와 섞지 않는다)
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가: `TownPlayer_TEMP`, `TownPromptHud_TEMP`
  - 기존 `Main Camera`에 `TownCamera` 컴포넌트 추가, 기존 `InteractPoint_Shop` / `InteractPoint_Nest` / `InteractPoint_Rent`에 `TownInteractable` 컴포넌트 추가
  - 위 외의 기존 오브젝트는 수정·삭제하지 않는다. Step 2에서 추가된 `ShopLogic`도 건드리지 않는다.
- 프리팹: `Assets/_Project/Prefabs/Environment/` (필요할 때만)

## 관련 API / 선행 작업
- 관련 공통 API: 없음. `Scripts/Core/`를 사용하지 않는다.
- 선행 작업(의존): 병현 Step 1 병합 완료(`InteractPoint_*`, `PlayerSpawn`, 건물 프리팹). Step 2는 코드 의존이 없지만 같은 씬 파일을 쓰므로 먼저 끝낸다.
- 규칙: `AGENTS.md` 6장. 씬 전환을 하지 않는다(`SceneManager.LoadScene` 호출 금지). 다른 씬이나 상시 서비스 오브젝트를 참조하지 않는다.

## 구현 범위

### 해야 할 것

#### 1. `TownCamera` — 쿼터뷰 따라가기 카메라 (`MonoBehaviour`, `Camera`가 있는 오브젝트에 부착)
- 인스펙터에서 조정 가능한 값(모두 `[Tooltip]`을 붙인다):
  - `Transform target` — 따라갈 대상(`TownPlayer_TEMP`)
  - `float yaw = 45` — 대상 주위의 수평 회전각(도)
  - `float pitch = 50` — 내려다보는 각도(도)
  - `float distance = 14` — 대상과의 거리
  - `Vector3 targetOffset = (0, 1, 0)` — 대상 기준 바라보는 지점 오프셋
  - `float followSmoothTime = 0.15` — 따라가는 부드러움(0이면 즉시)
  - `bool orthographic = false`, `float orthographicSize = 8`, `float fieldOfView = 35` — 투영 방식과 크기
- `LateUpdate`에서 위 값으로 위치와 회전을 계산해 적용한다. Play 중에 인스펙터 값을 바꾸면 **바로 반영**되어야 한다.
- 에디터에서 `target`을 지정한 채 값을 바꿀 때 씬 뷰에서 확인할 수 있게 `OnValidate`에서도 한 번 적용한다(Play 중이 아닐 때도 위치가 갱신되도록).
- 카메라가 `target`을 잃으면(null) 마지막 위치를 유지하고 오류를 내지 않는다.
- `AudioListener`는 씬에 하나만 있어야 한다. 새 카메라를 만들지 않고 기존 `Main Camera`를 쓴다.

#### 2. `TownPlayerTemp` — 캡슐 이동 (`MonoBehaviour`, `CharacterController` 필요)
- `TownPlayer_TEMP`: Unity 기본 Capsule 오브젝트에 `CharacterController`, `TownPlayerTemp`, `TownInteractor`를 붙인다. `PlayerSpawn` 위치에서 시작한다. 이름에 TEMP를 표시한다.
- 입력은 새 Input System만 쓴다. `UnityEngine.Input`은 금지다. `Assets/InputSystem_Actions.inputactions`는 수정하지 않는다. `Keyboard.current`로 WASD를 읽거나, 코드에서 `InputAction`을 직접 만든다.
- 이동 방향은 **카메라의 수평 방향(`yaw`) 기준**이다. 화면 위쪽이 W다. 카메라 참조는 인스펙터 필드(`Transform cameraTransform`)로 받는다.
- 인스펙터 값: `moveSpeed = 5`, `rotateSpeed = 720`(이동 방향으로 부드럽게 회전), `gravity = -20`.
- 점프, 대시, 조용히 걷기는 만들지 않는다.
- `TownInputLock`이 잠겨 있으면 수평 이동 입력을 무시한다. 중력은 계속 적용한다.
- 땅과 건물을 통과하지 않는다. 건물(`Shop_TEMP`, `Nest_TEMP`)에 콜라이더가 없으면 **보고서에 적고** 프리팹에 `BoxCollider`를 추가한다(`Prefabs/Environment/`는 병현 소유).

#### 3. 상호작용 — `TownInteractable`, `TownInteractor`
- **`TownInteractable`** (`InteractPoint_*` 오브젝트에 부착):
  - 인스펙터: `string label`(기본값: Shop / Nest / Rent), `float interactRadius`(기본값: 같은 오브젝트의 `SphereCollider.radius`, 없으면 1.5)
  - `event Action<TownInteractable> OnInteracted`와 인스펙터에서 연결 가능한 `UnityEvent onInteract`
  - `void Interact()` — 두 이벤트를 모두 발생시키고 `Debug.Log("[Town] Interact: {label}")`를 남긴다.
  - 활성화 시 정적 목록에 스스로 등록하고, 비활성화 시 해제한다(`OnEnable`/`OnDisable`).
- **`TownInteractor`** (`TownPlayer_TEMP`에 부착):
  - 매 프레임 정적 목록에서 **XZ 평면 거리가 `interactRadius` 안인 가장 가까운 `TownInteractable`**을 고른다(물리 트리거 이벤트에 의존하지 않는다).
  - `Keyboard.current.eKey.wasPressedThisFrame`이면 선택된 대상의 `Interact()`를 호출한다.
  - 현재 선택된 대상을 `TownInteractable Current`로 공개하고, 바뀔 때 `event Action<TownInteractable> OnCurrentChanged`를 발생시킨다.
  - `TownInputLock`이 잠겨 있으면 `Current`를 null로 두고 E 입력을 무시한다(안내 문구도 자동으로 사라진다).
- **`TownPromptHud_TEMP`** (`MonoBehaviour`): 선택된 대상이 있으면 화면 하단 중앙에 `"[E] {label}"`을 보여준다. 가장 단순한 방식(예: `OnGUI`)으로 만들고 이름·주석에 TEMP를 표시한다. 한글 폰트가 기본 폰트에서 깨질 수 있으므로 기본 `label`은 영문으로 둔다. 나중에 지우거나 교체하기 쉽게, 이 HUD만 지워도 나머지가 동작해야 한다.

#### 4. `TownInputLock` — 패널이 열려 있는 동안 이동·상호작용 잠금 (정적 클래스)
- 상점·이정표 같은 패널이 열려 있는 동안 캡슐 이동과 E 상호작용을 막기 위한 장치다. 패널 쪽 연결은 Step 4, 5에서 한다. 이 단계에서는 잠금 장치와 동작 확인까지만 만든다.
- 여러 패널이 동시에 쓸 수 있도록 **횟수를 세는 방식**이다.
  - `static void Lock()`: 잠금 횟수를 1 올린다.
  - `static void Unlock()`: 1 내린다. 0 아래로 내려가지 않는다(잠금이 없는데 호출해도 오류 없이 0 유지).
  - `static bool IsLocked`: 횟수가 1 이상이면 true.
  - `static event Action<bool> OnLockChanged`: 잠김 여부가 실제로 바뀔 때만 발생한다.
- Play를 시작할 때마다 횟수가 0으로 초기화되어야 한다(`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`로 정적 상태를 리셋한다. 도메인 리로드를 끈 설정에서도 안전해야 한다).
- 확인용으로 `TownPlayerTemp`에 `[ContextMenu("Toggle Lock (Debug)")]`를 둔다. 잠겨 있지 않으면 `Lock()`, 이 메뉴로 건 잠금이 있으면 `Unlock()`을 호출한다. 이름과 주석에 Debug·TEMP를 표시한다.

### 하지 말아야 할 것 (범위 밖)
- 상점·이정표 패널이 `TownInputLock`을 거는 일(Step 4, 5). 이 단계에서는 잠금 장치만 만든다.
- 상점·둥지·이정표·집세의 **기능** 연결. 이 단계는 로그와 안내 문구까지만 한다.
- 점프, 대시, 애니메이션, 소음, 체력 등 재웅 영역의 플레이어 기능
- 재웅의 `PlayerController`, `ThirdPersonCamera`, `Scripts/Player/` 수정·참조
- 인벤토리, `InventoryProvider`, `GameManager` 사용
- 씬 전환, `SceneManager.LoadScene` 호출
- `Assets/_Project/Scripts/Core/` 수정, `InputSystem_Actions.inputactions`·`ProjectSettings`·`Packages` 변경
- 위 "수정 가능한 범위"에 적은 오브젝트 외의 `03_Settlement.unity` 기존 오브젝트 수정·삭제
- 문서 파일 커밋 (Kiro 담당)

## 완료 기준 / 검증 방법
- 완료 기준:
  1. `03_Settlement`를 Play하면 캡슐이 `PlayerSpawn` 위치에 나타나고, 콘솔에 오류·경고가 없다. `AudioListener` 중복 경고도 없다.
  2. WASD로 이동하며, 이동 방향은 화면 기준(W=화면 위쪽)이다. 캡슐이 이동 방향으로 회전한다.
  3. 캡슐이 바닥으로 떨어지지 않고, 상점·둥지 건물을 통과하지 못한다.
  4. 카메라가 쿼터뷰로 캡슐을 따라간다. **Play 중에** `yaw`, `pitch`, `distance`, `orthographic`, `orthographicSize`, `fieldOfView`, `followSmoothTime`을 인스펙터에서 바꾸면 바로 반영된다.
  5. `InteractPoint_Shop` / `InteractPoint_Nest` / `InteractPoint_Rent` 각각의 반경 안에 들어가면 `"[E] Shop"` 등 안내 문구가 나타나고, 벗어나면 사라진다.
  6. 반경 안에서 E를 누르면 `[Town] Interact: Shop` 형태의 로그가 **한 번만** 찍힌다(누르고 있어도 반복되지 않는다).
  7. 두 지점의 반경이 겹치는 곳에 서면 더 가까운 쪽이 선택된다(가능한 위치가 없으면 인스펙터에서 반경을 키워 확인하고 그렇게 확인했다고 보고한다).
  8. `TownPromptHud_TEMP` 컴포넌트를 비활성화해도 이동·카메라·상호작용이 계속 동작한다.
  9. Step 1·Step 2에서 만든 기존 오브젝트가 그대로 있고, 변경은 "수정 가능한 범위"에 적은 것뿐이다(씬 diff로 확인).
  10. `UnityEngine.Input`과 `SceneManager.LoadScene`이 새 코드에 없다(검색으로 확인).
  11. 잠금이 걸리면(`TownInputLock.Lock()` 호출 또는 "Toggle Lock (Debug)") WASD로 이동하지 않고, 반경 안에서 E를 눌러도 상호작용이 호출되지 않으며 안내 문구가 사라진다. 잠금을 풀면 곧바로 정상 동작한다. 잠긴 동안에도 캡슐이 공중에서 중력으로 떨어진다.
  12. 잠금을 두 번 걸고 한 번 풀면 아직 잠겨 있고, 두 번 풀어야 풀린다. 잠금이 없는데 `Unlock()`을 호출해도 오류가 없고 이후 `Lock()` 한 번으로 정상적으로 잠긴다. `OnLockChanged`는 잠김 여부가 바뀔 때만 발생한다. Play를 다시 시작하면 잠금이 풀린 상태로 시작한다.
- 검증 방법:
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, 이동·상호작용 로그·콘솔을 확인해 보고서에 붙인다. 카메라 값은 Play 중에 바꿔 보고 결과를 적는다.
  - **CLI 컴파일만으로 동작 검증을 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. 이 단계는 마을 임시 기반이다. 마을 카메라는 원래 재웅 Step 2b였으나 병현이 직접 만드는 것으로 바꿨다(로드맵에 반영, SM에게 병현이 전달).
- 통합 단계에서 재웅의 `PlayerController`로 `TownPlayer_TEMP`를 교체할 때 `TownInteractor`와 `TownCamera`는 그대로 쓸 수 있도록, 이 둘은 `TownPlayerTemp`에 의존하지 않게 만든다(`TownCamera`는 `Transform`만, `TownInteractor`는 `Transform` 위치만 사용).

## 에셋(모델·텍스처·머티리얼) 처리
- 캡슐은 Unity 기본 프리미티브를 쓰고 이름에 TEMP를 표시한다. 외형은 로직 오브젝트의 자식으로 분리하지 않아도 된다(캡슐 자체가 임시이므로).
- 실제 모델과 텍스처는 재웅 W2-3(모델링 적용) 이후 교체한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 1주차 Step 3(마을 기반: TEMP 플레이어 캡슐, 쿼터뷰 카메라, 상호작용) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #53 본문과 최신 댓글
- Docs/Handoffs/week1-byeonghyeon-step3-town-foundation.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업 (Step 2(Issue #42)를 먼저 끝낸 뒤 이어서 진행):
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings, ProjectSettings 의 로컬 변경분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Assets/_Project/Scripts/Settlement/Town/ 에 전역 네임스페이스로 작성:
  - TownCamera(MonoBehaviour): target, yaw=45, pitch=50, distance=14, targetOffset=(0,1,0), followSmoothTime=0.15, orthographic=false, orthographicSize=8, fieldOfView=35 를 인스펙터(Tooltip)로 노출. LateUpdate 에서 적용해 Play 중 값 변경이 즉시 반영. OnValidate 에서도 한 번 적용. target 이 null 이면 마지막 위치 유지.
  - TownPlayerTemp(MonoBehaviour, CharacterController): WASD 이동(새 Input System 만, UnityEngine.Input 금지, InputSystem_Actions.inputactions 수정 금지), 이동 방향은 cameraTransform 의 수평 방향 기준, moveSpeed=5, rotateSpeed=720, gravity=-20. 점프·대시 없음.
  - TownInteractable(MonoBehaviour): label(기본 Shop/Nest/Rent), interactRadius(기본: SphereCollider.radius, 없으면 1.5), event OnInteracted, UnityEvent onInteract, Interact()(이벤트 발생 + Debug.Log("[Town] Interact: {label}")). OnEnable/OnDisable 에서 정적 목록에 등록/해제.
  - TownInteractor(MonoBehaviour): 매 프레임 XZ 거리가 interactRadius 안인 가장 가까운 TownInteractable 을 Current 로 선택(물리 트리거에 의존하지 않음), eKey.wasPressedThisFrame 이면 Interact(). OnCurrentChanged 이벤트.
  - TownPromptHud_TEMP(MonoBehaviour): Current 가 있으면 화면 하단 중앙에 "[E] {label}" 표시(OnGUI 등 가장 단순한 방식, TEMP 표시). 이 컴포넌트를 꺼도 나머지는 동작해야 한다.
  - TownInputLock(정적 클래스): 횟수를 세는 잠금. Lock() 은 +1, Unlock() 은 -1(0 아래로 내려가지 않음), IsLocked 는 횟수>=1, event Action<bool> OnLockChanged 는 잠김 여부가 바뀔 때만 발생. SubsystemRegistration 에서 횟수를 0으로 리셋. TownPlayerTemp 는 잠금 중 수평 이동 입력을 무시(중력은 유지), TownInteractor 는 잠금 중 Current 를 null 로 두고 E 를 무시. 확인용으로 TownPlayerTemp 에 ContextMenu "Toggle Lock (Debug)"(Debug·TEMP 표시).
- 03_Settlement.unity: TownPlayer_TEMP(Capsule + CharacterController + TownPlayerTemp + TownInteractor, PlayerSpawn 위치에서 시작), TownPromptHud_TEMP 오브젝트 추가. 기존 Main Camera 에 TownCamera 추가(target=TownPlayer_TEMP), TownPlayerTemp.cameraTransform=Main Camera. InteractPoint_Shop/Nest/Rent 에 TownInteractable 추가. 이 외의 기존 오브젝트는 수정·삭제 금지.
- 건물(Shop_TEMP, Nest_TEMP)에 콜라이더가 없으면 Prefabs/Environment/ 프리팹에 BoxCollider 를 추가하고 보고서에 적는다.

[범위 밖]
- 상점·둥지·이정표·집세 기능 연결(로그와 안내 문구까지만), 패널이 TownInputLock 을 거는 일(Step 4, 5)
- 점프·대시·애니메이션 등 재웅 영역 기능, Scripts/Player 수정·참조
- 인벤토리, InventoryProvider, GameManager 사용, 씬 전환(SceneManager.LoadScene 금지)
- Scripts/Core, InputSystem_Actions.inputactions, ProjectSettings, Packages 변경
- 범위 밖 03_Settlement.unity 기존 오브젝트 수정·삭제(Step 2 의 ShopLogic 포함)
- 다른 담당 폴더/씬 수정 금지, 문서 파일 커밋 금지

[완료 기준 / 검증]
- 지시서의 완료 기준 1~12 통과: 오류·경고 없음 / WASD 화면 기준 이동과 회전 / 바닥·건물 통과 안 함 / 쿼터뷰 추적과 Play 중 인스펙터 값 즉시 반영 / 반경 안 안내 문구 표시·해제 / E 한 번에 로그 한 번 / 겹친 반경에서 가까운 쪽 선택 / HUD 를 꺼도 동작 / 잠금 중 이동·E 무시와 해제·중첩·리셋 / 기존 오브젝트 유지 / UnityEngine.Input·SceneManager.LoadScene 미사용
- 03_Settlement.unity 를 에디터에서 Play 하고 이동·상호작용 로그·콘솔을 보고서에 첨부. CLI 컴파일만으로 동작 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (develop/main 에 직접 push 금지)
- PR 은 develop 대상.
- 완료 후 result-template.md 양식 보고서를 Issue #53 댓글에 올림. 미검증 항목 명시.
- 외부 연결 참조(Step 4 상점이 TownInteractable.OnInteracted 를 구독, 통합 시 TownPlayer_TEMP 를 재웅 PlayerController 로 교체)를 보고서에 기록.
```

## 구현 현황과 추가 사항 (지시서에 없던 부분만)

병현(담당자)의 요청으로 Codex 대신 **Kiro가 이 단계의 코드를 직접 작성**했다(역할 구분의 예외). 위 지시서의 내용은 그대로이고, 아래는 지시서에 없던 것과 해석을 정한 부분이다.

### 추가한 것
- **`TownSceneSetup_TEMP`** (`Scripts/Settlement/Town/Editor/`, Editor 전용): 메뉴 `NutNut > Town > Setup Town Foundation (TEMP)`를 실행하면 `03_Settlement` 씬에 마을 기반을 한 번에 배치한다.
  - 하는 일: `TownPlayer_TEMP` 캡슐(CharacterController, `TownPlayerTemp`, `TownInteractor`)을 `PlayerSpawn` 위에 생성, `Main Camera`에 `TownCamera`를 붙이고 대상 연결, `InteractPoint_Shop/Nest/Rent`에 `TownInteractable`을 붙이고 라벨을 Shop/Nest/Rent로 설정, `TownPromptHud_TEMP` 오브젝트 생성과 연결.
  - 이유: Kiro가 Unity를 실행할 수 없어 씬 파일(YAML)을 손으로 고치면 씬이 깨질 위험이 있다. 에디터 메뉴로 배치하면 Unity가 직접 직렬화한다.
  - 여러 번 실행해도 이미 있는 것은 다시 만들지 않는다. 03 씬이 열려 있지 않으면 안내만 하고 중단한다. 씬은 자동 저장하지 않으므로 실행 후 직접 저장(Ctrl+S)한다.
  - Step 3이 안정화되면 지워도 된다.

### 해석을 정한 부분
- `TownInteractable.interactRadius`가 0 이하이면 같은 오브젝트의 `SphereCollider.radius × 월드 스케일의 최대값`을 쓰고, 콜라이더가 없으면 1.5를 쓴다. 컴포넌트를 추가할 때 `Reset()`이 오브젝트 이름에서 라벨을 뽑는다(`InteractPoint_Shop` → `Shop`).
- `TownCamera` 인스펙터에 범위 제한을 두었다: `pitch` 5~89도, `fieldOfView` 1~120도, `distance` 0.1 이상. 대상이 없으면 마지막 위치를 유지한다.
- `TownPlayerTemp`는 잠금 중에도 중력은 받는다. 컴포넌트가 꺼지면 디버그로 건 잠금을 풀어서 잠금이 남지 않는다.
- 건물 프리팹의 콜라이더를 확인했다: `Shop_TEMP`는 BoxCollider 2개, `Nest_TEMP`는 SphereCollider와 CapsuleCollider를 갖고 있다. 프리팹은 수정하지 않았다.

### 커밋과 상태
- `dev/Nest`에 올라간 커밋: `dcaa090`(03 씬 `Main Camera`의 URP 카메라 데이터 컴포넌트, Unity가 자동 추가한 것), `56430a4`(Town 스크립트 7개와 meta). 시작 전 `origin/develop`을 병합했다.
- **검증한 것:** 새 스크립트 7개를 Unity 6000.3.18f1의 DLL을 참조하는 임시 프로젝트로 컴파일했고 오류·경고가 0건이다(C# 9.0 설정, 임시 프로젝트는 삭제함). `UnityEngine.Input`, `SceneManager.LoadScene`, 재웅의 플레이어 코드, `Scripts/Core/` 사용이 없다.
- **미검증:** 완료 기준 1~12 전부. Kiro는 Unity를 실행하지 못했고, 씬 배치(`TownSceneSetup_TEMP` 실행)와 Play 확인이 남아 있다.

### 병현이 할 일
1. Unity에서 `03_Settlement`를 열고 `NutNut > Town > Setup Town Foundation (TEMP)`를 실행한다.
2. 씬을 저장하고 Play하여 완료 기준 1~12를 확인한다. 잠금은 `TownPlayer_TEMP`의 컨텍스트 메뉴 "Toggle Lock (Debug)"로 확인한다.
3. 문제가 없으면 `03_Settlement.unity`를 커밋하고 develop 대상 PR을 올린다.
