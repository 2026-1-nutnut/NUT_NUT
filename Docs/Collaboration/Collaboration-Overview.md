# NutNut 협업 환경·프로세스 종합 (PPT 기반 문서)

각 "##" 섹션은 PPT 한 슬라이드 단위를 염두에 두고 작성했다.

---

## S1. 개요
- 프로젝트: NutNut — Unity 6000.3.18f1 / URP, PC 싱글플레이 프로토타입
- 게임: 겨울잠을 앞둔 다람쥐가 가정집을 약탈하고 둥지를 고쳐 월세를 내는 루프 게임
- 협업 주체: Kiro(AI), Codex(AI), SM(사람)
- 목표: 세 주체가 역할을 나눠, 문서·규칙·브랜치 기반으로 안전하게 병렬 개발
- 저장소: GitHub Private, 브랜치 전략 + MCP 연동으로 운영

---

## S2. 협업 주체 한눈에
| 주체 | 정체 | 핵심 역할 |
| --- | --- | --- |
| 담당자 | 사람 | 담당 영역 작업 지시, PR 직접 생성·병합, Issue 마감 |
| Kiro | AI (문서·조율) | 문서 작성, 지시서 작성, 결과 검증, Issue/PR 생성 |
| Codex | AI (구현) | 기능 코드·Unity 작업, 검증, 커밋·push, Issue 댓글 보고 |
| SM | 사람 | 기획·공통 API 결정, 공통 변경 PR 승인, main 반영, 전체 통합 |

핵심 경계: Kiro는 문서, Codex는 코드. develop 병합은 담당자가 직접, main 병합은 SM만. 공통 변경은 SM 승인 후 병합.

---

## S3. 전체 작업 흐름 (한 사이클)
1. SM·기획자가 목표 범위 결정
2. Kiro가 작업 지시서 작성 + Issue 생성
3. Codex가 지시서대로 구현 (시작 전 develop 반영)
4. Codex가 커밋·push + Issue 댓글로 결과 보고
5. Kiro가 보고·실제 코드 교차 검증
6. 담당자(또는 Kiro가 대신)가 develop 대상 PR 생성
7. 담당자가 병합 전 확인을 마치고 직접 병합, Issue 마감 (SM 승인 대상 변경은 승인 후 병합)
8. (전체 검증 후) SM만 main 반영

→ 2~7을 각 작업마다 반복. 영역을 폴더 분리로 병렬 진행.
---

## S4. 협업 전 환경설정 (1회)
- Git / Git LFS / GitHub CLI 설치·인증
- Git 저장소 초기화(main 기준), 중첩 저장소·잘못된 origin 금지
- .gitignore: Unity 공식 템플릿 + 시크릿 제외 + .kiro 공유/개인 분리
- .gitattributes + Git LFS: 대형 바이너리(psd/fbx/wav/mp4/pdf 등)만 LFS, 작은 파일·텍스트는 제외
- Unity 설정: Force Text 직렬화 + Visible Meta Files (병합 가능하게)
- GitHub Private 저장소 연결, 초기 커밋·push

---

## S5. 브랜치 전략
| 브랜치 | 용도 | 반영 권한 |
| --- | --- | --- |
| main | 최종 안정화 | SM만 |
| develop | 기능 통합·테스트 | 담당자가 PR로 직접 병합 (공통 변경은 SM 승인) |
| dev/<이름> | 개인 개발 | 본인 |

- 흐름: dev 작업 → 커밋 → origin/develop 반영 → 충돌·검증 → develop 대상 PR → 담당자가 직접 병합
- 기본 브랜치를 develop으로 설정(웹 PR 실수 방지)
- 브랜치 보호: Free+Private는 미지원 → 규칙으로 수동 운영(직접 push/force push/삭제 금지)
- 팀 작업 브랜치: dev/InGame, dev/Inventory, dev/Nest, dev/Design, dev/SoundEffect, dev/SM

---

## S6. GitHub MCP 연동 (Kiro)
- GitHub 공식 원격 MCP 서버(Streamable HTTP) 사용
- 인증: fine-grained PAT를 환경변수(GITHUB_MCP_PAT)로 주입 — 파일/저장소에 토큰 미기록
- 권한 최소화: 저장소·코드 읽기 / Issue R·W / PR R·W (저장소 관리 권한 제외)
- Git push/pull 인증과 MCP 인증은 별개 — 둘 다 준비
- 실제 MCP 도구로 검증(로그인·저장소·파일 읽기·Issue·PR·쓰기). CLI 성공을 MCP 검증으로 보고 금지

---

## S7. 역할 상세
### Kiro (문서·조율)
- AGENTS.md·Issue·관련 PR/API 확인
- Codex 작업 지시서 작성(task-template)
- Codex 결과와 검증 근거 확인
- 문서(Docs/API/지시서/AGENTS/README/스티어링) 직접 작성·커밋·push·PR
- main/develop 직접 push 안 함. PR 병합은 담당자가 하고, 담당자가 명시적으로 요청한 PR만 대신 병합

