# 작업 지시서 (Kiro → Codex) — 영욱 2주차 W2-1: SoundManager와 믹서

## Issue 번호 / 목표
- Issue: #47
- 목표: 게임 전체가 쓰는 **오디오 믹서(Master / BGM / SFX)**와 **`SoundManager`**를 만든다. 이후 설정 화면에서 볼륨을 조절할 수 있도록 준비하는 것이 목적이다.
- 이 단계는 **믹서와 볼륨 조절까지**다. 경계 단계에 따른 음악 전환, 적 위치 3D 효과음, 씬별 BGM 자동 재생, 설정 화면 UI는 포함하지 않는다.
- 전체 단계표: `Docs/Handoffs/week2-dev-roadmap.md`

## 작업 브랜치 / 기준 커밋
- 작업 브랜치: dev/SoundEffect
- 기준 커밋(base): origin/develop (시작 시 최신 develop 반영)

## 수정 가능한 범위
- 파일: `Assets/_Project/Scripts/Audio/` (신규)
- 리소스: `Assets/_Project/Resources/Audio/` (신규 하위 폴더, **SM 합의 완료**. `Resources/Services.prefab`은 수정하지 않는다)
- 씬·프리팹: 없음
- 오디오 에셋: `Assets/_Project/Audio/` (BGM·효과음 파일 추가는 별도 작업이며 이 단계에서는 믹서 에셋만 만든다)

## 관련 API / 선행 작업
- 관련 공통 API: 없음. 이 단계는 Core API를 사용하지 않는다.
- 선행 작업(의존): 없음 (다른 담당과 독립)
- 기존 `Resources/Services.prefab`과 `ServicesBootstrapper`(SM 소유)는 읽기만 하고 수정하지 않는다. `SoundManager`는 같은 방식(`RuntimeInitializeOnLoadMethod`)으로 **자체적으로 자동 생성**되게 만든다. 나중에 SM이 `Services` 프리팹에 합칠 수 있다.
- 규칙: `AGENTS.md` 6장. 씬을 전환해도 `SoundManager`가 유지되어야 하고, 씬 오브젝트를 인스펙터로 참조하지 않는다.

## 구현 범위

### 해야 할 것
- `MainMixer` (`Resources/Audio/MainMixer.mixer`, `AudioMixer`): 그룹 구조 `Master` ─ `BGM`, `SFX`.
  - 각 그룹의 볼륨을 노출 파라미터로 만든다: `MasterVolume`, `BgmVolume`, `SfxVolume`(dB).
- `SoundManager` (`Scripts/Audio/`, `MonoBehaviour`, 전역 네임스페이스): 정적 접근 `SoundManager.Instance`를 제공한다.
  - **자동 생성**: `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`에서 `DontDestroyOnLoad` 오브젝트를 한 번만 만든다. 중복 생성을 막고, 정적 상태는 `SubsystemRegistration`에서 초기화한다. 믹서는 `Resources.Load<AudioMixer>("Audio/MainMixer")`로 불러오고, 없으면 오류 로그를 남기고 중단한다.
  - **볼륨**: 그룹별 `float` 0~1(선형) 값을 받아 dB로 변환해 믹서에 적용한다. 0은 사실상 무음(예: -80 dB)이다. `GetVolume(group)`/`SetVolume(group, value)`를 제공한다. 그룹은 `enum AudioGroup { Master, Bgm, Sfx }`.
  - **저장**: 볼륨 값을 `PlayerPrefs`에 저장하고 시작할 때 읽어 적용한다. 저장된 값이 없으면 기본값(전부 1.0)을 쓴다.
  - **BGM 재생**: `PlayBgm(AudioClip clip, float fadeSeconds = 1f)`는 BGM 전용 `AudioSource`(BGM 그룹, 루프)로 재생한다. 이미 재생 중이면 크로스페이드하고, 같은 클립이면 무시한다. `StopBgm(float fadeSeconds = 1f)`로 페이드아웃한다.
  - **효과음 재생**: `PlaySfx(AudioClip clip, float volume = 1f)`는 SFX 그룹의 풀링된 `AudioSource`로 2D 재생한다. 동시 재생 수는 인스펙터 상수(기본 8)로 제한하고, 가득 차면 가장 오래된 것을 대체한다.
  - 클립이 null이면 예외 없이 경고 로그만 남긴다.
- 정리: 이 단계에서 만든 클래스는 모두 `Scripts/Audio/`에 둔다.

### 하지 말아야 할 것 (범위 밖)
- 경계 단계에 따른 음악 전환, 적 위치에 따른 3D 효과음, 씬별 BGM 자동 재생
- 설정 화면 UI, 슬라이더 (이후 단계)
- BGM·효과음 파일 제작과 추가 (별도 Issue)
- `Resources/Services.prefab`, `ServicesBootstrapper`, `Scripts/Core/` 수정
- `ProjectSettings` / `Packages` 변경, 문서 파일 커밋

