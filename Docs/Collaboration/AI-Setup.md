# AI 협업 도구 설정 가이드 (Kiro / Codex / Claude)

아무것도 설치되지 않은 상태에서 Kiro-Codex 협업과 GitHub 자동화를 쓸 수 있을 때까지 처음부터 전부 다룬다.
전원 **Kiro**는 필수. Codex/Claude는 사용자에 따라.

순서: 0 Kiro 설치 to 1 uv 설치 to 2 Unity MCP 설치 to 3 GitHub MCP 설정 to 4 MCP 검증 to 5 Codex to 6 Claude to 7 작업 프로세스

---

## 0. Kiro 설치 (전원 필수)

### 0-1. 다운로드·설치
1. 브라우저로 **https://kiro.dev/downloads** 접속.
2. 자기 OS 빌드를 받는다:
   - Windows: "Download for Windows"
   - macOS: Apple Silicon(M 시리즈) 또는 Intel 중 택1
   - Ubuntu/Linux: "Debian/Ubuntu" 또는 "Universal"
3. 설치:
   - Windows: 받은 설치 파일(.exe) 실행 후 안내대로 설치.
   - macOS: .dmg 열고 Kiro를 Applications로 드래그.
   - Ubuntu: `.deb`이면 `sudo apt install ./<파일명>.deb`, 아니면 Universal(AppImage) 실행 권한 주고 실행.

### 0-2. 로그인
- Kiro 실행 > 로그인 화면에서 **GitHub / Google / AWS Builder ID** 중 하나로 로그인.
- 팀은 GitHub 로그인을 권장(저장소 계정과 일치해 혼동이 적다). AWS 계정은 필요 없다.

### 0-3. 프로젝트 열기
- Kiro > File > Open Folder > clone한 `NUT_NUT` 폴더 선택.
- 좌측에 `.kiro/steering/team-rules.md`가 보이면 팀 규칙(AGENTS.md)이 자동 로드된다.

---

## 1. uv / uvx 설치 (Unity MCP 실행에 필요)
Unity MCP 서버는 Python 런타임 관리자 **uv**(uvx 포함)로 실행된다. 먼저 설치한다.

### Windows (PowerShell)
```powershell
winget install --id=astral-sh.uv -e
# 또는 공식 설치 스크립트:
# powershell -ExecutionPolicy ByPass -c "irm https://astral.sh/uv/install.ps1 | iex"
```
설치 후 새 PowerShell 창에서 확인:
```powershell
uv --version
uvx --version
```

### macOS / Ubuntu (bash/zsh)
```bash
curl -LsSf https://astral.sh/uv/install.sh | sh
# 셸 재시작 또는 source 후:
uv --version
uvx --version
```

> uv가 uvx 경로를 못 찾으면, Unity MCP 설정에서 uvx 실행 파일의 전체 경로를 적어야 한다(예: Windows `C:\Users\<사용자>\.local\bin\uvx.exe`). `where uvx`(Win) / `which uvx`(mac/linux)로 경로 확인.

---

## 2. Unity MCP (CoplayDev) 설치 — Unity 작업 자동화
Kiro(또는 Codex)가 Unity 에디터를 직접 조작하려면 CoplayDev의 "MCP for Unity" 패키지를 Unity 프로젝트에 설치한다.

### 2-1. Unity 패키지 추가
1. Unity에서 `NUT_NUT` 열기 (6000.3.18f1).
2. Window > Package Manager.
3. 좌측 상단 **+** > **Add package from git URL...**
4. 아래 URL 입력 후 Add:

   ```
   https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.3.0
   ```

   (끝의 `#v10.3.0` 태그를 반드시 붙인다. 태그가 없으면 설치 시점의 `main`을 받아 팀원마다 버전이 달라진다. 팀 공통 태그는 SM이 확정해 이 문서에 적고, 태그를 바꿀 때는 아래 3장 설정의 서버 버전(`mcpforunityserver==...`)과 함께 확인한다. openupm 사용자는 `openupm add com.coplaydev.unity-mcp` 도 가능.)

   > 주의: `Packages/manifest.json` 변경은 공통 설정이다. 이 패키지는 각자 로컬에서만 쓰고, `Packages/manifest.json`과 `Packages/packages-lock.json`의 변경을 **커밋하지 않는다**(SM 합의 없이 공통 패키지 추가 금지). 실수로 딸려 들어가지 않도록 `git add .`과 `git commit -a`를 쓰지 말고, 커밋할 파일을 `git add 파일경로`로 하나씩 지정한다. AI에게 커밋을 시킬 때도 이 두 파일을 빼라고 말한다. 팀 공용으로 넣을지는 SM이 결정(현재 결정: 각자 로컬).

