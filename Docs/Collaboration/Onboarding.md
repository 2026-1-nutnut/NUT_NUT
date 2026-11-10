# NutNut 팀원 온보딩 가이드

저장소에 초대된 팀원이 clone부터 Kiro-Codex 협업까지 **동일한 환경**으로 시작하기 위한 단계별 가이드입니다.
Unity 6000.3.18f1 / URP / PC 싱글플레이 프로토타입 기준입니다.

> 순서: 0 설치 to 1 인증 to 2 clone to 3 Unity to 4 브랜치 to 5 AI 설정 to 6 첫 작업 to 7 체크리스트
> OS별 설치 명령은 `OS-Setup.md`, AI(Kiro/Codex/Claude)별 설정은 `AI-Setup.md`를 함께 본다.

---

## 0. 설치 (최초 1회)
설치할 것은 아래와 같다. OS별 설치 명령은 **`Docs/Collaboration/OS-Setup.md`**, AI 도구(Kiro/uv/Unity MCP/Codex/Claude) 설치·설정은 **`Docs/Collaboration/AI-Setup.md`** 를 따른다.

기본 도구(전원):
- Git 2.x 이상
- Git LFS
- GitHub CLI (`gh`)
- Unity Hub + Unity 6000.3.18f1 (URP)

AI 협업 도구:
- **Kiro** (전원 필수) — https://kiro.dev/downloads 에서 자기 OS 빌드 설치 후 GitHub 로그인. 상세: `AI-Setup.md` 0장.
- **uv / uvx** (Unity MCP 실행에 필요) — `AI-Setup.md` 1장.
- **Unity MCP (CoplayDev)** (Unity 자동화) — Package Manager git URL 설치. `AI-Setup.md` 2장.
- **Codex** 또는 **Claude** (코드 구현, 사용자별) — `AI-Setup.md` 5·6장.

설치 후 버전 확인 (어느 OS든 동일):

```bash
git --version
git lfs version
gh --version
```

Git LFS는 계정당 1회 초기화한다:

```bash
git lfs install
```

---

## 1. GitHub 인증 (2종류 — 둘 다 필요)
NutNut은 두 가지 인증을 쓴다. **하나만 되면 나머지가 된 게 아니다.** 둘 다 설정한다.

### 1-1. Git push/pull 인증 (코드 올리기/받기)
`gh`로 로그인하면 git 자격증명도 함께 설정된다. 브라우저 Authorize까지 끝내야 `repo` 스코프가 붙는다.

```bash
gh auth login
# GitHub.com 선택 > HTTPS 선택 > "Authenticate Git with your credentials?" Yes
# > Login with a web browser > 표시된 one-time code 입력 > 브라우저에서 Authorize
```

로그인·스코프 확인 (`Token scopes`에 `repo`가 보여야 함):

```bash
gh auth status
```

`repo` 스코프가 없으면:

```bash
gh auth refresh -h github.com -s repo
```

### 1-2. GitHub MCP 인증 (Kiro가 Issue/PR 다루기)
Kiro가 GitHub를 다루려면 **fine-grained PAT**를 환경변수 `GITHUB_MCP_PAT`로 주입해야 한다.
발급·설정 방법은 **`Docs/Collaboration/AI-Setup.md` 의 "Kiro + GitHub MCP"** 섹션을 따른다.
토큰 값은 채팅/파일/저장소에 절대 기록하지 않는다.

---

## 2. 저장소 clone
한글 경로·공백 경로를 피해 clone한다 (타 로케일/도구 호환).

```bash
git clone https://github.com/2026-1-nutnut/NUT_NUT.git
cd NUT_NUT
git lfs pull
```

clone이 되면 기본 브랜치는 `develop`으로 받아진다. 확인:

```bash
git branch --show-current   # develop
git remote -v               # origin = .../2026-1-nutnut/NUT_NUT.git
```

---

## 3. Unity로 열기
1. Unity Hub > Add > `NUT_NUT` 폴더 선택
2. 에디터 버전 **6000.3.18f1** (URP)로 열기. Hub가 버전 설치를 권하면 동일 버전 설치 후 연다.
3. 첫 임포트는 시간이 걸린다. 끝나면 `Assets/_Project/Scenes/00_Bootstrap.unity`를 연다.
4. **Unity 직렬화 설정 확인** (팀 병합 호환 — 저장소에 이미 적용돼 있지만 각자 확인):
   - Edit > Project Settings > Editor
   - Asset Serialization = **Force Text**
   - Version Control (Mode) = **Visible Meta Files**
