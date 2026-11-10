# NUT_NUT

Unity 6000.3.18f1 / URP / PC 싱글플레이 프로토타입. 겨울잠을 앞둔 다람쥐가 집을 약탈하고 둥지를 고쳐 월세를 내는 게임입니다.

## 빠른 시작
1. Git + Git LFS 준비 후 `git lfs install`
2. 저장소 clone 후 `git lfs pull`
3. Unity Hub에서 6000.3.18f1 URP 로 열기
4. develop 기준으로 `dev/<이름>` 브랜치 생성
5. 개인 PC의 Git 인증과 GitHub MCP 인증 준비

자세한 절차: `Docs/Collaboration/Setup.md`

## 초기 프로토타입 범위
`둥지 → 가정집 약탈 → 정산 → 둥지`의 3일 루프를 먼저 만듭니다. 이동·대시·점프·벽타기, 개와 사람, 볼주머니·가방·무게, 탈출, 월세·상점·둥지 업그레이드 2종, 간단한 엔딩이 우선입니다. 나머지 구역과 21일 전체 진행은 이후 단계입니다.

## 브랜치
- `main`: 최종 안정화 - SM만 반영
- `develop`: 기능 통합 / 테스트 - 담당자가 PR로 직접 병합 (공통 변경은 SM 승인)
- `dev/<기능>`: 개인 개발 브랜치

PR은 항상 base = develop 으로 생성하고 담당자가 직접 병합한다 (조건은 `AGENTS.md` 5장).

## 협업 규칙 / 역할
- 공통 운영 규칙과 Kiro / Codex / SM 역할: 루트 `AGENTS.md`
- 작업 지시서 / 결과 보고 양식: `Docs/Handoffs/`
- Issue / PR 템플릿: `.github/`
- 폴더 구조와 씬 담당 구분: `Docs/COLLABORATION.md`

## 환경 구축 / 재현
- 협업 환경 전체 구성과 Kiro 작업 방식: `Docs/Collaboration/Collaboration-Overview.md`
