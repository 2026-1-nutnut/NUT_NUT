# Codex GitHub Issue 댓글 설정 지시서

목적: Codex가 작업 완료 후 결과 보고서를 담당 Issue 댓글에 올릴 수 있도록, GitHub 접근 수단을 확인하고 없으면 설정한다.

## 1. 먼저 확인 (환경 점검)
아래를 순서대로 실행해 Issue 댓글을 달 수 있는지 확인한다.

- GitHub CLI 설치/로그인 확인:

        gh --version
        gh auth status

- repo 스코프가 있는지 확인(Token scopes에 repo 포함). 없으면 아래 2번.
- 저장소 접근 확인:

        gh repo view 2026-1-nutnut/NUT_NUT

## 2. 안 되어 있으면 설정
- gh 미설치 시 설치(Windows 예):

        winget install --id GitHub.cli --silent --accept-source-agreements --accept-package-agreements

- 로그인(브라우저, repo 스코프 필요):

        gh auth login
        # GitHub.com > HTTPS > Git 자격증명 Yes > 브라우저 로그인 > Authorize

- 이미 로그인됐지만 repo 스코프가 없으면:

        gh auth refresh -h github.com -s repo
## 3. Issue 댓글 달기 (보고 방식)
작업 완료 후 result-template.md 양식으로 정리한 보고서를 담당 Issue에 댓글로 올린다.

- 파일로 작성 후 올리기(권장, 긴 본문 안전):

        gh issue comment <이슈번호> --repo 2026-1-nutnut/NUT_NUT --body-file report.md

- 짧으면 인라인:

        gh issue comment <이슈번호> --repo 2026-1-nutnut/NUT_NUT --body "보고 내용"

- 올린 뒤 실제로 달렸는지 확인:

        gh issue view <이슈번호> --repo 2026-1-nutnut/NUT_NUT --comments

주의: 보고서 report.md는 임시 파일이다. git에 커밋하지 않는다(문서 커밋은 Kiro). 올린 뒤 삭제해도 된다.

## 4. 권한이 없거나 설정 불가하면 (폴백)
- gh 설정이 불가능한 환경이면, 보고서 내용을 텍스트로 Kiro/SM에게 전달한다.
- Kiro가 대신 해당 Issue 댓글로 보고서를 올린다.

## 5. 결과 보고(이 설정 작업 자체)
- gh 사용 가능 여부(됨/안됨), 로그인 계정, repo 스코프 유무를 한 줄로 보고한다.
- 실제로 테스트 댓글을 달아 확인했으면 그 사실과 확인 방법을 적는다.
