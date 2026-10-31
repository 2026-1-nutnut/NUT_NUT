# OS별 설치·설정 가이드

자기 OS 섹션만 따라 하면 된다. 설치 후 공통 확인은 `git --version`, `git lfs version`, `gh --version`.

---

## A. Windows (조윤주, 이영욱, 이총명, 병현)

### A-1. 설치 (PowerShell, winget 사용)
PowerShell을 열고 아래를 실행한다. (winget은 Windows 10/11 기본 제공)

```powershell
winget install --id Git.Git -e --accept-source-agreements --accept-package-agreements
winget install --id GitHub.GitLFS -e --accept-source-agreements --accept-package-agreements
winget install --id GitHub.cli -e --accept-source-agreements --accept-package-agreements
winget install --id Unity.UnityHub -e --accept-source-agreements --accept-package-agreements
```

설치 후 **PowerShell 창을 닫고 새로 연다** (PATH 갱신). 그다음 확인:

```powershell
git --version
git lfs version
gh --version
git lfs install
```

### A-2. Unity 에디터 설치
- Unity Hub 실행 > Installs > Install Editor > **6000.3.18f1** 선택
- 목록에 없으면 Hub의 "Install Editor" > "Archive" 또는 Unity 다운로드 아카이브에서 6000.3.18f1 설치
- 모듈: 기본(Windows Build Support) 포함

### A-3. 환경변수(PATH/토큰) 설정 — PowerShell
GITHUB_MCP_PAT(Kiro MCP용)는 User 범위 환경변수로 넣는다.

> `<발급받은_PAT>` 자리에 넣을 값은 **GitHub에서 본인이 발급하는 fine-grained PAT**다. 발급 절차는 `AI-Setup.md` 3-1장 참고. 토큰은 **생성 직후 화면에 딱 한 번만** 표시되므로(`github_pat_...`) 그때 복사해 둔다. 창을 닫으면 다시 볼 수 없고, 못 봤으면 재발급한다. 이 값은 채팅/파일/저장소에 쓰지 않는다.

`<발급받은_PAT>` 자리에 실제 값을 넣어 **본인이 직접** 실행한다:

```powershell
[Environment]::SetEnvironmentVariable("GITHUB_MCP_PAT", "<발급받은_PAT>", "User")
```

설정 후 Kiro(및 터미널)를 재시작해야 반영된다. 값 노출 없이 설정 여부만 확인:

```powershell
if ($env:GITHUB_MCP_PAT) { "SET (len=" + $env:GITHUB_MCP_PAT.Length + ")" } else { "NOT SET" }
```

### A-4. 참고
- 경로에 공백/한글이 없는 폴더에 clone 권장 (예: `C:\dev\NUT_NUT`).
- 명령 구분자는 `;` (PowerShell). `&&`는 쓰지 않는다.

---

## B. macOS (이영욱 — Windows와 병행)

### B-1. 설치 (Homebrew 사용)
Homebrew가 없으면 먼저 설치: https://brew.sh 의 설치 한 줄을 실행한다. 그다음:

```bash
brew install git
brew install git-lfs
brew install gh
brew install --cask unity-hub
git lfs install
```

확인:

```bash
git --version
git lfs version
gh --version
```

### B-2. Unity 에디터 설치
- Unity Hub > Installs > Install Editor > **6000.3.18f1**
- Apple Silicon(M 시리즈)이면 Silicon용, Intel Mac이면 Intel용 에디터 선택
- 모듈: Mac Build Support 기본 포함

### B-3. 환경변수(토큰) 설정 — zsh
기본 셸이 zsh다. `~/.zshrc`에 추가하고 반영한다. `<발급받은_PAT>` 값은 `AI-Setup.md` 3-1에서 발급한 fine-grained PAT이며, 생성 직후 1회만 표시되니 그때 복사해 둔다:

```bash
echo 'export GITHUB_MCP_PAT="<발급받은_PAT>"' >> ~/.zshrc
source ~/.zshrc
```

설정 여부만 확인(값 노출 없이):

```bash
[ -n "$GITHUB_MCP_PAT" ] && echo "SET (len=${#GITHUB_MCP_PAT})" || echo "NOT SET"
```

Kiro는 재시작해야 환경변수를 읽는다.

### B-4. Windows와 macOS 병행 시 주의
- 두 OS에서 같은 저장소를 쓰면 줄바꿈(LF/CRLF)은 `.gitattributes`가 텍스트 자산을 `eol=lf`로 통일하므로 문제없다.
- 각 OS에서 각각 `git lfs install`, `gh auth login`, `GITHUB_MCP_PAT` 설정을 **따로** 해야 한다(머신별 설정).

---

## C. Ubuntu / Linux (이총명 — 선택)

### C-1. 설치 (apt + gh 공식 저장소)
```bash
sudo apt update
sudo apt install -y git
# Git LFS
curl -s https://packagecloud.io/install/repositories/github/git-lfs/script.deb.sh | sudo bash
sudo apt install -y git-lfs
git lfs install
# GitHub CLI (공식 apt 저장소)
sudo mkdir -p -m 755 /etc/apt/keyrings
wget -qO- https://cli.github.com/packages/githubcli-archive-keyring.gpg | sudo tee /etc/apt/keyrings/githubcli-archive-keyring.gpg > /dev/null
sudo chmod go+r /etc/apt/keyrings/githubcli-archive-keyring.gpg
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/githubcli-archive-keyring.gpg] https://cli.github.com/packages stable main" | sudo tee /etc/apt/sources.list.d/github-cli.list > /dev/null
sudo apt update
sudo apt install -y gh
```

확인:

```bash
git --version
git lfs version
gh --version
```

### C-2. Unity 에디터 설치
- Unity Hub(Linux): https://unity.com/download 에서 Linux용 Hub(AppImage/deb) 설치
- Hub > Installs > **6000.3.18f1** 설치. 리눅스는 특정 버전이 Hub 목록에 없을 수 있으니 Unity 다운로드 아카이브의 Linux 링크로 설치
- 주의: 팀 표준은 Windows다. Ubuntu는 보조 환경으로 쓰고, 씬/프리팹 등 바이너리 작업은 가능하면 Windows에서 최종 확인한다.

### C-3. 환경변수(토큰) 설정 — bash
`<발급받은_PAT>` 값은 `AI-Setup.md` 3-1에서 발급한 fine-grained PAT이며, 생성 직후 1회만 표시되니 그때 복사해 둔다.

```bash
echo 'export GITHUB_MCP_PAT="<발급받은_PAT>"' >> ~/.bashrc
source ~/.bashrc
[ -n "$GITHUB_MCP_PAT" ] && echo "SET (len=${#GITHUB_MCP_PAT})" || echo "NOT SET"
```

---

## 공통: 인증 (OS 무관)
설치가 끝나면 OS와 무관하게 아래로 GitHub 인증을 한다 (Onboarding.md 1장과 동일).

```bash
gh auth login        # HTTPS + 브라우저 Authorize까지 완료
gh auth status       # Token scopes에 repo 확인
git lfs install
```
