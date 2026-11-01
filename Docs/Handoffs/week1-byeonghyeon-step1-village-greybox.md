# 작업 지시서 (Kiro → Codex) — 병현 1주차 Step 1: 마을 그레이박싱

## Issue 번호 / 목표
- Issue: #14
- 목표: 마을 씬(`03_Settlement`)에 상점, 둥지, 집세 납부 지점의 위치와 동선을 그레이박스로 만든다. 상점 로직, UI, 가격은 이후 단계이므로 이 단계에 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week1-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop @ e94a6c9

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Settlement/`(이 단계에서는 스크립트 불필요, 폴더만 필요하면 생성)
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`
- 프리팹: `Assets/_Project/Prefabs/Environment/`

## 관련 API / 선행 작업
- 관련 공통 API: 없음 (이 단계는 Core API를 사용하지 않는다)
- 선행 작업(의존): 없음

## 구현 범위

### 해야 할 것
- `03_Settlement.unity`에 `Settlement_Greybox` 루트를 만들고 아래를 자식으로 둔다.
  - `Ground_TEMP`: 마을 바닥. 대략 30m x 30m. 플레이어가 걸을 수 있게 콜라이더를 둔다.
  - `Shop_TEMP`: 상점 건물 하나. 1주차에는 상점 한 곳만 만든다(판매·구매를 한 곳에서 처리).
  - `Nest_TEMP`: 둥지 건물.
  - `RentPoint_TEMP`: 집세 납부 지점(오브젝트 표시만, 로직 없음).
  - `PlayerSpawn`: 빈 오브젝트. 플레이어가 마을에 도착하는 위치.
- 상호작용 지점: 상점, 둥지, 집세 납부 지점마다 앞에 빈 오브젝트 `InteractPoint_Shop`, `InteractPoint_Nest`, `InteractPoint_Rent`를 두고 `SphereCollider`(Is Trigger, 반지름 1.5)를 붙인다. 다음 단계에서 이 지점으로 상호작용을 연결한다.
- 배치 기준: 모든 지점이 `PlayerSpawn`에서 걸어서 10m 안쪽이고, 서로 시야에서 구분된다. 걷기 속도가 약 3m/s라 마을 한 바퀴가 몇 초 안에 끝나는 규모를 목표로 한다.
- 건물과 큰 구조물은 `Prefabs/Environment/`에 `Shop_TEMP`, `Nest_TEMP` 프리팹으로 만들어 씬에서 인스턴스로 쓴다.
- 씬의 `Main Camera`는 세미탑뷰 레이아웃 확인용으로 위치·회전만 조정한다(대략 위에서 45도 내려다보기). 카메라 스크립트는 재웅 Step 2에서 만들므로 여기서 만들지 않는다.
- 기존 오브젝트(`Directional Light`, `UI_Root`, `ResultRoot_AddRunSummaryHere`)는 **수정·삭제하지 않는다.**

### 하지 말아야 할 것 (범위 밖)
- 상점 로직, 가격, 판매·구매, 집세 로직, UI
- 카메라 스크립트, 플레이어 배치
- 둥지 업그레이드(1주차 제외)
- `Assets/_Project/Scripts/Core/` 수정, ProjectSettings/Packages 변경
- 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  - 씬에 `Ground_TEMP`, `Shop_TEMP`, `Nest_TEMP`, `RentPoint_TEMP`, `PlayerSpawn`, 상호작용 지점 3개가 이름대로 존재한다.
  - 상호작용 지점 3개에 Is Trigger가 켜진 `SphereCollider`가 있다.
  - 건물 프리팹 2개가 `Prefabs/Environment/`에 있고 씬이 이를 인스턴스로 쓴다.
  - 씬을 열고 Play했을 때 콘솔에 오류와 경고가 없다.
  - 기존 오브젝트 3개가 그대로 남아 있다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 씬 계층, 컴포넌트, 콘솔을 확인하고 씬 화면 스크린샷을 보고서에 첨부한다.
  - 거리 기준(`PlayerSpawn`에서 10m 안쪽)은 실제 좌표로 계산해서 보고한다.
  - **CLI 확인만으로 씬 검증을 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음. (`03_Settlement.unity` 소유는 병현으로 가정했다. 이 가정은 로드맵에 적혀 있다.)

## 에셋(모델·텍스처·머티리얼) 처리
- 1차 구현은 Unity 기본 3D 오브젝트(Cube/Plane 등)로 만든다. 실제 모델·텍스처는 나중에 교체.
- 외형(메시/머티리얼)은 로직 GameObject의 **자식 오브젝트**로 분리한다. 로직은 부모, 비주얼은 자식.
- 임시 프리미티브는 이름에 TEMP를 표시한다.
- 머티리얼은 인스펙터에서 교체 가능하게 두고 코드에 하드코딩하지 않는다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 병현 1주차 Step 1(마을 그레이박싱) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #14 본문과 최신 댓글
- Docs/Handoffs/week1-byeonghyeon-step1-village-greybox.md
- Docs/Handoffs/week1-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop

[할 일]
- Assets/_Project/Scenes/03_Settlement.unity 에 Settlement_Greybox 루트를 만들고 Ground_TEMP(약 30x30m, 콜라이더), Shop_TEMP, Nest_TEMP, RentPoint_TEMP, PlayerSpawn 배치.
- 상점·둥지·집세 지점 앞에 InteractPoint_Shop / InteractPoint_Nest / InteractPoint_Rent 빈 오브젝트 + SphereCollider(Is Trigger, 반지름 1.5).
- 모든 지점이 PlayerSpawn 에서 10m 안쪽.
- Shop_TEMP, Nest_TEMP 는 Assets/_Project/Prefabs/Environment/ 프리팹으로 만들고 씬에서 인스턴스로 사용.
- Main Camera 는 세미탑뷰 확인용으로 위치·회전만 조정(스크립트 만들지 않음).

[범위 밖]
- 상점 로직, 가격, 판매·구매, 집세 로직, UI, 카메라 스크립트, 플레이어 배치, 둥지 업그레이드
- 기존 오브젝트(Directional Light, UI_Root, ResultRoot_AddRunSummaryHere) 수정·삭제 금지
- 다른 담당 폴더/씬 수정 금지, Core 읽기만, 문서 파일 커밋 금지
- ProjectSettings / Packages 변경 금지

[완료 기준 / 검증]
- 위 오브젝트가 이름대로 존재, 트리거 콜라이더 3개, 프리팹 2개, Play 시 콘솔 오류·경고 없음
- Unity MCP로 씬 계층·콘솔 확인, 스크린샷 첨부. CLI 확인만으로 씬 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #14 댓글에 올림. 미검증 항목 명시.
```
