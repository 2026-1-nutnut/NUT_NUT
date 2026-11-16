# 작업 지시서 (Kiro → Codex) — 병현 2주차 W2-3: 집·창고 외형 변화와 연기 효과

## Issue 번호 / 목표
- Issue: 미발행 (발행 후 번호를 적는다)
- 목표: 업그레이드를 구매하면 둥지의 **겉모습(크기)** 이 바뀌고, 바뀌는 순간 **연기**가 피어올라 크기 변화를 가린다. 크기가 바뀌면 가구를 벽 쪽에 다시 배치한다.
  - **지붕 수리**(레벨 0 → 1): 집 전체(바닥, 벽, 출구 문, 지붕)가 **1.3배**가 된다. 침대와 작업대는 크기를 바꾸지 않는다.
  - **창고 확장**(레벨 0 → 1 → 2): 창고 오브젝트가 단계마다 1.3배가 된다(1.0 → 1.3 → 1.69). 두 번째는 첫 번째 크기에서 다시 1.3배다.
  - 구매할 때 연기가 피어오르고 크기는 연기에 가려진 순간에 바뀐다.
- 창고 기능(그리드, 화면, 이동)은 W2-4, W2-5다. 이 단계에서 창고는 **크기만 변한다.**
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영). **W2-1(Issue #46)과 W2-2가 병합된 뒤에 시작한다.**

## 수정 가능한 범위
- 파일:
  - `Assets/_Project/Scripts/Settlement/Nest/Renovation/` (W2-2 폴더에 추가): 외형 컨트롤러, 연기 효과, 에디터 셋업 메뉴. W2-2의 `RenovationController`에는 **아래 "구매 성공 뒤 화면 닫기" 추가만** 허용한다.
  - `Assets/_Project/Scripts/Settlement/NestRoom/` (**Step 5 파일의 수정만 허용**): `RoofHideZone_TEMP`(반경을 집 크기에 맞춰 바꿀 수 있게), `Editor/NestRoomSceneSetup_TEMP`(새 계층에 맞게 갱신). `NestRoomController`, `NestSleepController`, `TownDayLoop_TEMP`의 동작은 바꾸지 않는다.
  - W2-1 파일은 **읽기만** 한다.
- 데이터·프리팹: 새 데이터 에셋 없음. 연기용 머티리얼 하나만 `Assets/_Project/Data/Nest/`에 만든다(이름에 TEMP, 텍스처는 내장 파티클 텍스처를 쓴다). 프리팹은 만들지 않는다(씬 오브젝트).
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
  - 추가: `NestAppearanceController`, `HouseSmoke_TEMP`, `StorageSmoke_TEMP`(파티클)
  - 변경: `NestInterior_TEMP`의 계층 정리와 가구 위치(아래). 오브젝트를 지우지 않는다. 그 외 기존 오브젝트는 수정·삭제하지 않는다.
- 카메라(`TownCamera`)는 병현이 직접 만든다. 건드리지 않는다.

## 관련 API / 선행 작업
- 선행 작업(의존): W2-1(`NestStateProvider`, `OnUpgradeLevelChanged`, `NestUpgradeIds`), W2-2(`Workbench_TEMP`, `RenovationController.Close()`, `OnUpgradePurchased`), Step 3(`TownPlayerTemp.Teleport`), Step 5(`NestInterior_TEMP`, `RoofHideZone_TEMP`)
- 규칙: `AGENTS.md` 6장. 씬 전환 금지.

## 구현 범위

### 해야 할 것

#### 1. 계층 정리 (씬 오브젝트, 부모만 바꾸고 이름·컴포넌트·참조는 그대로)
- `HouseShell_TEMP`(새 빈 오브젝트, `NestInterior_TEMP`의 자식, 위치 0, 크기 1): 바닥 `Visual_Floor_TEMP`, 벽 `Walls_TEMP`, 출구 문 `Visual_ExitDoor_TEMP`, 지붕 `Roof_TEMP`, 출구 상호작용 `InteractPoint_NestExit`를 그 아래로 옮긴다. `RoofHideZone_TEMP`, `NestRoomController` 등의 인스펙터 참조가 끊기지 않아야 한다.
- `Storage_TEMP`: 루트의 크기는 항상 1로 두고, 눈에 보이는 부분(`Visual_Body_TEMP`, `Visual_Front_TEMP`)을 새 자식 `Visuals`로 옮겨 그 `Visuals`의 크기만 바꾼다. 나중에 붙는 상호작용 지점이 크기에 끌려가지 않게 하기 위해서다.
- `InteractPoint_Bed`와 `NestSpawn`은 `Bed_TEMP`의 자식으로 옮긴다(현재 월드 위치·방향을 그대로 유지). `NestSleepController`가 참조하는 오브젝트는 그대로이고 부모만 바뀐다.
- `InteractPoint_Workbench`는 W2-2에서 이미 `Workbench_TEMP`의 자식이다.

#### 2. 외형 컨트롤러 — `NestAppearanceController` (`MonoBehaviour`)
- `NestStateProvider.Current`의 레벨을 읽어 외형을 적용한다. `OnEnable`과 `Start`에서 현재 레벨을 **연기 없이 즉시** 적용하고(씬을 다시 열어도 상태에 맞는 모습), `OnUpgradeLevelChanged`를 구독해 레벨이 바뀔 때 **연기와 함께** 적용한다. `OnDisable`에서 구독을 해제한다. 값은 인스펙터 필드로 둔다: `roofRepairScale`(기본 1.3), `storageStepScale`(기본 1.3), `scaleDelay`(연기가 퍼진 뒤 크기를 바꾸는 지연, 기본 0.25초).
- **집(지붕 수리, `roof_repair` 레벨 0/1):** `HouseShell_TEMP`의 크기를 `roofRepairScale`^레벨(1.0 → 1.3)로 한다. 침대와 작업대는 크기 1을 유지한다. `RoofHideZone_TEMP`의 반경도 같은 비율로 키운다. 출구 상호작용 지점의 반경은 `interactRadius`를 1.5로 명시해 커지지 않게 한다. 벽 충돌체와 바닥 충돌체가 함께 커져 플레이어가 벽 밖으로 나가거나 바닥 밑으로 떨어지지 않는다.
- **창고(창고 확장, `storage_expand` 레벨 0/1/2):** `Storage_TEMP/Visuals`의 크기를 `storageStepScale`^레벨(1.0 → 1.3 → 1.69)로 한다.
- **위치 재배치(집이나 창고 크기가 바뀔 때마다 계산):** 가구를 **벽 쪽**에 두되, 벽 안쪽 면에서 가구 바깥 면까지의 **간격을 기본 상태(레벨 0)의 값으로 유지**한다. 기본 간격과 가구 크기는 씬에서 읽는다(현재 기준 바닥 반지름 6m에서 침대 중심 -X 3.5m → 간격 약 1.5m, 창고 중심 +X 3.5m → 간격 약 2.0m). 예: 집 배율 1.3이면 바닥 반지름이 7.8m이므로 침대 중심은 -X 5.3m. 창고는 `Visuals` 크기가 커진 만큼 깊이의 절반이 늘어나므로 중심이 방 안쪽으로 그만큼 비켜 간격이 유지된다. 침대와 창고는 서로 마주 보는 배치(`forward`가 서로를 향함)와 중심을 지나는 한 직선 위라는 조건을 유지한다. 작업대는 창고 옆 벽 쪽에 같은 방식으로 두고, 창고(현재 크기)와 겹치지 않는다.
- 재배치 뒤 플레이어 캡슐이 가구나 벽 안에 끼면(`Physics.CheckCapsule` 등으로 판단) `TownPlayerTemp.Teleport`로 `InteractPoint_Workbench` 앞으로 옮긴다.
- 지붕 수리가 되어 있지 않을 때는 창고가 커져도 집 크기는 변하지 않는다(독립). 벽보다 창고가 높아져도 그레이박스이므로 괜찮다.

#### 3. 연기 효과 (파티클, 임시)
- `HouseSmoke_TEMP`: `NestInterior_TEMP`의 자식(크기 1, 집 중심, 바닥 높이). 지붕 수리 때 재생한다. 연기는 **집 가장자리를 따라 피어오른다**(링 모양 발생 영역, 반지름은 **새 바닥 반지름**의 90% 정도). `StorageSmoke_TEMP`: `Storage_TEMP` 루트의 자식(크기 1)으로 창고를 감싸는 상자 모양 발생 영역. 창고 확장 때 재생하며, 창고가 재배치되어도 따라간다.
- 모양(인스펙터에서 조절 가능한 임시 값): 한 번에 쏟아내는 버스트 약 40개, 수명 1.2~1.8초, 시작 크기 1.0~1.8m에서 커지며 점점 투명해짐, 밝은 회백색(알파 약 0.8에서 0으로), 천천히 위로 떠오름, 약간 퍼짐. 머티리얼은 URP용 `Particles/Unlit`(알파 블렌드)와 내장 파티클 또는 임시 원형 텍스처를 쓴다. 한 번 재생하고 멈춘다(반복 없음).
- **순서:** 레벨이 바뀌면 ① 연기 재생 시작 → ② `scaleDelay`(0.25초) 뒤 크기 변경과 가구 재배치(연기 한가운데서 갑자기 바뀌어 보이지 않게) → ③ 연기가 사라진다. 재생 중에 또 구매되면 연기를 다시 시작하고 크기는 최신 레벨로 적용한다. 시간은 `unscaledDeltaTime`이 아니라 일반 시간을 써도 된다.
- 연기는 씬 시작·재로드 때와 `TEMP: Set Levels`에서는 재생하지 않는다(레벨이 실제로 구매로 바뀔 때만).

#### 4. 구매 성공 뒤 화면 닫기 (W2-2 `RenovationController`에 작은 추가)
- 상점과 같은 개조 화면은 **화면 전체를 약 88% 불투명으로 덮기** 때문에, 화면이 열려 있으면 뒤에서 피어오르는 연기가 거의 보이지 않는다. 그래서 `RenovationController`에 `closeScreenOnUpgrade`(기본 true)와 `closeDelay`(기본 0.9초)를 둔다. 켜져 있으면 **구매 성공 대사를 `closeDelay` 동안 보여준 뒤** 화면을 `Close()`로 닫고, 닫히면 연기와 크기 변화를 보여준다(`NestAppearanceController`는 `OnUpgradeLevelChanged`를 받으면 곧바로 연기를 시작하되, 개조 화면이 열려 있으면 화면이 닫힐 때까지 시작을 미룬다). 꺼져 있으면 화면을 닫지 않고 바로 연기를 재생한다(가려져 보일 수 있음).
- 닫기는 구매가 성공했을 때만이다(실패 구매는 화면을 닫지 않는다). `closeDelay` 동안 `TownInputLock`은 유지되고 닫을 때 정확히 한 번 해제된다. 닫기 직전에 사용자가 직접 닫아도 중복 해제가 없다.
- 확인용 디버그: `NestAppearanceController`의 컨텍스트 메뉴 `TEMP: Set Levels`(인스펙터에서 창고 0~2, 지붕 0~1을 정해 `NestState`를 거치지 않고 외형만 즉시 적용)를 둔다. 이름과 주석에 TEMP를 표시한다.

### 하지 말아야 할 것 (범위 밖)
- 창고 그리드, 창고 화면, 가방↔창고 이동(W2-4, W2-5)
- 취침 이벤트(비 새기, 서리 등), 업그레이드 효과를 게임 규칙에 반영하는 일, 가구, 월세
- 크기 변화 애니메이션(연기 외), 사운드
- `GameManager` 연동, 씬 전환, `01_Nest.unity`
- 상점 로직·화면 변경, `TownCamera` 변경, W2-2의 `RenovationController` 추가분 외 변경
- `Scripts/Core/`, `ItemData`, `ProjectSettings`, `Packages`, 총명·재웅 파일, W2-1 파일 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (모두 `03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **지붕 수리 외형:** 레벨 1이 되면 `HouseShell_TEMP` 크기가 1.3이 되고 바닥 반지름이 6 → 7.8m가 된다(월드 값으로 확인해 보고서에 적는다). 침대·작업대의 크기는 1이다. 벽 안에서 플레이어가 벽 밖으로 나가지 못한다. 지붕 숨김 반경이 같은 비율로 커져 집 안에서는 지붕이 꺼지고 바깥에서는 켜진다(경계 두 점으로 확인).
  3. **창고 외형:** 1단계에서 `Storage_TEMP/Visuals`가 1.3, 2단계에서 1.69(1.3 × 1.3)이다. `Storage_TEMP` 루트의 크기는 1이다.
  4. **재배치:** 지붕 수리 전후와 창고 0~2단계 조합(6가지) 모두에서 침대·창고·작업대가 서로 겹치지 않고, 모두 벽 안에 있으며, 벽 안쪽 면과의 간격이 기본 상태 값과 같다(수치를 표로 보고서에 적는다). 침대와 창고의 `forward`가 서로를 향하고 중심을 지나는 한 직선 위에 있다. 플레이어가 가구에 끼지 않는다.
  5. **연기:** 지붕 수리와 창고 확장 구매 때 각각 연기가 재생된다(재생 상태를 `ParticleSystem.isPlaying`/`particleCount`로 확인하고 화면 상태를 설명). 크기 변경은 연기 시작 후 `scaleDelay` 뒤에 일어난다(로그의 시각 차이로 확인). 연기는 한 번 재생하고 끝난다. 씬 로드와 `TEMP: Set Levels`에서는 연기가 나오지 않는다. 연속 구매에도 오류가 없고 최종 크기가 최신 레벨과 같다.
  6. **화면 닫기:** `closeScreenOnUpgrade`가 켜져 있으면 구매 성공 뒤 `closeDelay` 후 화면이 닫히고 그 뒤 연기가 보인다. 실패 구매는 닫지 않는다. 옵션을 끄면 닫지 않고 연기가 바로 재생된다. 여러 번 반복해도 `TownInputLock.IsLocked`가 닫힌 뒤 false다(누수·중복 해제 없음).
  7. **연결 유지:** 취침(침대 E → 팝업 → 암전 → Day +1 → 침대 곁에서 기상), 출구 E, 마을↔둥지 이동(N 키, 마을의 둥지 지점 E), W2-2의 개조 화면 열기가 크기 변경 전후에 모두 이전과 같이 동작한다. 인스펙터 참조가 끊기지 않았다(Missing 없음).
  8. **상태 유지:** Play 중 `03_Settlement`를 다시 로드(MCP)하면 레벨에 맞는 외형으로 시작한다(연기 없음). Play를 다시 시작하면 모두 레벨 0의 기본 외형이다.
  9. 새 코드에 `UnityEngine.Input`, `SceneManager.LoadScene`, `GameManager`, `PlayerInventory`·`GridInventory` 직접 참조가 없다. W2-1 파일, 상점 파일, 총명·재웅 파일이 변경되지 않았다. `RenovationController` 변경은 지시된 추가분뿐이다(diff로 확인).
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP 또는 에디터에서 `03_Settlement`를 Play하고, F1 디버그 패널로 도토리와 재료를 넣어 개조 화면에서 실제로 구매하며 위 항목을 확인한다(씬 변경은 저장하지 않는다). 외형 수치(크기, 반지름, 간격)는 MCP로 읽은 값을 적고, 연기는 재생 상태와 파라미터로 설명한다. 눈으로 본 모습은 사람이 확인해야 하므로 **미검증으로 적는다**(MCP 스크린샷을 찍으면 첨부).
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (마을 쪽 결정은 병현이 한다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 모델·텍스처 없음. 연기는 파티클 시스템과 임시 머티리얼 하나로 만든다(이름에 TEMP). 최종 이펙트 에셋이 들어오면 교체한다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 2주차 W2-3(집·창고 외형 변화와 연기 효과) 작업을 진행해줘. W2-1(Issue #46)과 W2-2가 develop 에 병합된 뒤에 시작한다.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue(W2-3) 본문과 최신 댓글
- Docs/Handoffs/week2-byeonghyeon-w2-3-appearance.md
- Docs/Handoffs/week2-byeonghyeon-w2-2-renovation.md, week2-byeonghyeon-w2-1-nest-upgrade.md, week2-dev-roadmap.md
- 참고 구현: Scripts/Settlement/NestRoom/(NestRoomSceneSetup_TEMP, RoofHideZone_TEMP), Scripts/Settlement/Nest/Renovation/

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- 계층 정리(부모만 변경, 이름·컴포넌트·참조 유지): HouseShell_TEMP(새 빈 오브젝트)에 Visual_Floor_TEMP, Walls_TEMP, Visual_ExitDoor_TEMP, Roof_TEMP, InteractPoint_NestExit 를 묶는다. Storage_TEMP 루트 크기는 1 로 두고 보이는 부분(Visual_Body_TEMP, Visual_Front_TEMP)을 새 자식 Visuals 로 옮긴다. InteractPoint_Bed 와 NestSpawn 은 Bed_TEMP 자식으로(월드 위치·방향 유지).
- NestAppearanceController: NestStateProvider 레벨을 OnEnable/Start 에 연기 없이 즉시 적용하고, OnUpgradeLevelChanged 에는 연기와 함께 적용(OnDisable 에서 구독 해제). roofRepairScale 1.3, storageStepScale 1.3, scaleDelay 0.25 는 인스펙터 값. 지붕 수리 레벨 1이면 HouseShell_TEMP 크기 1.3(침대·작업대는 크기 1 유지, RoofHideZone_TEMP 반경도 같은 비율, 출구 지점은 interactRadius 1.5 명시). 창고 확장은 Storage_TEMP/Visuals 크기 1.0 → 1.3 → 1.69(첫 크기에서 다시 1.3배). 크기가 바뀔 때마다 침대·창고·작업대를 벽 안쪽 면과의 간격이 기본 상태 값과 같도록 다시 배치(침대·창고는 서로 마주 보고 중심을 지나는 직선 위, 작업대는 창고 옆 벽 쪽이고 창고와 겹치지 않음). 플레이어가 끼면 TownPlayerTemp.Teleport 로 InteractPoint_Workbench 앞으로. 컨텍스트 메뉴 TEMP: Set Levels(외형만 즉시, 연기 없음).
- 연기: HouseSmoke_TEMP(NestInterior_TEMP 자식, 집 가장자리 링 모양, 새 바닥 반지름의 약 90%)와 StorageSmoke_TEMP(Storage_TEMP 루트 자식, 창고를 감싸는 상자 모양) 파티클. 버스트 약 40개, 수명 1.2~1.8초, 시작 크기 1.0~1.8m에서 커지며 투명해짐, 밝은 회백색, 천천히 상승, 한 번 재생. URP Particles/Unlit 임시 머티리얼. 순서: 연기 시작 → scaleDelay 뒤 크기 변경과 재배치 → 연기 소멸. 재생 중 재구매하면 연기를 다시 시작하고 최신 레벨로 적용. 씬 로드와 Set Levels 에서는 연기 없음.
- RenovationController(W2-2)에 closeScreenOnUpgrade(기본 true), closeDelay(기본 0.9초) 추가: 구매 성공 대사를 closeDelay 동안 보여준 뒤 Close() 하고, 닫힌 뒤 연기를 시작(NestAppearanceController 는 개조 화면이 열려 있으면 닫힐 때까지 시작을 미룸). 실패 구매는 닫지 않음. TownInputLock 은 정확히 한 번 해제. 옵션 off 면 닫지 않고 바로 재생. 이 추가 외에 W2-2 코드는 바꾸지 않는다.
- RoofHideZone_TEMP 와 NestRoomSceneSetup_TEMP(Editor)는 필요한 최소 수정만.

[범위 밖]
- 창고 그리드·화면·이동(W2-4, W2-5), 취침 이벤트, 효과를 게임 규칙에 반영, 크기 변화 애니메이션(연기 외)·사운드, GameManager 연동, 01_Nest 수정, 상점·TownCamera 변경
- Scripts/Core, ItemData, ProjectSettings, Packages, 총명·재웅 파일, W2-1 파일 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (지붕 수리 외형(바닥 반지름 6→7.8, 침대·작업대 크기 1) / 창고 1.3·1.69 / 6가지 조합 재배치 표 / 연기 재생과 scaleDelay 순서 / 화면 닫기 옵션과 잠금 누수 없음 / 취침·이동·개조 화면 유지와 참조 안 끊김 / 씬 재로드 상태 유지 / 금지 API 없음과 파일 무변경)
- Unity MCP 로 03_Settlement 를 Play 하고 F1 디버그 패널과 개조 화면에서 실제 구매로 확인, 수치와 연기 재생 상태를 보고서에 첨부. 눈으로 본 모습은 미검증으로 적는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 W2-3 Issue 댓글에 올림. 미검증 항목 명시.
```
