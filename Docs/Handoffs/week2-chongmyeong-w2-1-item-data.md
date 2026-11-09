# 작업 지시서 (Kiro → Codex) — 총명 2주차 W2-1: 아이템 기획과 ItemData 구현

## Issue 번호 / 목표
- Issue: #45
- 목표: 프로토타입에 쓸 **아이템 목록을 기획**하고, 그 기획표대로 `ItemData`(ScriptableObject) 에셋을 만든다. 아이템 관련 작업은 총명이 전담한다.
- 두 부분으로 나뉜다.
  1. **기획(사람이 결정)**: 아이템 기획표 `Docs/Planning/items-v0.1.md`. 내용은 총명이 정하고, 문서 파일의 커밋은 Kiro가 한다.
  2. **구현(Codex)**: 확정된 기획표대로 `Data/Items/`에 `ItemData` 에셋 생성.
- 아이콘 이미지는 **선택사항**이다. 없으면 기존 임시 아이콘(플레이스홀더)을 쓴다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Inventory
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Data/Items/` (**이번 단계에 한해 SM 합의 완료. 신규 에셋 추가만**)
- 문서: `Docs/Planning/items-v0.1.md` (Kiro가 작성·커밋, 총명은 Issue 댓글이나 Kiro 채팅으로 내용 전달)
- 씬·프리팹: 없음

## 관련 API / 선행 작업
- 관련 공통 API (읽기 전용): `Scripts/Core/Items/ItemData.cs`, `ItemCategory.cs`
  - `ItemData` 필드: `id`, `displayName`, `description`(`TextArea`), `category`, `baseValue`(int, ≥0), `weight`(float, ≥0), `openTime`(float, ≥0), `noiseOnPickup`(float, ≥0), `iconSize`(Vector2Int, 각 축 최소 1), `icon`(Sprite)
  - `ItemCategory`: `Food`(식량), `Material`(수리재료), `Luxury`(사치품), `Fun`(쓸모없지만 즐거운 것), `Gear`(장비)
- **`ItemData.cs`와 `ItemCategory.cs`는 수정하지 않는다.** 필드나 분류가 더 필요하면 기획표의 "SM 요청" 절에 적는다(공통 API 변경이라 SM이 결정한다).
- 기존 `TEMP_TestFood`, `TEMP_TestMaterial`, `TEMP_TestLuxury` 에셋은 **삭제·수정하지 않는다.** 씬(Sandbox, 02)과 줍기 확인이 이 에셋을 참조한다.
- 선행 작업(의존): 총명 Step 1 병합 완료. 이 단계는 다른 담당의 진행과 독립이다.

## 구현 범위

### 1부. 기획표 (사람이 결정)
`Docs/Planning/items-v0.1.md`에 아래 열을 가진 표를 만든다. 열은 `ItemData` 필드와 1:1로 대응한다.

| 열 | 설명 |
| --- | --- |
| id | 영문 소문자 `snake_case`, 고유 (예: `acorn`, `gold_watch`) |
| 이름 | `displayName` |
| 분류 | Food / Material / Luxury / Fun / Gear |
| 기본시세 | `baseValue`, 도토리 단위 정수 |
| 무게 | `weight` |
| 개방 시간 | `openTime`, 초 |
| 줍기 소음 | `noiseOnPickup` |
| 크기 | `iconSize`, 가로x세로 칸 수 |
| 설명 | 한 줄 |
| 등장 구역 | 현관·복도 / 부엌 / 거실 / 안방·서재 |

기획 가이드(참고, 결정은 총명):
- 기획서의 설계 원칙은 **"소음이 곧 가격"**이다. 비싼 물건일수록 크고 무겁고 시끄럽게 잡는다.
- 구역별 가치 분포는 기획서의 `현관·복도(안전, 싸구려) → 부엌(중간) → 거실(위험, 비쌈) → 안방·서재(최고, 금고)`를 따른다.
- 분류별 예시는 식량(도토리, 밤, 견과류), 수리 재료(나사, 헝겊, 솜, 못), 사치품(금시계, 반지, 액자), 쓸모없지만 즐거운 것(주크박스, 턴테이블, 미러볼, 깜짝 상자, 게임기)이다.
- 프로토타입 규모로 **수십 개 이내**를 권한다. 정확한 개수와 가격 곡선은 총명이 정한다.
- 월세 목표(기획서: 300 / 800 / 1800, 조정 필요)를 한 번의 약탈 수익과 비교해 가격대를 잡는다.
- 기획표 끝에 아래 두 절을 둔다.
  - **가방 기본 크기 제안**: 아이템 크기(`iconSize`)를 바탕으로 가방 그리드 가로x세로를 제안한다. (가방 크기는 아이템이 정해진 뒤 결정하기로 했다.)
  - **SM 요청**: `ItemData` 필드나 분류 추가가 필요하면 이유와 함께 적는다. 없으면 "없음".

### 2부. 에셋 구현 (Codex, 기획표 확정 후)
- 기획표의 각 행을 `Assets/_Project/Data/Items/Item_<id>.asset`으로 만든다(`ItemData`, 에디터의 Create 메뉴 `NutNut/Item Data`와 같은 방식).
- 필드는 기획표 값 그대로 넣는다. `id`는 전체에서 고유해야 한다. 중복이 있으면 만들지 말고 보고한다.
- `icon`은 비워 두지 않는다. 아이콘 이미지가 있으면 `Assets/_Project/Art/UI/`에 두고 연결하고, 없으면 기존 `TEMP_Test*` 에셋이 쓰는 방식의 임시 아이콘을 쓴다. 이미지 파일 추가는 선택사항이다.
- 에셋 파일명은 `Item_<id>.asset`이다. 새 폴더를 만들면 `.meta`를 포함한다.

### 하지 말아야 할 것 (범위 밖)
- `ItemData.cs`, `ItemCategory.cs` 수정, 필드 추가, 분류 추가 (SM 요청 절에 적는다)
- 기존 `TEMP_Test*` 에셋 삭제·수정
- 아이템 월드 배치, 스폰 테이블, 상점 가격표 (병현), 줍기 소요 시간 조정 (재웅)
- 가방 크기를 코드나 씬에 반영하는 일 (제안만 한다)
- `Scripts/Core/` 수정, `ProjectSettings` / `Packages` 변경

## 완료 기준 / 검증 방법
- 완료 기준:
  1. `Docs/Planning/items-v0.1.md`가 위 열을 모두 가진 표와 "가방 기본 크기 제안", "SM 요청" 절을 포함한다.
  2. 기획표의 모든 행에 대해 `Data/Items/Item_<id>.asset`이 존재하고, 필드 값이 기획표와 일치한다.
  3. 모든 `id`가 고유하다. `iconSize`의 각 축이 1 이상, `baseValue`/`weight`/`openTime`/`noiseOnPickup`이 0 이상이다.
  4. 모든 에셋의 `category`가 5종 중 하나이고, `icon`이 비어 있지 않다.
  5. 기존 `TEMP_Test*` 에셋이 그대로 남아 있다. `ItemData.cs`, `ItemCategory.cs`에 변경이 없다.
  6. 콘솔에 오류와 경고가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 생성된 에셋을 전부 읽어 기획표와 필드 단위로 대조한 결과를 보고서에 붙인다(`id` 중복 검사 포함).
  - 아이템이 `GridInventory`에 들어가는지 확인하는 일은 이 단계에 포함하지 않는다. 필요하면 가방 크기 제안과 함께 "수동 확인 필요"로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- `Data/Items/`에 신규 에셋을 추가하는 것은 이번 단계에 한해 SM 합의 완료로 본다(SM 소유 폴더).
- `ItemData` 필드·분류 변경이 필요하면 기획표의 "SM 요청" 절로 올린다.
- 가방 기본 크기는 이 기획의 결과를 보고 SM이 확정한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 아이콘은 선택사항이다. 이미지가 없으면 임시 아이콘을 쓰고 이름에 TEMP를 표시한다. 이미지를 추가하면 PNG는 Git LFS 대상이다(`.gitattributes` 확인).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
기획표(`Docs/Planning/items-v0.1.md`)가 develop에 병합된 뒤에 실행한다.

```
NutNut 프로젝트 총명 2주차 W2-1(아이템 기획 → ItemData 구현) 작업을 진행해줘. 기획표가 확정된 뒤 2부(에셋 구현)만 수행한다.