5. Console에 빨간 컴파일 오류가 없는지 확인한다. (Unity AI 패키지의 구독 관련 경고는 프로젝트 코드와 무관)

---

## 4. 개인 개발 브랜치 만들기
항상 최신 `develop` 기준으로 자기 브랜치를 만든다.

```bash
git checkout develop
git pull origin develop
git checkout -b dev/<이름>      # 예: dev/SM
git push -u origin dev/<이름>
```

팀 영역 브랜치가 이미 있으면(예: `dev/InGame`) 그걸 받아서 쓴다:
처음 설정 시에만 deb/<이름> 브랜치를 만들어 초기 설정을 push하고 브랜치는 삭제한다. 이후 작업은 맡은 작업에 따른 기능 브랜치를 사용한다.
```bash
git fetch origin
git checkout dev/InGame
```

---

## 5. AI 협업 도구 설정
자기가 쓰는 AI에 맞춰 **`Docs/Collaboration/AI-Setup.md`** 를 따른다.
- 전원: **Kiro** (문서·조율·GitHub 자동화) 설정 필수
- Codex 사용자: **Codex(Cowork)** 설정 — 코드 구현 담당
- Claude 병행 사용자: **Claude** 설정 참고

팀원별 조합은 `Docs/Collaboration/Team-Roster.md` 참고.

---

## 6. 첫 작업 사이클 (한 번 돌려보기)
실제 작업 흐름은 아래와 같다. 상세 프롬프트·명령은 `AI-Setup.md`에 있다.

1. (Kiro/SM) 작업 지시서 + GitHub Issue 생성 — `Docs/Handoffs/task-template.md` 양식
2. (Codex) 지시서 받아 구현 — **시작 전 develop 반영 필수**:

   ```bash
   git checkout dev/<영역>
   git fetch origin
   git merge origin/develop
   ```
3. (Codex) 커밋·push 후 결과 보고서를 Issue 댓글로 — `Docs/Handoffs/result-template.md` 양식
4. (Kiro) 보고 to 실제 코드 교차 검증 후 Issue에 검토 댓글 + `develop` 대상 PR 생성 (담당자가 직접 올려도 된다)
5. (담당자) AGENTS.md 5장의 병합 전 확인(MERGEABLE/CLEAN, 담당 범위, 교차 검증 댓글, 미검증 기재)을 마치고 **자기 PR을 직접 병합**한다. 공통 API·ProjectSettings·Packages 등 SM 승인 대상이면 PR에 SM 승인 댓글을 받은 뒤 병합한다. `main` 병합은 SM만.
6. 병합 후 연결 Issue가 닫혔는지 확인하고 임시 작업 브랜치(`docs/`, `chore/` 등)를 삭제한다. `dev/*`는 유지한다.

---

## 7. 온보딩 완료 체크리스트
- [ ] Git / Git LFS / gh 설치, `git lfs install` 실행
- [ ] `gh auth status`에 `repo` 스코프 확인 (Git push/pull 인증)
- [ ] `GITHUB_MCP_PAT` 환경변수 설정 (Kiro MCP 인증) — 선택: Kiro로 GitHub 자동화할 사람
- [ ] clone + `git lfs pull` 완료, 기본 브랜치 develop 확인
- [ ] Unity 6000.3.18f1로 열림, Force Text / Visible Meta Files 확인, 컴파일 오류 없음
- [ ] `dev/<이름>` 브랜치 생성·push
- [ ] Kiro 연결 (+ Codex/Claude 각자 설정)
- [ ] 첫 작업 사이클 1회 경험 또는 숙지

---

## 8. 자주 막히는 지점
- **웹에서 PR 만들 때 base가 main으로 뜸** to 기본 브랜치가 develop이라 보통 develop으로 뜬다. 그래도 PR 생성 화면에서 base = `develop` 인지 꼭 확인. (main 직접 PR 금지)
- **`gh auth status`에 scope가 none** to 브라우저 Authorize를 끝까지 안 한 것. `gh auth refresh -h github.com -s repo` 다시.
- **Kiro가 파일을 GitHub에 못 올림** to MCP 토큰에 Contents write 권한을 일부러 안 줬다. 파일 커밋·push는 로컬 git으로 한다(정상).
- **LFS 파일이 포인터 텍스트로 보임** to `git lfs pull` 안 한 것. 실행하면 실제 파일을 받는다.
- **.meta 충돌/깨짐** to .meta는 반드시 원본과 함께 이동/커밋. 임의 삭제·재생성 금지 (GUID 보존).
