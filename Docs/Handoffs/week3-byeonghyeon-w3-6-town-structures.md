# 작업 지시서 (Kiro → Codex) — 병현 3주차 W3-6: 마을 구조물 1차 배치, 표지판 교체, 둥지·대화 상호작용 지점

## Issue 번호 / 목표
- Issue: #128
- 목표: `03_Settlement`의 큰나무집 주변에 **청설모집, 보조집 2채, 상점(비버집)** 을 배치하고, 이정표(`RaidSignpost_TEMP`)의 모양을 **표지판 모델**로 바꾼다. 상호작용 지점은 다음처럼 정리한다.
  - **Nest**(둥지) → 표시 글자를 **"들어가기"** 로 바꾸고, 큰나무집에서 **가장 아래에 있는 집의 문 근처**에서 상호작용되게 옮긴다.
  - **Rent** → 청설모집 앞에 **캡슐 하나**를 만들고 표시 글자를 **"대화"** 로 바꾼다. 상호작용 내용은 아직 정하지 않았다(나중에 정한다). 지금은 눌러도 로그만 남는 임시 지점이다.
  - 구조물이 없는데도 **"Nest", "Rent" 글자가 예전 위치에 떠 있고 상호작용도 되는 문제**의 원인을 찾아 정리한다.
- 병현 집 안쪽과 이웃집 구성, 나머지 구조물(집1·2, 굴집, 다람쥐집, 발코니 등)은 **이번 범위가 아니다**(다음 차시).
- 선행: W3-3(#78, 큰나무집 배치·다람쥐 적용, 병합됨), W3-5(#124, 병합됨). 씬(`03_Settlement.unity`)은 같은 `dev/Nest`에서 순서대로 한다.

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/Nest
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 씬: `Assets/_Project/Scenes/03_Settlement.unity`(구조물 인스턴스 배치, 이정표 모양 교체, 상호작용 지점 이동·글자 변경, 캡슐 추가). **기존 그레이박스(`Greybox_Parked_TEMP`)는 삭제하지 않는다.**
- 에셋·프리팹: `Assets/_Project/Art/Props/Town/`(표지판 모델·텍스처·머티리얼), `Assets/_Project/Prefabs/Environment/Town/`(`PF_Town_Signpost_01`). 청설모집, 보조집, 상점 프리팹(`PF_Town_RedSquirrelHouse_01`, `PF_Town_Annex_01`, `PF_Town_Shop_01`)은 이미 있다.
- 코드: `Assets/_Project/Scripts/Settlement/` 아래(필요한 최소 변경). 총명·재웅 영역, `Scripts/Core/`, `ProjectSettings`, `Packages`는 수정하지 않는다.

## 관련 API / 선행 작업
- `TownInteractable`(`Scripts/Settlement/Town/`)의 `label` 문자열이 화면 안내(`[E] 글자`)에 쓰인다. 코드에서 `label`로 분기하는 곳은 없어서 글자를 바꿔도 동작은 그대로다(확인함).
- 씬의 `TownInteractable` 라벨: `Rent`, `Exit`, `Renovate`, `Shop`, `Sleep`, `Nest`, `Raid`, `Storage`.
- 상호작용 지점 현재 위치(씬 값): `InteractPoint_Nest`(-5,0,17), `InteractPoint_Shop`(5,0,17), `InteractPoint_Rent`(0,0,16.5)는 `Settlement_Greybox` 아래에 있고 `Greybox_Parked_TEMP`(-120,0,0)로 옮겨져 있다. 이정표 `RaidSignpost_TEMP`는 (-4,0,-2), `InteractPoint_Signpost`는 (-4,0,-3), `NestReturnPoint`는 (-5,0,14)다. 큰나무집(`BigTreeHouse`)은 (0,0,30)이다.
- 에셋 이름 규칙: `Docs/Handoffs/week3-dev-roadmap.md`와 #78의 폴더·이름 규칙을 따른다.

## 구현 범위

### 해야 할 것

#### 1. 표지판 에셋 반영 (병현이 파일을 올린 뒤)
- 바탕화면의 `표지판` 폴더 파일을 병현이 아래 이름으로 정리해 `Art/Props/Town/`에 올린다(Codex가 올릴 필요 없음).
  - 모델 `Models/prop_town_signpost_01.fbx`, 텍스처 `Textures/T_prop_town_signpost_01_BaseColor.png`
  - 머티리얼 `Materials/M_prop_town_signpost_01.mat`(URP Lit, Base Map에 위 텍스처), 프리팹 `Prefabs/Environment/Town/PF_Town_Signpost_01.prefab`
- 모델 FBX 안에 `Camera`, `Light` 오브젝트가 들어 있다. 임포트에서 카메라·조명 가져오기를 끈다. FBX 안 텍스처 참조(`표지판_texture.png`)는 옛 이름이므로 머티리얼을 직접 지정한다. 크기는 다람쥐 키 기준(문 = 키 × 1.5)에 맞춰 **FBX `Scale Factor`** 로 정하고 프리팹·씬 스케일은 1로 둔다. 정한 높이(m)를 보고한다.
- FBX는 `Read/Write`를 켜지 않는다(이 에셋은 NavMesh에 쓰지 않는다).

#### 2. 이정표 모양 교체
- `RaidSignpost_TEMP`의 임시 모양(`Visual_Post_TEMP`, `Visual_Board_TEMP`)을 `PF_Town_Signpost_01`로 바꾼다. **이정표 기능(`RaidSignpostController`, `InteractPoint_Signpost`, 반경, 출발 연결)은 그대로 유지**한다. 위치는 지금 위치에서 시작하고 병현이 조정한다.
- 교체 전후로 이정표에서 [E]가 뜨고 지역 선택 → 출발 → 약탈 씬 진입이 그대로 동작한다.

#### 3. 구조물 배치 (큰나무집 기준, 화면은 쿼터뷰 카메라 기준 좌/우)
| 구조물 | 프리팹 | 위치(대략) |
|---|---|---|
| 청설모집 | `PF_Town_RedSquirrelHouse_01` | 큰나무집의 **왼쪽** |
| 보조집 ① | `PF_Town_Annex_01` | 큰나무집의 **오른쪽** |
| 보조집 ② | `PF_Town_Annex_01` | **청설모집 앞** |
| 상점(비버집) | `PF_Town_Shop_01` | **오른쪽 보조집(①) 앞** |
- 서로 **겹치지 않게** 대략 배치만 하고, **세부 위치·방향 조정은 병현이 직접 한다.** 배치한 오브젝트 이름과 월드 좌표를 보고한다.
- "앞"은 쿼터뷰 카메라에서 보이는 정면 방향이다. 방향을 어떻게 잡았는지(월드 축 기준)를 보고서에 적는다.
- 건물 충돌체는 W3-3에서 정한 대로 **메시 콜라이더**(Static)다. 플레이어가 걸리거나 통과하지 않는지 확인한다.
- 큰나무집 외 나머지 프리팹(집1·2, 굴집, 다람쥐집, 발코니 등)은 씬에 놓지 않는다.

#### 4. Nest 상호작용 → "들어가기"
- Nest 상호작용 지점(`InteractPoint_Nest`)의 `label`을 **`들어가기`** 로 바꾼다.
- 위치를 큰나무집에서 **가장 아래에 있는 집의 문 근처**로 옮긴다. 큰나무집 프리팹에서 가장 낮은 집과 그 문 위치를 찾아 좌표를 보고한다(어느 집·어느 문인지 병현이 확인한다). 문 앞에서 플레이어가 닿을 수 있어야 한다.
- 둥지 안으로 들어가는 동작(둥지 진입, `NestReturnPoint`로 돌아오기)은 그대로다. **`NestReturnPoint`는 `InteractPoint_Nest` 반경 밖에 두는 규칙**(이전 #61 수정)을 지켜 새 위치에 맞게 옮긴다.
- 지금 `Nest` 지점이 어떤 코드·이벤트로 둥지 진입에 연결돼 있는지 확인해 보고한다(`TownInteractable.OnInteracted`를 구독하는 코드를 찾는다).

#### 5. Rent 상호작용 → 캡슐 + "대화"
- 청설모집 **앞에 캡슐 하나**(Unity 기본 Capsule)를 만들고(이름 `NpcPlaceholder_TEMP`), 그 근처에 상호작용 지점을 두어 `label`을 **`대화`** 로 한다. 기존 `Rent` 지점은 이 캡슐 지점으로 대체한다(옛 `Rent` 지점은 삭제하지 않고 `Greybox_Parked_TEMP` 아래에 둔다).
- 상호작용 내용은 **정하지 않았다.** 지금은 `TownInteractable`의 기본 동작(`[Town] Interact: 대화` 로그와 이벤트)만 있고 UI·대사는 만들지 않는다. 나중에 병현이 정한다.

#### 6. "Nest"/"Rent" 글자 문제 원인 정리 (확인과 보고)
- 구조물을 치웠는데도 예전 구조물 위치에 `Nest`, `Rent` 글자가 뜨고 상호작용도 되는 원인을 찾는다. 씬의 모든 `TownInteractable`(비활성 포함)의 이름·`label`·**월드 좌표**·부모 체인을 표로 만들고, 어떤 오브젝트가 예전 위치에 남아 있는지, 글자(`[E] Nest` 형태)가 어느 코드에서 만들어지는지 보고한다.
- 원인이 4번·5번 작업으로 해결되면 그렇게 적는다. 해결되지 않고 남는 것이 있으면 **삭제하지 말고** 목록으로 보고해 병현이 정한다.

### 하지 말아야 할 것 (범위 밖)
- 병현 집 안쪽 구성, 이웃집 구성, 큰나무집 밖 나머지 구조물(집1·2, 굴집, 다람쥐집, 발코니, 나무발판 등) 배치
- 이정표의 위치 이동(병현이 직접 한다. 모양 교체만 한다), 다리·`BridgeSpawn` 이동
- "대화"의 상호작용 내용(UI, 대사, 이벤트), 카메라 수정, 밤 조명 변경
- `Greybox_Parked_TEMP` 삭제, 총명·재웅 코드·프리팹·데이터 변경, `Scripts/Core/`, `ProjectSettings`, `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준 (`03_Settlement` Play에서 확인):
  1. 컴파일되고 Play 시 콘솔에 오류·경고가 없다(의도한 로그 제외).
  2. **표지판:** 이정표가 표지판 모델로 보이고 [E] → 지역 선택 → 출발이 교체 전과 같이 동작한다.
  3. **배치:** 청설모집(큰나무집 왼쪽), 보조집 2채(큰나무집 오른쪽, 청설모집 앞), 상점(오른쪽 보조집 앞)이 서로 겹치지 않게 놓여 있다. 이름과 월드 좌표를 표로 보고한다.
  4. **충돌:** 새 구조물이 메시 콜라이더(Static)이고 플레이어가 통과하거나 끼지 않는다(걸림 여부는 병현이 확인).
  5. **들어가기:** 큰나무집 가장 아래 집 문 근처에서 `[E] 들어가기`가 뜨고, 누르면 둥지에 들어가고 나올 때 `NestReturnPoint`로 돌아온다. `NestReturnPoint`가 새 지점 반경 밖이다(반경과 거리 값을 보고).
  6. **대화:** 청설모집 앞 캡슐 근처에서 `[E] 대화`가 뜨고 누르면 로그만 남는다.
  7. **글자 문제:** 예전 위치(구조물이 없던 곳)에서 `Nest`, `Rent` 글자와 상호작용이 더 이상 나타나지 않는다. 원인 표를 보고한다.
  8. **기존 동작 유지:** 상점, 취침, 개조, 창고, 이정표 상호작용이 기존대로 동작한다.
  9. **범위:** 변경 파일이 위 범위 안이다. 씬 변경은 새 구조물·표지판·캡슐·지점 이동·글자 변경과 정리된 부모 관계뿐이다(씬 블록 비교로 삭제 0 확인).
- 검증 방법:
  - Unity MCP 또는 에디터에서 `03_Settlement`을 Play하고 좌표·거리·글자 값을 읽어 보고한다.
  - **스크린샷은 찍지 않는다(사용자 지시).** 값과 로그로 보고하고 "스크린샷 생략(사용자 지시)"라고 적는다. 눈으로만 아는 항목(구조물 위치가 자연스러운지, 표지판 크기)은 **"사람 확인 필요(미검증)"** 으로 적는다.
  - **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- 없음(`Art/` 파일 추가는 SM 합의 완료로 본다). 위치·방향·"들어가기" 문 위치는 병현이 정한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 표지판: 위 1번 이름 규칙. 나머지 구조물은 이미 있는 프리팹을 쓴다.

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)
```
NutNut 프로젝트 병현 3주차 W3-6(마을 구조물 1차 배치, 표지판 교체, 둥지·대화 상호작용 지점) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue(W3-6) 본문과 최신 댓글
- Docs/Handoffs/week3-byeonghyeon-w3-6-town-structures.md
- 참고(읽기만): Scripts/Settlement/Town/TownInteractable.cs, TownInteractor.cs, Scripts/Settlement/RaidSignpostController.cs, 03_Settlement 씬의 BigTreeHouse(PF_Town_BigTreeHouse_01), Docs/Handoffs/week3-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/Nest 에서 작업:
    git checkout dev/Nest
    git fetch origin
    git merge origin/develop
- 커밋하지 않을 로컬 변경: Packages/*, Assets/Settings/*.asset, ProjectSettings/SceneTemplateSettings.json, Assets/_Recovery/, Assets/LowPolyInteriors/ 아래 FBX .meta 전체, SoundTestButton_TEMP.tss.meta. git add 는 파일을 하나씩 지정한다(add . / commit -a 금지).
- 표지판 파일(모델·텍스처)은 병현이 Art/Props/Town/ 에 올린 뒤 시작한다. 없으면 시작하지 말고 알려라.

[할 일]
1. 표지판: prop_town_signpost_01.fbx / T_prop_town_signpost_01_BaseColor.png 로 M_prop_town_signpost_01.mat(URP Lit)과 프리팹 PF_Town_Signpost_01(Prefabs/Environment/Town/)을 만든다. FBX 의 카메라·조명 가져오기는 끄고, 머티리얼은 직접 지정한다. 크기는 다람쥐 키 기준(문=키×1.5)에 맞춰 FBX Scale Factor 로 정하고 프리팹·씬 스케일은 1로 둔다. 정한 높이(m)를 보고한다. Read/Write 는 켜지 않는다.
2. 이정표 모양 교체: RaidSignpost_TEMP 의 Visual_Post_TEMP, Visual_Board_TEMP 를 PF_Town_Signpost_01 로 바꾼다. RaidSignpostController, InteractPoint_Signpost, 반경, 출발 연결은 그대로 둔다. 위치는 지금 위치에서 시작한다(이정표 이동은 병현이 직접 함).
3. 구조물 배치(쿼터뷰 카메라 기준 좌/우, 대략 배치만, 서로 겹치지 않게): PF_Town_RedSquirrelHouse_01 = 큰나무집 왼쪽 / PF_Town_Annex_01 = 큰나무집 오른쪽 1개 + 청설모집 앞 1개 / PF_Town_Shop_01(비버집) = 오른쪽 보조집 앞. 세부 위치·방향 조정은 병현이 하므로 이름과 월드 좌표를 표로 보고한다. 건물 충돌체는 메시 콜라이더(Static). 다른 프리팹은 씬에 놓지 않는다.
4. Nest → "들어가기": InteractPoint_Nest 의 label 을 "들어가기" 로 바꾸고, 큰나무집에서 가장 아래에 있는 집의 문 근처로 옮긴다(어느 집·어느 문인지 좌표와 함께 보고). 둥지 진입·복귀 동작은 그대로. NestReturnPoint 는 새 지점 반경 밖에 두는 규칙(#61)을 지켜 옮기고 거리 값을 보고한다. Nest 지점이 어떤 코드·이벤트(OnInteracted 구독 등)로 둥지에 연결돼 있는지도 보고한다.
5. Rent → 캡슐 + "대화": 청설모집 앞에 기본 Capsule(이름 NpcPlaceholder_TEMP)을 만들고 그 근처 상호작용 지점의 label 을 "대화" 로 한다. 기존 Rent 지점은 삭제하지 말고 Greybox_Parked_TEMP 아래에 둔다. 상호작용 내용은 만들지 않는다(기본 로그만).
6. "Nest"/"Rent" 글자 문제: 구조물이 없는 예전 위치에 Nest, Rent 글자가 뜨고 상호작용도 되는 원인을 찾는다. 씬의 모든 TownInteractable(비활성 포함)의 이름·label·월드 좌표·부모 체인을 표로 보고하고, 어느 오브젝트가 예전 위치에 남았는지와 글자를 만드는 코드를 적는다. 해결되지 않은 것은 삭제하지 말고 목록으로 보고한다.

[범위 밖]
- 병현 집 안쪽·이웃집 구성, 나머지 구조물(집1·2, 굴집, 다람쥐집, 발코니, 나무발판 등) 배치
- 이정표 이동, 다리·BridgeSpawn 이동, "대화" 상호작용 내용, 카메라 수정, 밤 조명 변경
- Greybox_Parked_TEMP 삭제, 총명·재웅 코드·프리팹·데이터 변경, Scripts/Core, ProjectSettings, Packages 변경, 문서 파일 커밋

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (콘솔 / 표지판 동작 / 구조물 배치 좌표 / 충돌 / 들어가기와 복귀 / 대화 / 글자 문제 원인표 / 기존 상호작용 유지 / 범위와 씬 블록 비교 삭제 0)
- Unity MCP 로 03_Settlement 를 Play 하고 좌표·거리·글자 값을 읽어 보고한다. 스크린샷은 찍지 않는다(사용자 지시, "스크린샷 생략(사용자 지시)"로 적는다). 눈으로만 아는 항목은 "사람 확인 필요(미검증)"으로 적는다. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/Nest 커밋·push (push 한 최종 커밋 기준으로 검증)
- 완료 후 result-template.md 양식 보고서를 W3-6 Issue 댓글에 올림. 지시서와 달라진 점과 미검증 항목을 명시한다.
```
