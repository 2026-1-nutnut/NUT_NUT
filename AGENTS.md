# AGENTS.md — NutNut 공통 협업 규칙

Unity 6000.3.18f1 / URP 프로젝트. 담당자(사람), SM(사람), Kiro, Codex가 함께 작업한다.
이 문서는 **공통 운영 규칙**만 유지한다. 개인 설정은 각자 로컬에 둔다.

## 1. 작업 시작 전 확인
- 담당 **Issue 본문과 최신 댓글**을 먼저 읽는다.
- 관련 **공통 API / 선행 작업 / 관련 PR**을 확인한다.
- 자신의 담당 **폴더 / 씬 / 프리팹 범위** 안에서만 작업한다.
- **작업 시작 전 자기 dev 브랜치에 최신 origin/develop을 반영(fetch + merge)하고 시작한다.** 남의 병합분(공통 타입 등) 위에서 작업해 뒤늦은 충돌을 막는다.

## 2. 변경 규칙
- **공통 API 변경**과 **ProjectSettings 변경**은 SM과 합의한 뒤 진행한다.
- 기존 `.meta` 파일과 **GUID를 보존**한다. 에셋 이동/삭제 시 GUID가 깨지지 않게 한다.
- 패키지 버전(`Packages/manifest.json`)은 SM 합의 없이 바꾸지 않는다.
- 같은 폴더를 두 에이전트가 동시에 변경하지 않는다. 시작 전 담당 범위를 확인한다.
- **자신이 담당하는 씬/프리팹/폴더 외의 파일은 수정하거나 삭제하지 않는다.** 다른 담당자의 씬·프리팹·에셋·코드에 손대지 않는다. 공유 파일을 바꿔야 하면 SM과 먼저 합의한다.

## 3. 보고 규칙
- **Kiro는 작업 지시용 Issue를 만들면 그 아래(본문 또는 댓글)에 Codex 복사용 프롬프트를 항상 적어 둔다.** 담당자가 Issue만 보고 바로 Codex에 붙여넣을 수 있어야 한다.
- **Codex는 작업을 완료하면 Docs/Handoffs/result-template.md 양식에 맞춰 결과 보고서를 담당 Issue 댓글에 올린다.** (구현 내용·변경 파일 / 검증 방법·실제 결과 / 미검증·미완료 / 외부 연결 참조 / 커밋 hash·push 브랜치 / 남은 문제). 결과 문서 파일 커밋은 하지 않는다(문서 커밋은 Kiro).
- 작업 결과는 **Issue 댓글 / PR 설명 / 결과 문서(Docs/Handoffs)** 에 기록한다.
- **검증하지 않은 항목을 완료한 것처럼 보고하지 않는다.** 미검증 항목은 명시한다.
- CLI로만 확인한 것을 MCP/실제 동작 검증으로 보고하지 않는다.

## 4. 역할 구분

### Kiro
- AGENTS.md, 담당 Issue 본문·최신 댓글, 관련 PR/API 확인
- SM·기획자가 정한 목표 범위 안에서 작업 선정
- Codex용 작업 지시서 작성(`Docs/Handoffs/task-template.md`)
- **Issue를 생성·갱신할 때마다 해당 작업의 Codex 복사용 프롬프트를 Issue 본문 또는 댓글에 반드시 포함한다.** 작업 지시서에도 같은 프롬프트 블록을 유지해 동기화한다.
- Codex 결과와 검증 근거 확인
- **문서(Docs, API 문서, 지시서, AGENTS/README, 스티어링)는 Kiro가 직접 작성·커밋·push하고 develop 대상 PR을 만든다.**
- Issue 갱신 및 **develop 대상 PR 생성**(담당자 대신 올릴 수 있다)
- **main 또는 develop에 직접 push하지 않는다.** PR 병합은 담당자(사람)가 한다. 담당자가 병합을 명시적으로 요청한 PR에 한해 Kiro가 대신 병합할 수 있으며, 이때도 5장의 병합 전 확인을 먼저 한다. `main`은 어떤 경우에도 병합하지 않는다.

### Codex
- 지시서와 실제 프로젝트 비교·보완
- 코드 수정 및 Unity MCP 작업
- 기능 검증, 브랜치 전환(최신 origin/develop 반영), 커밋·push
- **기능 코드(Assets/Scripts 등)와 Unity 작업을 담당한다. 문서 파일의 커밋·push는 Kiro가 맡는다.**
- **자기 dev 브랜치에만 push한다.** main/develop에 직접 push하지 않고, PR 병합은 담당자가 명시적으로 요청한 경우에만 한다.
- 결과를 Kiro에 보고(`Docs/Handoffs/result-template.md`)

### 담당자 (사람)
- 담당 Issue와 범위를 확인하고 Codex·Kiro에게 작업을 지시한다.
- 작업이 끝나면 develop 대상 PR을 **직접 올린다**(Kiro가 대신 올려도 된다).
- 5장의 병합 전 확인을 마치면 **자기 PR을 직접 병합한다.** SM 승인은 필요하지 않다(아래 SM 승인 대상 제외).
- 병합 후 Issue 마감과 작업 브랜치 정리를 확인한다.