## 완료 기준 / 검증 방법
- 완료 기준:
  1. 어느 씬에서 Play해도 `SoundManager.Instance`가 존재한다. 씬을 전환해도 같은 인스턴스가 유지되고 중복 생성되지 않는다.
  2. `SetVolume`이 믹서의 노출 파라미터에 반영된다(`MasterVolume`/`BgmVolume`/`SfxVolume`을 믹서에서 읽어 확인). 0은 -80 dB 근처, 1은 0 dB다.
  3. 볼륨이 `PlayerPrefs`에 저장되고 Play를 다시 시작하면 같은 값이 복원된다. 저장값이 없으면 전부 1.0이다.
  4. `PlayBgm`이 BGM 그룹으로 루프 재생하고, 다른 클립으로 바꾸면 크로스페이드한다. 같은 클립 재요청은 재시작하지 않는다. `StopBgm`이 페이드아웃 후 멈춘다.
  5. `PlaySfx`가 SFX 그룹으로 재생하고, 동시 재생 한도를 넘기면 가장 오래된 것이 대체된다.
  6. 클립이 null이면 예외 없이 경고만 남는다.
  7. `MainMixer`를 찾지 못하면 오류 로그 후 크래시 없이 중단된다(임시로 이름을 바꿔 확인하고 되돌린다).
  8. `Services.prefab`, `ServicesBootstrapper`에 변경이 없다.
  9. 콘솔에 의도한 경고·오류 외의 로그가 없다.
- 검증 방법(에디터 재생, 테스트, 수동 확인 등):
  - Unity MCP로 Play하고 `AudioClip.Create`로 만든 짧은 톤(검증 전용, 저장하지 않음)을 재생해 그룹 라우팅, 믹서 파라미터 값, 오디오 소스 상태를 수치로 확인하고 보고서에 붙인다.
  - 사람이 실제로 들었을 때의 크로스페이드 느낌은 확인할 수 없으면 미검증으로 적는다. **CLI 컴파일 통과만으로 검증으로 보고하지 않는다.**

## SM 결정이 필요한 항목
- `Resources/Audio/` 신규 하위 폴더 추가는 이 단계에 한해 SM 합의 완료로 본다. `SoundManager`를 `Services` 프리팹에 합칠지는 이후 SM이 정한다.

## 에셋(모델·텍스처·머티리얼) 처리
- 이 단계는 믹서 에셋 하나만 추가한다. 오디오 파일은 추가하지 않는다. 이후 추가할 오디오는 Git LFS 대상 확장자다(`.gitattributes` 확인).

## Codex 복사용 프롬프트
아래 블록을 그대로 Codex에 붙여넣어 작업을 지시한다. (지시서 내용과 동기화 유지)

```
NutNut 프로젝트 영욱 2주차 W2-1(SoundManager와 믹서) 작업을 진행해줘.

[먼저 읽을 것]
- AGENTS.md (특히 6장 씬 통합 규칙)
- GitHub Issue #47 본문과 최신 댓글
- Docs/Handoffs/week2-yeongwook-w2-1-sound-manager.md
- Docs/Handoffs/week2-dev-roadmap.md

[작업 브랜치 - 시작 전 develop 반영 필수]
- dev/SoundEffect 에서 작업:
    git checkout dev/SoundEffect
    git fetch origin
    git merge origin/develop
- Packages/manifest.json, packages-lock.json 의 로컬 수정분은 커밋하지 않는다. git add 는 파일을 하나씩 지정한다.

[할 일]
- Resources/Audio/MainMixer.mixer: Master ─ BGM, SFX 그룹, 노출 파라미터 MasterVolume / BgmVolume / SfxVolume (dB).
- Scripts/Audio/SoundManager.cs: BeforeSceneLoad 에서 DontDestroyOnLoad 오브젝트로 자동 생성(중복 방지, SubsystemRegistration 초기화), Resources.Load 로 믹서 로드(없으면 오류 로그 후 중단).
- enum AudioGroup { Master, Bgm, Sfx }, GetVolume / SetVolume(0~1 선형 → dB, 0 은 -80dB), PlayerPrefs 저장·복원(기본 1.0).
- PlayBgm(clip, fadeSeconds) 루프 + 크로스페이드(같은 클립 무시), StopBgm(fadeSeconds), PlaySfx(clip, volume) 풀링(기본 동시 8, 가득 차면 가장 오래된 것 대체), null 클립은 경고만.

[범위 밖]
- 경계 단계 음악 전환, 3D 효과음, 씬별 BGM 자동 재생, 설정 화면 UI, 오디오 파일 추가
- Resources/Services.prefab, ServicesBootstrapper, Scripts/Core 수정 금지, 문서 파일 커밋 금지
- ProjectSettings / Packages 변경 금지

[완료 기준 / 검증]
- 지시서의 확인 항목 1~9 통과 (인스턴스 유지·중복 없음, 볼륨→믹서 반영, PlayerPrefs 복원, BGM 루프·크로스페이드·동일 클립 무시, SFX 한도 대체, null 클립, 믹서 누락 시 안전, Services 무변경, 콘솔 깨끗)
- Unity MCP 로 Play 하여 AudioClip.Create 로 만든 검증용 톤(저장 안 함)으로 라우팅·파라미터 값·소스 상태를 수치로 첨부. 실제 청취 느낌을 확인하지 못했다면 미검증으로 명시. CLI 컴파일만으로 검증 보고 금지.

[커밋 / 보고]
- dev/SoundEffect 커밋·push
- 완료 후 result-template.md 양식 보고서를 Issue #47 댓글에 올림. 미검증 항목 명시.
```