### 2-2. 설정 마법사
- 설치 후 Window > **MCP for Unity** > **Configure All Detected Clients** (또는 설정 마법사).
- 마법사가 Python/uv를 점검하고, 감지된 MCP 클라이언트(Kiro 등)를 보여준다. 쓸 클라이언트를 선택하고 Configure.
- Kiro가 목록에 없으면 수동으로 Kiro MCP 설정(아래 3장과 같은 mcp.json)에 unityMCP 항목을 넣는다.

### 2-3. Kiro MCP 설정에 Unity 서버 수동 등록(필요 시)
Kiro의 MCP 설정 파일에 unityMCP가 없다면 추가한다. 설정 파일 위치:
- 사용자 레벨: `~/.kiro/settings/mcp.json`
- 워크스페이스 레벨: `<프로젝트>/.kiro/settings/mcp.json`

예시(기존 서버가 있으면 `mcpServers` 안에 항목만 병합, 다른 서버 지우지 말 것):

```json
{
  "mcpServers": {
    "unityMCP": {
      "command": "uvx",
      "args": ["--from", "mcpforunityserver==10.1.0", "mcp-for-unity", "--transport", "stdio"],
      "type": "stdio",
      "env": {},
      "disabled": false
    }
  }
}
```

> `command`는 uvx 전체 경로로 바꿔야 할 수 있다(위 1장 참고). 버전(`==10.1.0`)은 설치한 Unity 패키지 버전과 맞춘다.

---

## 3. GitHub MCP 설정 (Kiro가 Issue/PR 자동화)
Kiro가 GitHub Issue·PR·파일 읽기를 하려면 GitHub 공식 원격 MCP 서버 + fine-grained PAT가 필요하다.

### 3-1. fine-grained PAT 발급 (본인 GitHub)
1. GitHub > 우측 프로필 > **Settings** > 좌측 맨 아래 **Developer settings**
2. **Personal access tokens > Fine-grained tokens** > **Generate new token**
3. **Resource owner**: 조직 **`2026-1-nutnut`** 선택 (개인 계정 아님). 조직이 PAT 승인제면 관리자(SM) 승인 필요.
4. **Repository access**: Only select repositories > **NUT_NUT**
5. **Permissions** (최소 권한, 나머지는 No access):
   - Contents: **Read-only**
   - Metadata: **Read-only** (필수, 자동 포함)
   - Issues: **Read and write**
   - Pull requests: **Read and write**
   - (Administration 권한은 주지 않는다 — 저장소 관리 금지)
6. Generate 후 토큰 값(`github_pat_...`) 복사. **이 값은 채팅/파일/저장소에 쓰지 않는다.**

### 3-2. 토큰을 환경변수로 주입
OS별 방법은 `OS-Setup.md`의 환경변수 섹션 참고. 요약:
- Windows PowerShell:
  ```powershell
  [Environment]::SetEnvironmentVariable("GITHUB_MCP_PAT", "<발급받은_PAT>", "User")
  ```
- macOS zsh: `echo 'export GITHUB_MCP_PAT="<PAT>"' >> ~/.zshrc; source ~/.zshrc`
- Ubuntu bash: `echo 'export GITHUB_MCP_PAT="<PAT>"' >> ~/.bashrc; source ~/.bashrc`

설정 후 **Kiro 재시작**(환경변수 반영).

### 3-3. Kiro MCP 설정에 github 서버 등록
`~/.kiro/settings/mcp.json`의 `mcpServers`에 아래를 병합(기존 unityMCP 등은 유지):

```json
{
  "mcpServers": {
    "github": {
      "url": "https://api.githubcopilot.com/mcp/",
      "headers": { "Authorization": "Bearer ${GITHUB_MCP_PAT}" },
      "disabled": false
    }
  }
}
```

- 수정 후 Kiro 재시작하거나, Kiro의 MCP Server 뷰에서 `github` 서버 Reconnect.

---

## 4. MCP 연결 검증 (Kiro에게 시킴)
설정이 끝나면 Kiro 채팅에 아래를 그대로 입력해 **실제 도구로** 검증한다. (CLI 성공을 MCP 성공으로 보지 않음)

```
GitHub MCP 연결을 실제 도구로 검증해줘. 로그인 계정 / 저장소 2026-1-nutnut/NUT_NUT 접근 / README 읽기 / Issue 목록 / PR 목록을 확인하고, 각각 성공·실패를 알려줘.
```

Unity MCP도 확인하려면:

```
Unity MCP가 연결됐는지 확인해줘. 에디터 상태(컴파일 여부, ready 여부)를 조회해서 알려줘.
```

---

## 5. Codex(Cowork) 설정 — 코드 구현 담당 (조윤주, 이영욱, 이총명)
Codex는 Assets/Scripts 등 **코드·Unity 작업**을 맡는다. 문서 커밋은 하지 않는다(문서는 Kiro).

### 5-1. Codex가 GitHub Issue 댓글을 달 수 있게 (필수)
Codex는 완료 보고를 담당 Issue 댓글로 올린다. Codex가 도는 환경에서 `gh`가 되는지 확인:

```bash
gh --version
gh auth status            # Token scopes에 repo 있어야 함
gh repo view 2026-1-nutnut/NUT_NUT
```

안 되면 설정:

```bash
gh auth login             # HTTPS + 브라우저 Authorize까지
# 로그인됐지만 repo 스코프 없으면:
gh auth refresh -h github.com -s repo
```

### 5-2. 작업 시작 전 (항상)
```bash
git checkout dev/<영역>
git fetch origin
git merge origin/develop
```

### 5-3. 완료 후 보고 (Issue 댓글)
`Docs/Handoffs/result-template.md` 양식으로 report.md를 작성한 뒤:

```bash
gh issue comment <이슈번호> --repo 2026-1-nutnut/NUT_NUT --body-file report.md
gh issue view <이슈번호> --repo 2026-1-nutnut/NUT_NUT --comments   # 확인
```

- report.md는 임시 파일. git에 커밋하지 않는다.
- Issue 댓글을 직접 못 달면 보고 텍스트를 SM/Kiro에게 넘기고, Kiro가 대신 올린다.
- 자세한 내용: `Docs/Handoffs/codex-github-setup.md`

### 5-4. Codex 복사용 프롬프트
작업 지시서(`Docs/Handoffs/task-template.md`)의 "Codex 복사용 프롬프트" 블록을 그대로 Codex에 붙여넣는다. 예:

```
NutNut 프로젝트 <영역> 작업을 진행해줘.
[먼저 읽을 것] AGENTS.md / Issue #<번호> 본문·최신 댓글 / 지시서 / 관련 API
[작업 브랜치] dev/<영역> 에서 시작 전 develop 반영(fetch+merge)
[할 일] (구현 범위)
[범위 밖] 다른 담당 폴더/씬 수정 금지, 문서 커밋 금지
[완료/검증] 실제 에디터/테스트로 검증. CLI 컴파일만으로 동작 검증 보고 금지.
[커밋/보고] dev/<영역> 커밋·push 후 result-template 양식 보고서를 Issue #<번호> 댓글에.
```

---

## 6. Claude 병행 설정 (조윤주, 병현)
Claude를 코드 보조로 쓰는 경우에도 **역할·규칙은 동일**하다.
- 작업 시작 전 `AGENTS.md`와 담당 Issue를 먼저 읽게 한다.
- 담당 범위(폴더/씬) 밖 수정 금지, 문서 커밋 금지(문서는 Kiro), 공통 변경은 SM 합의.
- 완료 시 result-template 양식으로 보고 → Issue 댓글(직접 못 달면 Kiro가 대신).
- Claude에게 붙여넣는 지시도 5-4의 Codex 복사용 프롬프트와 같은 틀을 쓴다(도구명만 다를 뿐 규칙은 공통).
- Claude로 GitHub/Unity를 자동화하려면 해당 클라이언트의 MCP 설정에 위 3장(github)·2장(unityMCP)과 같은 서버를 등록한다. 토큰은 동일하게 환경변수로.

> 요점: 어떤 AI를 쓰든 "Kiro=문서·조율, 코드 AI=구현, 담당자=PR·병합, SM=결정·공통 승인·main" 경계와 develop 경유 PR 규칙은 바뀌지 않는다.

---

## 7. 작업 프로세스 요약 (한 사이클)
1. (Kiro/SM) 지시서 + Issue 생성 — task-template
2. (Codex/Claude) develop 반영 후 구현 → dev 브랜치 커밋·push
3. (Codex/Claude) result-template 보고서를 Issue 댓글로
4. (Kiro) 보고 ↔ 실제 코드 교차 검증 → **Issue에 검토 완료 댓글** → develop 대상 PR 생성(담당자가 직접 올려도 됨)
5. (담당자) 병합 전 확인(AGENTS.md 5장) 후 **자기 PR을 직접 병합**. SM 승인 대상 변경은 `SM 승인` 댓글 후 병합. main 병합은 SM만.

막히면 `Onboarding.md`의 "자주 막히는 지점" 참고.