[먼저 읽을 것]
- AGENTS.md
- GitHub Issue #45 본문과 최신 댓글
- Docs/Handoffs/week2-chongmyeong-w2-1-item-data.md
- Docs/Planning/items-v0.1.md (확정된 아이템 기획표)
- Assets/_Project/Scripts/Core/Items/ItemData.cs, ItemCategory.cs (읽기 전용)

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Inventory 에서 작업:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- 기획표의 각 행을 Assets/_Project/Data/Items/Item_<id>.asset (ItemData) 으로 생성. 필드는 기획표 값 그대로.
- id 고유성, iconSize 각 축 ≥ 1, baseValue/weight/openTime/noiseOnPickup ≥ 0 검사. 중복 id 가 있으면 만들지 말고 보고.
- icon 은 비우지 않는다. 이미지가 있으면 Art/UI 에 두고 연결, 없으면 TEMP_Test* 에셋과 같은 방식의 임시 아이콘.

[범위 밖]
- ItemData.cs / ItemCategory.cs 수정, 필드·분류 추가 (필요하면 보고서에 적기)
- 기존 TEMP_Test* 에셋 삭제·수정, 월드 배치, 스폰 테이블, 상점 가격표, 가방 크기 반영
- Scripts/Core 수정, ProjectSettings / Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~6 통과 (기획표 대비 필드 일치, id 고유, 값 범위, category·icon, 기존 에셋 유지, 콘솔 깨끗)
- Unity MCP 로 생성된 에셋을 전부 읽어 기획표와 필드 단위로 대조한 결과를 보고서에 첨부. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Inventory 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #45 댓글에 올림. 미검증 항목 명시.
```