### SM (사람)
- 기획 및 공통 API 변경 결정
- 5장에서 SM 승인이 필요한 변경의 PR 검토·승인
- 씬 통합(상시 서비스 구성, 씬 로더) 및 전체 게임 확인
- **main 병합은 SM만 수행한다.**

## 5. 브랜치 운영
- `main`: 최종 안정화. SM만 반영.
- `develop`: 기능 통합/테스트. 담당자가 PR로 직접 병합한다(조건은 아래 "PR 병합 규칙").
- `dev/<이름>`: 개인 개발 브랜치.
- 흐름: 개인 dev 작업 → 커밋 → `origin/develop` 반영 → 충돌 해결·검증 → **develop 대상 PR** → (Codex 작업이면 Kiro 교차 검증 댓글) → **담당자가 직접 병합**.

### PR 병합 규칙
- **PR은 담당자가 올리고 담당자가 병합한다.** 병합 대상은 `develop`뿐이다. `main` 병합은 SM만 한다.
- 병합 전 확인 (전부 만족해야 병합한다):
  1. PR이 `MERGEABLE` / `CLEAN`이고, 병합 직전에 최신 `origin/develop`을 반영해 충돌 해결과 검증을 마쳤다.
  2. 변경이 **자기 담당 범위** 안이다.
  3. Codex가 한 작업이면 담당 Issue에 Kiro의 "교차 검증 완료" 댓글이 있다.
  4. PR 설명에 검증한 것과 미검증 항목이 적혀 있다.
- **SM 승인이 필요한 변경은 승인 전에 병합하지 않는다.** 승인은 PR 댓글에 "SM 승인"으로 남긴다.
  - `Assets/_Project/Scripts/Core/`(공통 API), `ProjectSettings/`, `Packages/`
  - `AGENTS.md`, `.kiro/steering/`, `.github/`, `.gitattributes`, 공용 `*.inputactions`
  - `00_Bootstrap.unity`, `Resources/Services.prefab`
  - 다른 담당자의 폴더·씬·프리팹
- 병합 방식은 **merge commit**이다. squash, rebase 병합과 force push는 쓰지 않는다.
- 병합 후: 연결 Issue가 닫혔는지 확인하고, 임시 작업 브랜치(`docs/`, `chore/` 등)를 삭제한다. `dev/*`, `main`, `develop`은 삭제하지 않는다. 다른 담당자는 다음 작업 전에 `develop`을 반영한다.
- 병합 후 문제가 생기면 담당 Issue에 바로 알리고, 되돌릴 때는 revert PR을 올린다.
- 브랜치 보호는 지원되지 않아 위 규칙으로만 지킨다. `develop`에 직접 push하지 않고 반드시 PR로 병합한다.

## 6. 씬 통합 규칙 (Single 모드 + 상시 서비스)
- 지역 씬(`02_HouseRaid`, `03_Settlement`)은 **한 번에 하나만** 로드하며, 전환할 때 기본(single) 모드로 교체한다. 씬이 겹쳐서 로드되는 일은 없다.
- 씬을 넘어 유지돼야 하는 것(`GameManager`, `SceneLoader`, 이후 `PlayerInventory`)은 상시 서비스 프리팹 `Resources/Services`에 두며, 게임 시작 시 자동 생성되어 `DontDestroyOnLoad`로 유지된다. 어느 씬에서 Play해도 자동 생성되므로 각자 씬을 열어 단독으로 테스트할 수 있다.
- 지역 씬은 자기 카메라(`AudioListener` 포함), 조명, `EventSystem`(공용 프리팹 `Prefabs/Common/EventSystem`), UI 캔버스 프리팹을 각자 갖는다. 씬이 하나씩만 로드되므로 겹치지 않는다. 상시 서비스에는 카메라, `AudioListener`, `EventSystem`, UI를 넣지 않는다.
- **다른 씬이나 상시 서비스의 오브젝트를 인스펙터로 참조하지 않는다.** 씬을 로드하면 참조가 끊어진다. 인벤토리는 `InventoryProvider.Current`(`Scripts/Core/Inventory/`)로 접근한다. 그 밖의 기능이 필요하면 SM과 먼저 합의한다.
- **씬 전환은 `GameManager`의 `OnSceneTransitionRequested`를 받는 `SceneLoader`만 한다.** 담당 코드에서 `SceneManager.LoadScene`을 직접 호출하지 않는다.
- 자기 소유 씬만 편집한다(소유 범위: `Docs/Handoffs/week1-dev-roadmap.md`). 개인 확인은 `Sandbox` 씬이나 자기 소유 씬에서 한다.
- additive 로드가 필요해지면(예: 낮/밤 변형 씬) 그 부분만 SM과 합의해 도입한다.
- 씬 로더와 상시 서비스 구성은 Issue #23이다.