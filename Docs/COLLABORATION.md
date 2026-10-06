# 팀 협업 가이드

## 폴더

```text
Assets/
  _Project/
    Art/                 # 캐릭터, 환경, 소품, UI 원본/임포트 자산
    Audio/               # BGM, SFX, 믹서
    Data/                # 아이템, 경제, 이벤트 ScriptableObject 데이터
    Prefabs/             # 플레이어, NPC, 아이템, UI 공용 프리팹
    Scenes/              # 프로토타입 씬 4개
    Scripts/
      Core/              # 저장, 일자, 씬 전환 같은 공통 로직
      Player/            # 이동, 카메라, 인벤토리
      Raid/              # AI, 소음, 전리품, 탈출
      Nest/              # 상점, 창고, 업그레이드, 월세
      UI/                # HUD, 메뉴, 결과 화면
    UI/                  # 폰트, UI Toolkit/Ugui 자산
Assets/Settings/        # Unity 기본 URP 설정
Packages/               # 패키지 manifest와 lock
ProjectSettings/        # 공유 Unity 설정
Docs/                   # 기획, 작업 규칙
```

빈 폴더의 `.meta` 파일도 커밋합니다. Unity 자산을 옮길 때는 에디터에서 옮기거나 원본과 `.meta`를 함께 이동하세요. `.meta`만 재생성하면 참조가 끊길 수 있습니다.

## 씬과 소유 범위

| 씬 | 역할 | 주로 변경할 담당 |
| --- | --- | --- |
| `00_Bootstrap` | 앱 초기화와 공통 씬 흐름 | 메인 개발/통합 담당 |
| `01_Nest` | 둥지, 상점, 창고, 업그레이드 | 기획·경제 담당 + UI 담당 |
| `02_HouseRaid` | 가정집 그레이박스, 진입·탈출, NPC·전리품 배치 | 레벨/모델링 담당 + 잠입 로직 담당 |
| `03_Settlement` | 약탈 결과와 다음 날 연결 | UI 담당 + 경제 담당 |

씬에는 공통 시스템을 직접 복제하지 말고 프리팹을 배치합니다. 두 사람이 같은 씬을 편집해야 하면 먼저 담당자에게 알리고, 가능하면 각자의 프리팹이나 데이터 자산을 따로 수정합니다. Build Settings, Packages, ProjectSettings 변경은 PR 설명에 적어 팀이 함께 확인합니다.

## Git 작업 방식

1. `main`은 항상 열리는 상태로 유지합니다. 기능 브랜치 예: `feature/player-movement`, `feature/house-greybox`, `feature/nest-ui`.
2. 작은 단위로 커밋하고 PR에서 변경한 씬/프리팹과 테스트 방법을 적습니다.
3. 씬 충돌은 자동 병합 결과를 그대로 믿지 말고 Unity에서 열어 참조와 Hierarchy를 확인합니다.
4. `Library`, `Temp`, `Logs`, `UserSettings`, IDE 생성 파일은 올리지 않습니다. `Assets/**/*.meta`, `Packages`, `ProjectSettings`는 올립니다.
5. Git LFS가 필요한 팀원은 클론 전에 설치합니다. `.gitattributes`의 모델·이미지·음원·영상은 LFS로 저장되고, `.meta`·씬·프리팹·스크립트는 일반 Git 텍스트로 저장됩니다.

## 초기 확인 목록

- 같은 Unity 버전으로 프로젝트 열기
- Console 오류 확인
- 네 씬 열기 및 Build Settings 순서 확인
- PR 전에 `git status`에서 캐시나 빌드 산출물이 포함되지 않았는지 확인
