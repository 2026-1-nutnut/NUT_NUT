# 팀원 환경·담당 요약

각자 자기 행의 OS/AI에 맞는 가이드 섹션을 따른다. 전원 **Kiro** 필수.

| 팀원 | OS | 쓰는 AI | 따라야 할 가이드 |
| --- | --- | --- | --- |
| 조윤주 | Windows | Kiro + Codex (Claude 병행) | OS-Setup A · AI-Setup 0~5 (+6 Claude) |
| 이영욱 | macOS + Windows | Kiro + Codex | OS-Setup A·B 둘 다(머신별) · AI-Setup 0~5 |
| 이총명 | Windows (Ubuntu 가능) | Kiro + Codex | OS-Setup A(기본)·C(선택) · AI-Setup 0~5 |
| 병현 | Windows | Kiro + Claude | OS-Setup A · AI-Setup 0~4, 6 |

## 메모
- 이영욱: Windows와 macOS를 병행하면 각 머신에서 `git lfs install`, `gh auth login`, `GITHUB_MCP_PAT` 설정을 **각각** 해야 한다. OS-Setup B-4 참고.
- 이총명: 팀 표준은 Windows다. Ubuntu는 보조로 쓰고 씬/프리팹 등 바이너리 작업의 최종 확인은 Windows에서. OS-Setup C-2 참고.
- 조윤주·병현: Claude를 쓰더라도 역할·규칙(담당 범위, 문서 커밋 금지, develop 경유 PR)은 Codex와 동일. AI-Setup 6장.

## 공통 역할 (재확인)
- Kiro = 문서·조율·GitHub 자동화 (PR 생성, 담당자가 요청한 PR만 대신 병합)
- Codex / Claude = 코드·Unity 구현 (문서 커밋 안 함)
- 각 담당자 = 자기 PR 생성·병합 (develop 대상, 병합 전 확인은 AGENTS.md 5장)
- SM = 결정·공통 변경 승인·main 반영
- 자세한 규칙: 루트 `AGENTS.md`
