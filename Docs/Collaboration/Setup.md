# 팀 협업 시작 가이드 (NutNut)

## 1. 사전 준비
- Git 설치 2.x 이상
- Git LFS 설치 후 1회 초기화:

        git lfs install

- Unity Hub에서 Unity 6000.3.18f1 설치

## 2. 저장소 clone

        git clone https://github.com/2026-1-nutnut/NUT_NUT.git
        cd NUT_NUT
        git lfs pull

## 3. Unity로 열기
- Unity Hub 에서 Add 로 NUT_NUT 폴더 선택
- 에디터 버전 6000.3.18f1 URP 로 열기

## 4. 개인 개발 브랜치 만들기
항상 최신 develop 기준으로 자기 브랜치를 만든다.

        git checkout develop
        git pull origin develop
        git checkout -b dev/<이름>

## 5. 개인 PC 인증 / MCP 준비
- Git push/pull 인증: GitHub 계정으로 git 인증 - HTTPS + PAT 또는 SSH.
- GitHub MCP 인증: Kiro의 GitHub MCP 서버용 인증은 개인별로 별도 설정.
  Git 인증과 MCP 인증은 서로 다르므로 둘 다 준비해야 한다.
- Unity MCP - CoplayDev 는 각자 로컬에서 동작한다.

## 6. 작업 후 PR 절차

        git add <파일>
        git commit -m "설명"
        git fetch origin
        git merge origin/develop
        git push -u origin dev/<이름>

- GitHub에서 base = develop 으로 PR 생성 - PR 템플릿 자동 적용.
- 병합 전 확인(AGENTS.md 5장)을 마치고 **담당자가 직접 병합**한다. 공통 API·ProjectSettings·Packages 등 SM 승인 대상이면 PR에 `SM 승인` 댓글을 받은 뒤 병합한다. main 병합은 SM만 수행.
- 병합은 merge commit 방식이다. squash, rebase 병합과 force push는 쓰지 않는다.

## 7. 규칙 요약
- 공통 API / ProjectSettings / 패키지 변경은 SM 합의 후.
- .meta / GUID 보존.
- 검증하지 않은 항목을 완료로 보고하지 않기.
- 자세한 역할은 루트의 AGENTS.md 참고.
