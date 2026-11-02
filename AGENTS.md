# AGENTS.md — NutNut 공통 협업 규칙

Unity 6000.3.18f1 / URP 프로젝트. Kiro, Codex, SM(사람)이 함께 작업한다.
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
- Issue 갱신 및 **develop 대상 PR 생성**
- **main 또는 develop에 직접 push하거나 PR을 직접 병합하지 않는다.**

### Codex
- 지시서와 실제 프로젝트 비교·보완
- 코드 수정 및 Unity MCP 작업
- 기능 검증, 브랜치 전환(최신 origin/develop 반영), 커밋·push
- **기능 코드(Assets/Scripts 등)와 Unity 작업을 담당한다. 문서 파일의 커밋·push는 Kiro가 맡는다.**
- 결과를 Kiro에 보고(`Docs/Handoffs/result-template.md`)

### SM (사람)
- 기획 및 공통 API 변경 결정
- PR 최종 검토·병합
- additive 씬 통합(상시 씬 구성, 씬 로더) 및 전체 게임 확인
- **main 병합은 SM만 수행한다.**

## 5. 브랜치 운영
- `main`: 최종 안정화. SM만 반영.
- `develop`: 기능 통합/테스트. SM이 병합 관리.
- `dev/<이름>`: 개인 개발 브랜치.
- 흐름: 개인 dev 작업 → 커밋 → `origin/develop` 반영 → 충돌 해결·검증 → **develop 대상 PR** → SM 검토·병합.

## 6. 씬 통합 규칙 (Additive Scene)
- 통합 방식은 **additive scene**이다. 상시 씬 `00_Bootstrap`이 공용 상태(`GameManager` 등)를 들고, 지역 씬(`02_HouseRaid`, `03_Settlement`)을 additive로 로드·언로드한다. 공용으로 재사용하는 요소(플레이어, 인벤토리 UI 등)는 프리팹으로 만든다.
- **다른 씬의 오브젝트를 인스펙터로 참조하지 않는다.** Unity가 씬 간 직렬화 참조를 지원하지 않는다. 다른 씬의 기능이 필요하면 `Scripts/Core/`의 인터페이스·이벤트로 런타임에 접근한다. 접근 방식(예: 정적 접근점)은 SM이 정하며, 결정 전에는 다른 씬의 객체에 직접 의존하는 코드를 만들지 않는다.
- **씬 로드는 SM이 만드는 씬 로더만 한다.** 로더가 `GameManager`의 `OnSceneTransitionRequested`를 받아 처리한다. 담당 코드에서 `SceneManager.LoadScene`을 직접 호출하지 않는다. 기본(single) 모드로 로드하면 상시 씬이 사라진다.
- 자기 소유 씬만 편집한다(소유 범위: `Docs/Handoffs/week1-dev-roadmap.md`). 개인 확인은 `Sandbox` 씬에서 한다.
- 아직 결정되지 않은 항목(카메라·조명·`AudioListener`·`EventSystem` 소유, 인벤토리 UI 캔버스 위치, 씬 로더 구현 시기)은 SM이 정해 이 절을 갱신한다.