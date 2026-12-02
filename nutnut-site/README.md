# NutNut 공식 홈페이지

Windows 싱글플레이 게임 NutNut과 선택형 Drive 세이브를 소개하는 한국어 정적 사이트입니다. 운영 주체는 NutNut 개발팀(GSTN Project)이며 게임 이용·개인정보 문의는 0126yw@gmail.com에서 받습니다.

## 파일과 로컬 확인

| 요청 경로 | 파일 | 브라우저 제목 |
| --- | --- | --- |
| `/` | `index.html` | NutNut &#124; 게임 소개 |
| `/privacy/` | `privacy/index.html` | 개인정보처리방침 &#124; NutNut |
| `/terms/` | `terms/index.html` | 이용약관 &#124; NutNut |

세 페이지는 공통 스타일 `assets/site.css`를 사용합니다. 각 경로에 HTML 파일이 있으며 빌드, JavaScript, 로그인 처리, 서버 함수, SPA fallback은 사용하지 않습니다. 홈페이지에 쓰인 도토리 장식은 CSS로 그렸습니다. 각 문서의 실제 경로에서 테스트하려면 사이트 루트에서 로컬 HTTP 서버를 실행하세요.

```powershell
py -3 -m http.server 8000 --bind 127.0.0.1
```

이 서버를 실행한 PC의 브라우저에서 `http://127.0.0.1:8000/`, `http://127.0.0.1:8000/privacy/`, `http://127.0.0.1:8000/terms/`를 직접 열고 새로고침합니다. 각 제목, 상단·하단 링크, 모바일 줄바꿈, `/assets/site.css`의 HTTP 200 응답을 확인하세요. 없는 경로는 404여야 합니다. 종료는 Ctrl+C입니다.

## 공개 전 문구 확인

게임과 저장 동작은 구현 브랜치 `dev/SquirrelMovement`의 커밋 `5483cecf` 기준입니다. 설명에는 게임 소개 자료와 `GameSaveSync`, `TownCheckpoint`, `GoogleDesktopLogin`, `GoogleDriveSave`, `GoogleLoginVault`의 동작을 반영했습니다.

- 운영팀이 정한 문의 메일·첨부파일·휴지통 사본의 처리 완료 후 30일 이내 삭제, 장애 대응 로그의 최대 14일 보관, 로그 제외 항목, 삭제 요청 7일 이내 접수 회신 및 원칙적 접수 후 14일 이내 결과 안내가 실제 운영 절차와 맞는지 최종 확인합니다.
- Vercel은 공개 홈페이지의 호스팅을 담당합니다. 배포에 사용할 프로젝트에서 접속 기술 정보의 실제 처리 항목·보관 조건, 활성화한 로그와 외부 연동, 필요한 호스팅 고지 사항을 확인합니다. 게임 로그의 14일 기준을 Vercel의 보관 기간으로 사용하지 않습니다. [Vercel 개인정보 안내](https://vercel.com/legal/privacy-notice)
- 지원 메일 수신, Windows 배포본의 저장 경로, Google Drive의 숨겨진 앱 데이터 삭제 안내를 확인하고 정식 시행일을 기재한 뒤 개인정보처리방침의 ‘배포 전 초안’ 표시를 갱신합니다. 테스트에는 별도 테스트 계정을 사용합니다.

## Vercel 설정

| 설정 | 값 |
| --- | --- |
| Framework Preset | Other |
| Root Directory | `nutnut-site` (NUT_NUT 저장소 기준) |
| Build Command | 사용하지 않음. Override를 켜고 입력칸을 비워 둠 |
| Output Directory | 사이트 루트 `.` |
| 환경변수 | 없음 |

이 폴더에는 공개 가능한 HTML/CSS와 저장소 안내 파일만 둡니다. Vercel에는 NUT_NUT 저장소의 `develop` 브랜치를 연결하고 Root Directory를 `nutnut-site`로 지정합니다. Unity 프로젝트, OAuth 클라이언트 JSON, 토큰, 세이브 파일, `.env` 파일은 배포 대상에서 제외합니다. 실제 연결 뒤 생성되는 `.vercel/`과 환경 파일은 `.gitignore`에 포함되어 있습니다. [Vercel 빌드 설정](https://vercel.com/docs/builds/configure-a-build)

### 대시보드에서 배포

1. 정책 문구를 확정하고 NUT_NUT의 `develop` 브랜치에서 `nutnut-site/index.html`을 확인합니다.
2. 사용 권한이 있는 Vercel 팀에서 **Add New → Project**를 열고 NUT_NUT 저장소를 가져옵니다.
3. 위 표대로 설정합니다. 경로를 일괄 재작성하는 규칙을 추가하지 않습니다.
4. **Deploy**를 누른 뒤 Production 배포에 연결된 실제 도메인을 확인합니다. 대시보드 경로나 Preview 배포 주소와 구분합니다. [공식 배포 안내](https://vercel.com/docs/deployments)

### CLI에서 미리보기와 프로덕션 배포

다음 명령은 운영자가 배포할 때 사이트 루트에서 실행합니다. 처음 사용할 때 권한이 있는 계정으로 로그인하고 해당 팀의 사이트 프로젝트에 연결한 뒤 위 설정을 확인합니다.

```powershell
npx vercel login
npx vercel link
```

**미리보기 배포** — 별도의 Preview URL에서 검토합니다.

```powershell
npx vercel deploy
```

**프로덕션 배포** — 검토를 마친 같은 사이트 파일을 공개합니다.

```powershell
npx vercel deploy --prod
```

명령과 배포 환경 구분은 [Vercel CLI 문서](https://vercel.com/docs/cli/deploy)를 참고하세요.

## 배포 후 주소와 OAuth 브랜딩

1. 실제 프로덕션 URL을 기준으로 홈페이지 `/`, 개인정보처리방침 `/privacy/`, 이용약관 `/terms/`의 **최종 HTTPS 주소 세 개**를 각각 기록합니다. 공개 전에는 발급되지 않은 주소를 적지 않습니다.
2. 로그인하지 않은 새 브라우저 창에서 세 주소를 각각 직접 열고 새로고침합니다. 접근 보호 화면이 없는지, HTTP가 정상인지, 제목과 CSS가 맞는지, 홈페이지의 정책 링크와 동의 화면에 기입할 주소가 일치하는지 확인합니다.
3. 공개 접속 여부와 Google의 **도메인 소유권 확인 가능 여부는 별개**입니다. 실제 도메인에 대해 Google Cloud 프로젝트 소유자 또는 편집자가 Search Console에서 소유권을 입증할 수 있는지 확인합니다. DNS 또는 해당 속성에 허용된 검증 수단을 실제로 통제하는지도 확인합니다. Vercel 배포 성공만으로 소유권 검증이 끝나지 않습니다. [Google OAuth 브랜드 확인 요건](https://support.google.com/cloud/answer/13464321) · [Search Console 사이트 소유권 확인](https://support.google.com/webmasters/answer/9008080?hl=ko)
4. 공개 문구와 소유권 확인을 마친 뒤 Google Auth Platform의 OAuth 브랜딩에 실제 주소를 등록합니다.

이번 준비 작업에는 Vercel 계정 연결·프로젝트 생성·배포와 Google Cloud 설정 변경이 포함되지 않습니다.