### Codex (구현)
- 지시서와 실제 프로젝트 비교·보완
- 기능 코드(Assets/Scripts)·Unity MCP 작업
- 기능 검증, 브랜치 최신화, 커밋·push
- 완료 시 result-template 보고서를 담당 Issue 댓글에 올림
- 문서 파일 커밋 안 함

### 담당자 (사람)
- 담당 Issue·범위 확인, Codex·Kiro에게 작업 지시
- develop 대상 PR 직접 생성, 병합 전 확인 후 직접 병합
- 병합 후 Issue 마감, 임시 작업 브랜치 정리

### SM (사람)
- 기획·공통 API·ProjectSettings 변경 결정
- SM 승인 대상 변경의 PR 승인, main 반영
- 씬 통합(상시 서비스 구성, 씬 로더)·전체 게임 확인

---

## S8. 공통 운영 규칙 (AGENTS.md)
- 작업 시작 전: 담당 Issue 본문·최신 댓글, 관련 API/PR 확인 + 최신 origin/develop 반영
- 담당 폴더/씬/프리팹 범위 안에서만 작업. 담당 외 파일 수정·삭제 금지
- 공통 API·ProjectSettings·패키지 버전 변경은 SM 합의 후
- .meta·GUID 보존
- 보고: 검증 안 한 항목을 완료로 보고 금지, CLI 확인을 실제 동작 검증으로 보고 금지
- Steering(team-rules.md, inclusion: always)이 AGENTS.md를 자동 로드 → Kiro가 매 작업에 규칙 적용

---

## S9. 에셋·UI 처리 원칙 (교체 용이)
- 1차는 Unity 기본 3D 프리미티브 / 기본 Canvas UI로 틀만
- 외형(메시/머티리얼/아이콘)은 자식 또는 교체 가능한 필드로 분리, 로직은 직접 의존 금지
- 임시 오브젝트는 이름에 TEMP 표기
- 실제 모델·이미지·애니메이션은 나중에 끼우기만 하면 되게
- 대형 에셋은 LFS 규칙 확인 후 별도 작업

---

## S10. 핸드오프 & 템플릿 (문서 자산)
| 문서 | 용도 |
| --- | --- |
| AGENTS.md | 공통 운영 규칙·역할 원문 |
| .kiro/steering/team-rules.md | Kiro가 AGENTS.md를 항상 자동 로드 |
| Docs/Handoffs/task-template.md | Kiro to Codex 작업 지시서 양식 (+ 복사용 프롬프트) |
| Docs/Handoffs/result-template.md | Codex to Kiro 결과 보고 양식 |
| Docs/Handoffs/codex-github-setup.md | Codex가 Issue 댓글을 달 수 있게 하는 설정 가이드 |
| .github/ISSUE_TEMPLATE, PULL_REQUEST_TEMPLATE | Issue·PR 품질 일관화 |
| Docs/Collaboration/Setup.md | 신규 팀원 시작 절차 |

- 지시서에는 "Codex 복사용 프롬프트" 섹션을 함께 둬 바로 붙여넣기 가능

---

## S11. 지시서 구성 (task-template)
- Issue 번호 / 목표
- 작업 브랜치 / 기준 커밋 (시작 전 develop 반영)
- 수정 가능한 범위 (폴더·씬·프리팹)
- 관련 API / 선행 작업
- 구현 범위 (할 것 / 범위 밖)
- 완료 기준 / 검증 방법
- 에셋 처리 (프리미티브 우선·교체 용이)
- SM 결정 필요 항목
- Codex 복사용 프롬프트

---

## S12. 결과 보고 (result-template)
- 연결 Issue
- 구현 내용 / 변경 파일
- 검증 방법과 실제 결과
- 미검증 / 미완료 항목
- 외부 연결 참조
- 커밋 / push 브랜치
- 남은 문제
→ 담당 Issue 댓글로 자동 보고. Kiro가 이 보고 + 실제 코드 교차 검증 후 PR.

---

## S13. 영역 분담 (계획)
- 공통 타입·코어: Common/Core 폴더, SM 승인 후 반영
- 씬·영역 병렬 진행: InGame(이동·대시·점프·벽타기), Inventory(볼주머니·가방·무게), Nest(상점·창고·업그레이드·월세)
- 추가 영역: Design(레벨·그레이박스), SoundEffect(BGM·SFX)
- 각 영역 Codex 보고 → Kiro 교차 검증(파일 범위·테스트 통과) → PR → 담당자 병합 → Issue 마감
- 폴더 분리로 충돌 최소화

---

## S14. 핵심 원칙 요약
- 역할 분리: Kiro=문서, Codex=코드, 담당자=PR·병합, SM=결정·공통 승인·main
- 범위 분리: 담당 폴더·씬만. 공통은 SM 합의
- 검증 우선: 보고만 믿지 않고 실제 코드·테스트 교차 확인. 미검증은 미검증으로
- 안전한 Git: develop 경유 PR(담당자 병합), main은 SM만, 병합 조건은 AGENTS.md 5장, 토큰은 환경변수·최소 권한
- 교체 용이: 프리미티브/기본 UI로 틀 먼저, 실제 에셋은 나중에
