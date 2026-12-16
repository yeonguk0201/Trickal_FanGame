# 개발 환경 설정 가이드

### 돌진형 진단 로그 (2026-09-29)

돌진형의 `Minimum Charge Distance` 기본값은 1유닛이다. 예고 시작 전에 플레이어 몸통까지의
여유 거리와 첫 장애물 접촉 거리를 검사한다. 예고 후 근접·엄폐로는 취소하지 않는다.
현재 미끄러짐 허용은 벽면 기준 30°(법선 기준 60°)이며, 아래 과거 80° 설명을 대체한다.
일반 적·부스러기·소환몹의 공통 공격 단계 배율은 모두 1로 고정했다.

Play Mode에서 돌진형 인스턴스를 선택하고 Inspector의 `Charging Enemy Controller` 컴포넌트에서
`Development > Log Charge Diagnostics`를 켠다. 여러 적을 관찰하려면 Play 전 ChargingEnemy Prefab에서 켠다.
Console에서 `[Charge]`로 필터링한다. Editor와 Development Build에서만 로그를 출력한다.
`WindupStarted`, `DashStarted`, `WallSlide`, `WallImpact`, `DoorHit`, `PlayerHit`,
`DurationElapsed`, `InterruptedByTargetOrActionState`를 위치·방향·법선·충돌체·인스턴스 ID와 함께 기록한다.
예고 후 벽 뒤로 이동해도 `DashStarted`가 나오고 실제 충돌 또는 시간 만료 때 종료되어야 한다.
예고선은 몸통 반경으로 계산한 첫 Environment 접촉까지의 직선 구간이며 이후 미끄러짐은 표시하지 않는다.
검증 메뉴: `Trickal Fan Game > Week 18 > Verify Obstacle-0 Enemy Obstacle Avoidance`.
아래 기존 검증 설명 중 '예고 종료 시 막힘 회복'은 폐기되었으며, 지금은 예고 후 경로 차단에도
돌진 실행 및 실제 접촉 후 회복을 검사한다.

## 1. 목적

이 문서는 트릭컬 팬게임의 Game, Backend, Web 개발 환경을 동일한 방식으로 구성하기 위한 기준이다.

목표는 다음과 같다.

- 새 개발 환경에서도 같은 버전과 명령으로 프로젝트를 실행한다.
- Unity → Backend → Database → Web의 데이터 흐름을 로컬에서 검증한다.
- Secret과 운영 설정을 Git 저장소에 포함하지 않는다.
- Database 스키마 변경 이력을 하나의 방식으로 관리한다.

이 문서는 Windows 11 개발 환경을 기준으로 작성한다.

---

## 2. 확정 기술 조합

| 영역 | 선택 | 기준 |
|---|---|---|
| Game Engine | Unity 6.3 LTS | 프로젝트 기간 중 Editor 버전을 고정한다. |
| Game Language | C# | Unity 게임 로직과 API 통신에 사용한다. |
| JavaScript Runtime | Node.js 24 LTS | Backend와 Web의 공통 런타임이다. |
| Package Manager | pnpm 11 | Backend와 Web의 의존성을 일관되게 설치한다. |
| Backend | NestJS | REST API, 요청 검증, 비즈니스 로직을 담당한다. |
| ORM / Migration | Prisma | PostgreSQL 모델, DB 접근, 마이그레이션을 관리한다. |
| Web | Next.js App Router | 전적 검색 및 통계 화면을 제공한다. |
| Database Platform | Supabase PostgreSQL | 관리형 PostgreSQL 데이터베이스를 제공한다. |

Node.js, pnpm, NestJS, Prisma, Next.js의 세부 버전은 프로젝트 생성 시점의 안정 버전으로 `package.json`과 lockfile에 고정한다. Unity Editor의 세부 버전은 `game/ProjectSettings/ProjectVersion.txt`를 기준으로 고정한다.

---

## 3. 책임과 연결 규칙

```text
Unity Game (C#)
    │ HTTPS / REST
    ▼
NestJS Backend (TypeScript)
    │ Prisma
    ▼
Supabase PostgreSQL
    ▲
    │ REST
Next.js Web (TypeScript)
```

- Unity는 Backend API만 호출하며 Database에 직접 연결하지 않는다.
- Next.js는 Backend API만 호출하며 Database에 직접 연결하지 않는다.
- Prisma Client는 Backend에서만 사용한다.
- Supabase는 PostgreSQL 호스팅과 관리 도구로 사용한다. MVP에서 Unity 또는 Web의 Supabase SDK 직접 호출은 사용하지 않는다.

---

## 4. 사전 설치 항목

### 필수

| 도구 | 설치 기준 | 확인 명령 |
|---|---|---|
| Git | 최신 안정 버전 | `git --version` |
| Node.js | 24 LTS | `node --version` |
| pnpm | 11.x | `pnpm --version` |
| Unity Hub | 최신 안정 버전 | Unity Hub 실행 |
| Unity Editor | Unity 6.3 LTS + Windows Build Support (IL2CPP) | Unity Hub에서 확인 |
| IDE | Visual Studio Community + Game development with Unity 또는 JetBrains Rider | C# 파일 열기 |
| Supabase 계정 | 개발용 프로젝트 생성 가능 | Supabase Dashboard 로그인 |

### 선택

| 도구 | 사용하는 시점 |
|---|---|
| Docker Desktop | Supabase 전체 로컬 스택을 실행할 때 |
| Supabase CLI | 로컬 Supabase, 프로젝트 연결, 타입 생성이 필요할 때 |
| Postman 또는 Bruno | API를 Unity 연결 전에 수동 검증할 때 |

MVP 초기에는 원격 Supabase 개발 프로젝트를 사용한다. Docker와 Supabase CLI는 첫 Database 연결이 완료된 뒤 필요할 때 추가한다.

---

## 5. Node.js와 pnpm 설정

### 5.1 Node.js

Node.js 24 LTS를 설치한 뒤 새 PowerShell에서 다음을 확인한다.

```powershell
node --version
npm --version
```

Node.js 18은 사용하지 않는다. 지원이 종료된 런타임은 새 프로젝트의 기준으로 삼지 않는다.

### 5.2 pnpm

Windows에서는 Winget으로 pnpm 11을 설치한다.

```powershell
winget install --exact --id pnpm.pnpm
pnpm --version
```

각 Node 프로젝트의 `package.json`에는 생성 후 실제 사용하는 pnpm 버전을 `packageManager` 필드로 기록한다.

```json
{
  "packageManager": "pnpm@11.x.x"
}
```

`npm install`과 `yarn install`은 프로젝트 디렉터리에서 사용하지 않는다. `pnpm-lock.yaml`만 의존성 lockfile로 관리한다.

pnpm 11은 의존성의 설치 스크립트를 기본적으로 보류할 수 있다. 반드시 필요한 신뢰 의존성만 각 프로젝트의 `pnpm-workspace.yaml`에 명시적으로 허용한다. 현재 Backend는 `unrs-resolver`, `@prisma/engines`, `prisma`만 허용한다. 새 의존성이 설치 스크립트 승인을 요청하면 패키지의 역할을 확인한 뒤 목록에 추가한다.

---

## 6. 초기 디렉터리 구조

프로젝트 루트는 다음 구조를 사용한다.

```text
TrickalFanGame/
├── .agents/              # 저장소 전용 Codex 스킬
├── game/                  # Unity 프로젝트
├── backend/               # NestJS + Prisma
├── web/                   # Next.js App Router
├── docs/
├── AGENTS.md              # 저장소 공통 개발 규칙
├── .gitignore
└── README.md
```

Backend와 Web은 독립 Node 프로젝트로 시작한다. 공통 패키지가 실제로 필요해질 때만 pnpm workspace 도입을 검토한다.

---

## 7. Backend 초기 구성

### 7.1 생성

프로젝트 루트에서 NestJS 프로젝트를 생성한다.

```powershell
pnpm dlx @nestjs/cli new backend --package-manager pnpm
```

생성 후 다음을 실행한다.

```powershell
Set-Location backend
pnpm start:dev
```

초기 서버는 `http://localhost:3000`에서 실행된다. Web과 동시에 실행할 때는 Backend 포트를 `3001`로 변경하고, `PORT=3001`을 `.env`에 명시한다.

### 7.2 필수 초기 설정

- 전역 ValidationPipe를 활성화한다.
- CORS 허용 Origin을 환경 변수로 관리한다.
- `/api/health` health check endpoint를 만든다.
- API의 전역 prefix를 `/api`로 고정한다.
- `Runs`, `Users`, `Statistics`, `Rankings`는 기능 단위 NestJS Module로 추가한다.

---

## 8. Prisma와 Supabase PostgreSQL 구성

### 8.1 Supabase 프로젝트

Supabase Dashboard에서 개발용 프로젝트를 하나 생성한다.

- 프로젝트 이름: `trickal-fan-game-dev`
- Region: 사용자와 가까운 리전
- Database password: 비밀번호 관리자에 보관하고 Git에 기록하지 않는다.
- Production 프로젝트는 개발 프로젝트와 분리한다.

### 8.2 Prisma 설치와 초기화

Backend 디렉터리에서 Prisma를 설치하고 초기화한다.

```powershell
pnpm add @prisma/client
pnpm add -D prisma
pnpm exec prisma init --datasource-provider postgresql
```

`backend/.env`의 `DATABASE_URL`에는 Supabase에서 제공한 서버 전용 PostgreSQL 연결 문자열을 설정한다. 브라우저와 Unity에 이 값을 전달하지 않는다.

### 8.3 마이그레이션 소유권

Database DDL의 단일 기준은 Prisma Migrate이다.

```text
Prisma schema 변경
    ↓
Prisma migration 생성
    ↓
개발 DB 적용
    ↓
검토 후 운영 DB 적용
```

- `prisma/schema.prisma`와 `prisma/migrations/`는 Git으로 관리한다.
- Supabase SQL Editor에서 임의로 테이블 구조를 바꾸지 않는다.
- Supabase CLI의 migration 기능과 Prisma Migrate를 병행하지 않는다.
- 복잡한 통계나 랭킹 Query는 Prisma 모델을 유지하되, 필요하면 Backend Repository에서 파라미터화한 Raw SQL을 사용한다.

---

## 9. Web 초기 구성

프로젝트 루트에서 Next.js App Router 프로젝트를 생성한다.

```powershell
pnpm create next-app web --ts --eslint --app --src-dir --use-pnpm
```

개발 서버를 실행한다.

```powershell
Set-Location web
pnpm dev
```

Web은 기본적으로 `http://localhost:3000`을 사용한다. 따라서 Backend는 `3001`을 사용한다.

초기 페이지 구조는 다음을 기준으로 한다.

```text
web/src/app/
├── page.tsx
├── users/[nickname]/page.tsx
├── runs/[runId]/page.tsx
├── ranking/page.tsx
└── statistics/page.tsx
```

Next.js는 별도의 Database 접근 계층을 만들지 않는다. `src/lib/api/`에 Backend API 호출 함수를 두고, 모든 전적 데이터는 NestJS에서 가져온다.

---

## 10. Unity 초기 구성

Unity Hub에서 다음 옵션으로 프로젝트를 생성한다.

| 항목 | 값 |
|---|---|
| Editor | Unity 6.3 LTS |
| Template | 2D (URP는 시각 효과가 실제로 필요해질 때만 선택) |
| Location | 프로젝트 루트의 `game/` |
| Version Control | Visible Meta Files |
| Asset Serialization | Force Text |

`Visible Meta Files`와 `Force Text`는 Unity Asset과 Scene 변경을 Git에서 추적하고 충돌을 줄이기 위해 필수로 설정한다.

API 주소는 Script에 하드코딩하지 않는다. 개발 환경에서는 별도 Config Asset 또는 설정 파일로 `http://localhost:3001/api`를 관리한다. 배포 환경 주소는 Build 설정에 따라 분리한다.

---

## 11. 환경 변수 규칙

### 11.1 Backend

`backend/.env.example`을 Git에 포함한다.

```dotenv
NODE_ENV=development
PORT=3001
DATABASE_URL=postgresql://<user>:<password>@<host>:5432/postgres
CORS_ORIGIN=http://localhost:3000
```

실제 값이 담긴 `backend/.env`는 Git에 포함하지 않는다.

### 11.2 Web

`web/.env.example`을 Git에 포함한다.

```dotenv
NEXT_PUBLIC_API_URL=http://localhost:3001/api
```

Web에 `DATABASE_URL`, Supabase database password, service role key를 넣지 않는다.

### 11.3 Unity

- 개발 API 주소: `http://localhost:3001/api`(Editor는 `ApiClient`의 직렬화 `baseUrl`)
- 운영 API 주소: `ApiEndpoint.ProductionBaseUrl`(`https://trickal-fan-game-api.onrender.com/api`). 실제 빌드는 항상 이 주소를 쓴다.
- 주소 결정 순서(`ApiEndpoint`): 명령줄 `-apiUrl <주소>`(또는 `-apiUrl=<주소>`) → Editor는 로컬, 단 메뉴
  `Trickal Fan Game/Beta/Use Production API in Editor`가 켜져 있으면 운영 → 빌드는 운영. 실행 시 콘솔에
  `[ApiClient] Backend: <주소>`가 찍힌다. 빌드는 HTTP를 막으므로(`insecureHttpOption: 0`) `-apiUrl`로 로컬 HTTP를 쓰려면
  Player Settings의 HTTP 허용이 필요하다.
- `ApiClient`는 시작할 때 `GET /api/health`를 한 번 보내 잠든 무료 서버를 미리 깨운다(결과는 무시).
- Secret, DB 연결 문자열, Supabase service role key: Unity 프로젝트에 저장 금지

### 11.4 운영 배포(Deploy-0)

조합(30번 §3.1 S6): Backend는 Render 무료(`render.yaml` Blueprint, 싱가포르), DB는 Neon 무료, Web은 Vercel.
개발 DB(Supabase `trickal-fan-game-dev`)와 운영 DB는 분리한다. Supabase 무료 프로젝트 2개는 개발용과 다른 프로젝트가
쓰고 있고, Supabase 무료는 일주일 동안 요청이 없으면 일시정지돼 직접 복구해야 하므로 운영은 Neon을 쓴다(2026-11-09 사용자
결정). Neon은 요청이 없으면 잠들었다가 요청이 오면 스스로 깬다. 서버가 잠들거나 꺼져도 게임은 대기열로 처리하므로 게임
플레이는 막히지 않는다.

1. **DB**: Neon에 `trickal-fan-game-prod` 프로젝트를 만든다(Region: AWS Asia Pacific (Singapore)).
   Dashboard → Connect에서 연결 문자열 두 개를 복사한다. **Connection pooling** 켠 것(`...-pooler...`)은 서버용,
   끈 것(직접 연결)은 마이그레이션용이다. 둘 다 `?sslmode=require`까지만 남기고 끝의 `&channel_binding=require`는 지운다.
   이 값들은 로컬 `.env`(개발용 Supabase)와 다르며 Render 화면에만 입력한다.
2. **Backend**: `render.yaml`이 `main`에 병합된 뒤 Render Dashboard → New → Blueprint → GitHub 저장소 선택.
   비밀 값 세 개를 입력한다.
   - `DATABASE_URL`: 1번 pooled 연결 문자열
   - `DIRECT_URL`: 1번 직접 연결 문자열(`prisma migrate deploy`만 쓴다. 서버와 seed는 `DATABASE_URL`)
   - `CORS_ORIGIN`: Web 운영 주소(예: `https://trickal-fan-game.vercel.app`). 3번 전이면 임시로 넣고 3번 뒤 고친다.
   - (선택) `FEEDBACK_ADMIN_TOKEN`: 피드백 관리 화면용 비밀 값. 32자 이상 무작위로 만든다
     (`node -e "console.log(require('crypto').randomBytes(32).toString('base64url'))"`). `render.yaml`에는 넣지 않고
     Render 화면 Environment에만 추가한다. 비밀번호 관리자에 보관하고, 새어 나갔으면 값을 바꾸고 다시 배포한다.
     없으면 관리 API는 503으로 꺼져 있고, 32자보다 짧으면 서버가 시작하지 않는다.
   빌드 명령이 `prisma migrate deploy`와 seed(캐릭터·아이템 카탈로그 upsert, 운영에서는 `test-player` 없음)를 매 배포마다
   실행한다. `NODE_ENV=production`에서 `DATABASE_URL`·`CORS_ORIGIN`이 없으면 서버가 시작하지 않는다.
   서비스 주소가 `trickal-fan-game-api.onrender.com`이 아니면 `ApiEndpoint.ProductionBaseUrl`을 실제 주소로 고친다
   (`BetaDeploy0Verification`이 `render.yaml` 서비스 이름과 대조한다).
   빌드가 pnpm 버전 문제로 실패하면 빌드 명령 앞에 `corepack enable &&`를 붙인다.
3. **Web**: Vercel → Add New Project → 저장소 선택 → Root Directory `web`. Environment Variables에
   `NEXT_PUBLIC_API_URL=https://trickal-fan-game-api.onrender.com/api`(Production). 이 값이 없으면 운영 빌드가 실패한다.
   배포 뒤 실제 도메인을 Render의 `CORS_ORIGIN`에 넣고 Render를 다시 배포한다.
4. **확인**
   - `https://trickal-fan-game-api.onrender.com/api/health/ready` → `{"status":"ok","database":"up"}`(첫 요청은 깨어나느라 최대 1분)
   - 헤더 없는 쓰기 거부: `curl -i -X POST https://trickal-fan-game-api.onrender.com/api/runs -H "Content-Type: application/json" -d "{}"` → 401 `PROFILE_KEY_REQUIRED`
   - 피드백 관리: 사이트 `/admin/feedback`에서 `FEEDBACK_ADMIN_TOKEN`을 입력 → 비공개·숨긴 글까지 목록과 본문이 보이고,
     숨기기/다시 보이기·삭제가 된다. 틀린 토큰은 다시 입력 화면으로 돌아간다(API 401 `ADMIN_UNAUTHORIZED`).
   - 게임: Editor 메뉴 `Trickal Fan Game/Beta/Use Production API in Editor` 켜기 → Play → Frontend 왼쪽 위
     `DEV: RESET LOCAL PROFILE` → `NEW PLAYER`(로컬 서버 프로필과 섞이지 않게) → 새 닉네임 → Run 1판 → 결과 저장 성공
   - Web 운영 도메인에서 그 닉네임 검색 → 사용자 페이지에 Run 1판, Run 상세 열림, 브라우저 콘솔에 CORS 오류 없음
   - 확인이 끝나면 메뉴 토글을 끈다(켜 둔 채면 Editor Play가 운영 서버에 기록한다).

### 11.5 베타 실제 빌드(Build-0)

- Editor 메뉴 `Trickal Fan Game/Beta/Build-0 Release Windows Build`, 또는 배치
  `-executeMethod TrickalFanGame.Editor.Build0ReleaseBuild.BuildBatch`. Build Settings의 Scene으로 Windows 64비트 빌드를
  `game/Builds/Release/Windows/`에 만든다(매번 폴더를 비우고 다시 만든다).
- Development Build는 끄므로 개발 패널(`F1`)·프로필 초기화·플레이테스트 기록이 빠진다. LZ4HC 압축을 켠다. 텍스처가 대부분
  비압축이라 압축 없이는 2.9GB, 켜면 약 915MB다(2026-12-10).
- 업로드 zip은 `DungeonAndBall_BurstDebugInformation_DoNotShip` 폴더를 빼고 만든다. 릴리즈 빌드는 창 제목 `던전 앤 볼`, 실행 파일 `DungeonAndBall.exe`, 에르핀 아이콘(`Assets/Art/AppIcon/app-icon.png`)으로 나온다. 제품 이름은 빌드하는 동안에만 바꾸므로 플레이어 프로필 레지스트리는 `HKCU\Software\KurongCompany\던전 앤 볼`, 에디터는 기존 키를 그대로 쓴다.

### 11.6 사이트 아이템 아이콘(T8)

- 사이트는 아이템마다 `web/public/items/<itemId>.webp`를 보여 준다. 새 아이템을 Backend 카탈로그에 넣으면 저장소 루트에서
  `python tools/artwork/export_web_item_icons.py`를 실행한다. `game/Assets/Resources/UserArtwork/<itemId>.png`를
  128×128 안에 비율을 지켜 맞춘(정사각형 128×128, 세로 카드 96×128) 투명 배경 WebP로 내보낸다. 기본은 빠진 것만 만들고,
  `--all`은 전부 다시 만들고, `--check`는 빠진 목록만 보여 준다.
- 활성 아이템(`isActive: true`)만 대상이다. 다른 아이템 그림을 쓰는 ID(지금은 `spell-*` → `single-spell-*`)는 스크립트와
  Backend 테스트의 `ICON_SOURCES`에 함께 적는다.
- Backend `pnpm test`의 `src/contracts/item-catalog-icons.spec.ts`가 활성 아이템마다 아이콘이 있는지 검사한다.
- `web/` 아래 PNG는 Git LFS에서 뺐다(`.gitattributes`). Vercel은 LFS 없이 받으므로 LFS 포인터가 가면 build가 깨진다.

---

## 12. 로컬 포트와 실행 순서

| 서비스 | 주소 | 역할 |
|---|---|---|
| Backend | `http://localhost:3001` | REST API |
| Backend API | `http://localhost:3001/api` | Unity/Web API base URL |
| Web | `http://localhost:3000` | 전적 및 통계 UI |
| Supabase | 원격 개발 프로젝트 | PostgreSQL |

개발 시 실행 순서:

```text
1. Supabase 개발 프로젝트가 사용 가능한지 확인
2. Backend 환경 변수 설정
3. Prisma migration 적용
4. Backend 실행 및 /api/health 확인
5. Web 실행 및 Backend API 호출 확인
6. Unity에서 API 주소를 설정
7. Unity → Backend 테스트 Run 저장 확인
```

---

## 13. 초기 검증 절차

### 13.1 Backend

- [ ] `pnpm start:dev`로 Backend가 실행된다.
- [ ] `GET /api/health`가 200 응답을 반환한다.
- [ ] 잘못된 요청이 일관된 Error Response를 반환한다.

### 13.2 Database

- [ ] Prisma가 Supabase PostgreSQL에 연결된다.
- [ ] 초기 migration이 성공한다.
- [ ] `users`, `characters`, `items`, `runs`, `run_items` 테이블을 확인할 수 있다.
- [ ] 샘플 User, Character, Item seed를 만들 수 있다.

### 13.3 Web

- [ ] `pnpm dev`로 Web이 실행된다.
- [ ] Web에서 `NEXT_PUBLIC_API_URL`의 Backend health check를 호출할 수 있다.
- [ ] CORS 설정으로 브라우저 요청이 차단되지 않는다.
- `web/`에서 `pnpm test`를 실행하면 실제 Database를 변경하지 않고 통계·랭킹의 빈 데이터,
  전체·부분 오류, 로딩과 다시 시도 복구, 일부 데이터와 긴 이름을 검증한다.
- Web 변경 후 `pnpm test`, `pnpm lint`, `pnpm build`를 순서대로 실행한다.

### 13.4 Unity 연동

- [ ] Unity Editor에서 프로젝트가 오류 없이 열린다.
- [ ] Unity가 `/api/health`를 호출할 수 있다.
- [ ] 테스트 Run을 `POST /api/runs`로 저장할 수 있다.
- [ ] 저장된 Run을 Web API를 통해 조회할 수 있다.

---

## 14. 보안 및 Git 규칙

- `.env`, `.env.local`, Unity의 Secret 설정 파일은 `.gitignore`에 포함한다.
- `.env.example`에는 키 이름만 넣고 실제 Secret은 넣지 않는다.
- Supabase database password와 service role key는 Backend 운영 환경에만 저장한다.
- Unity와 Web은 public API 주소 외의 Secret을 갖지 않는다.
- `node_modules/`, Next.js `.next/`, Unity `Library/`, `Temp/`, `Logs/`, `Build/`는 Git에서 제외한다.

---

## 15. 자주 발생하는 문제

| 증상 | 확인할 내용 |
|---|---|
| `pnpm`이 Node 18 오류를 표시함 | Node.js 24 LTS 설치 후 새 터미널을 연다. |
| Web에서 CORS 오류 발생 | Backend `CORS_ORIGIN`이 `http://localhost:3000`인지 확인한다. |
| Prisma 연결 실패 | `DATABASE_URL`의 비밀번호, host, SSL 요구 사항을 Supabase 연결 정보와 대조한다. |
| Unity에서 localhost 연결 실패 | Unity Editor와 Backend가 같은 PC에서 실행 중인지, API base URL에 `/api`가 포함됐는지 확인한다. |
| migration 충돌 | Supabase SQL Editor로 직접 DDL을 변경했는지 확인하고 Prisma migration 이력을 기준으로 정리한다. |

---

## 16. 환경 구축 완료 조건

다음 조건을 만족하면 환경 구축을 완료로 정의한다.

- [ ] Node.js 24 LTS와 pnpm 11이 설치되어 있다.
- [ ] Unity 6.3 LTS 프로젝트가 `game/`에서 정상 실행된다.
- [ ] NestJS Backend가 `backend/`에서 정상 실행된다.
- [ ] Prisma migration으로 Supabase PostgreSQL 스키마를 생성할 수 있다.
- [ ] Next.js App Router Web이 `web/`에서 정상 실행된다.
- [ ] Web → Backend, Unity → Backend 요청이 모두 성공한다.
- [ ] 테스트 Run을 저장하고 Web에서 조회할 수 있다.
- [ ] Secret이 Git에 포함되지 않는다.

---

## 17. 개발 보조 도구

### 13주차 Frontend Flow

- `Trickal Fan Game > Week 13 > Setup Frontend Flow`: Edit Mode에서 실행한다. 수정 중인 Scene의 저장 여부를 확인한 뒤 `Assets/Scenes/FrontendScene.unity`를 생성하거나 갱신하고 단독으로 연다. 기존 이름의 UI 오브젝트와 Scene GUID를 재사용한다. Frontend를 첫 번째 활성 Build Scene으로 등록하며 기존 `SampleScene`은 전투용 Game Scene으로 보존한다. 다른 Build Scene 항목도 보존한다.
- `Trickal Fan Game > Week 13 > Setup Flow-4 Run Launch`: Game Scene의 기존 `RunSession` 옆에 조기 Bootstrap을 중복 없이 구성하고, 이전 전투 Scene 캐릭터 선택 UI와 진행 조회 참조를 연결한 뒤 Frontend 구성도 갱신한다. 완료 후 Frontend Scene을 연다.
- `Trickal Fan Game > Week 13 > Verify Flow-4 Run Launch`: Frontend의 단일 Scene 전환기와 Game Scene의 단일 Bootstrap, `RunSession`·진행 조회·이전 선택 UI·방 그래프·인벤토리 참조 및 Build Settings를 검사한다.
- `Trickal Fan Game > Week 13 > Verify Frontend Flow`: Frontend를 연 상태에서 실행한다. 시작 Scene 순서, 전투·Run 컴포넌트 부재, Canvas·입력 시스템 중복, 화면·버튼 참조, 캐릭터 정의의 유효성·고유 ID, 1920×1080 Scaler와 좌우 64·상하 54 안전 여백을 검사한다. Edit Mode에서는 720p·1080p·1440p와 비16:9 크기의 실제 RectTransform/TMP 경계도 별도 미리보기 Scene에서 검사한다. 실패 시 예외가 발생하며 성공 로그는 `Week 13 Frontend verification passed`다.
- `Trickal Fan Game > Week 13 > Verify Skill-1 and Skill-2`: Frontend Scene의 320×520 세로형 캐릭터 카드, 진행 조회의 로딩·빈 상태·실패, 레벨·경험치·포인트·두 스킬 표시, 목표 레벨 강화 요청의 중복 차단과 성공·오류 갱신을 검사한다.
- `Trickal Fan Game > Week 13 > Export Home Previews (720p and 1080p)`: `game/Logs/Week13FrontendPreviews/home-1280x720.png`, `home-1920x1080.png`를 만든다. 별도 미리보기 Scene에서 홈 UI를 렌더링하므로 현재 Scene은 바뀌지 않는다. 이 이미지는 배치 확인용이며 실제 Overlay Canvas의 Game View 확인을 대체하지 않는다.
- `Trickal Fan Game > Development > Clear Local Profile (Editor)`: Editor Play Mode에서 사용하는
  `userId`와 닉네임을 삭제한다. 확인 창에서 승인한 경우에만 실행하며 `clientProfileId`와 음량 등
  다른 PlayerPrefs는 유지한다. Play Mode 중 실행하면 Frontend Scene을 다시 연다.
- Development Build의 Frontend 좌상단에는 `DEV: RESET LOCAL PROFILE` 버튼이 나타난다. `RESET`을
  다시 눌러 확인하면 해당 EXE의 `userId`와 닉네임을 삭제하고 Frontend Scene을 다시 연다.
  `clientProfileId`를 유지하므로 같은 닉네임을 제출하면 Backend의 멱등 등록 응답을 검증할 수 있다.
  이 상태에서 다른 닉네임을 제출하면 같은 프로필 ID의 변경 요청이므로
  `PROFILE_IDEMPOTENCY_CONFLICT`가 발생한다. 대소문자 구분을 별도 사용자처럼 시험하려면 서로 다른
  `clientProfileId`가 필요하다.
  이 버튼은 정식 빌드에는 나타나지 않는다.
- 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13FrontendVerification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 두 번 실행, GUID·Game Scene 보존, 잘못된 참조·중복 버튼·전투 오브젝트·시작 순서의 거부까지 검사한다. 렌더링 미리보기가 포함되어 `-nographics`를 사용하지 않는다. 검증 실패는 비정상 종료 코드로 반환된다.
- Skill-1~2 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13SkillUpgradeVerification.SetupAndVerifyBatch -logFile <로그 경로>`. Frontend Setup을 두 번 실행해 Scene GUID를 보존한 뒤 조회·강화 상태와 전체 Frontend 레이아웃 회귀를 검사한다.
- Play Mode 자동 검증: 구성 후 별도 Unity 프로세스에서 `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13FrontendPlayVerification.RunBatch -logFile <로그 경로>`를 사용한다. `-quit`는 넣지 않는다. 타이틀 선행, 프로필 재시도·저장, 홈 진입, 데이터 기반 에르핀 카드, 선택 전 확인 차단, 단일 확정 이벤트, 뒤로가기·재진입 상태 초기화와 Flow-4 전 Run 미생성을 검사한 뒤 성공 0/실패 1로 종료한다.
- Flow-4 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Flow4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Flow-4 Setup 두 번, 두 Scene GUID와 Bootstrap 단일성, Game 참조 및 전체 Frontend 레이아웃 회귀를 검사한다.
- Flow-5 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Flow5Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Flow-5 Setup 두 번, 두 Scene GUID, 전체 화면 결과 UI·전환 단일성·Frontend Scene 격리와 Flow-4 회귀를 검사한다.
- Flow-5 Play Mode 통합: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Flow5PlayVerification.RunBatch -logFile <로그 경로>`. 실제 사망 종료 후 서버 연결 실패 시 결과를 즉시 표시하고 요청을 로컬 큐에 보관하는지, 동일 `clientRunId` 자동 복구와 성장 캐시 반영, 확정 성장 순차 연출·건너뛰기와 캐릭터 선택/홈 복귀 상태 정리를 검사하며 완료 시 검증기가 Editor를 종료한다.
- Flow-4 Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Flow4PlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다. Frontend 확정부터 Game Scene까지 이동하여 로컬 사용자·캐릭터 전달, 단일 Run과 UUID `clientRunId`, 새 seed·첫 방·빈 인벤토리, 이전 선택 UI 비활성화와 종료 전 `POST /runs` 미호출을 검사한다.
- HUD-1 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-1 HP and SP`. Game Scene에 HP 바, 반복 SP 슬롯과 저학년 스킬 사용 가능 표시를 구성하고 실제 플레이어 상태에 연결한다.
- HUD-1 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 두 번, Game Scene GUID·계층 단일성, HP 피해·회복, SP 획득·소비·최대치 증가, 저학년 스킬 사용 가능 조건과 Flow-4 회귀를 검사한다.
- HUD-2 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-2 Skill States`. Game Scene 우하단에 저학년·고학년 임시 아이콘, 실제 입력 키, 사용 가능 상태와 고학년 쿨타임 표시를 구성한다.
- HUD-2 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. HUD-1 구성을 보존하며 Setup 두 번, Game Scene GUID·계층 단일성, 두 스킬의 실제 입력 가능 조건, 고학년 사용 중·쿨타임 중간값·종료 경계, `Time.timeScale = 0` 정지와 Flow-4 회귀를 검사한다.
- HUD-3A 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-3A Artifact List`. Game Scene 좌하단에 실제 인벤토리와 연결된 48×48 임시 아티팩트 아이콘, 스택 배지와 10종 초과 `+N` 표시를 구성한다.
- HUD-3A 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud3AVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 빈 상태, 중복 획득 스택, 11종 획득 순서·10개 제한·`+1`, 재구성 상태 유지, Setup 두 번과 HUD-2·Flow-4 회귀를 검사한다.
- HUD-3B 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-3B Artifact Acquisition Toast`. Game Scene 중앙의 단일 TMP 메시로 28px 이름과 그 아래 보조색 20px 효과 설명을 구성하고 동적 설명에 필요한 TMP 글리프를 Build용 폰트 아틀라스에 추가한다.
- HUD-3B 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud3BVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 이름·설명의 실제 2줄 TMP 메시와 선호 높이, 폰트 글리프, 1.5초 unscaled 시간 경계, 연속 획득 큐, 최대 스택 거부, 입력·시간 불변, Setup 두 번과 HUD-3A·HUD-2·Flow-4 회귀를 검사한다.
- HUD-3B Build에서 이름만 보이고 효과 설명이 사라지는 문제의 조사·해결 과정은 [트러블슈팅 §2](../troubleshooting/17-troubleshooting.md#2-unity-build에서-tmp-두-번째-줄이-표시되지-않는-문제)에 기록한다.
- HUD-3C 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-3C Pause Artifact List`. Game Scene에 `Esc` 일시정지·복귀와 10종 초과분을 포함한 전체 아티팩트 이름·스택·설명 스크롤 목록을 구성한다.
- HUD-3C 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud3CVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 빈 목록, 12종 전체 획득 순서, 초과 항목 스택·설명, timeScale·전투 입력 루프 정지와 상태 보존, 중첩 거부, Setup 두 번과 HUD-3B·HUD-3A·HUD-2·Flow-4 회귀를 검사한다.
- HUD-4A 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-4A Minimap Foundation`. Game Scene 우상단 220×180 영역에 실제 생성 그래프의 격자 방향대로 방과 연결선을 구성하고 현재 방을 `P`와 외곽선으로 강조한다.
- HUD-4A 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud4AVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 고정 seed 생성 그래프에서 시작방과 인접방 이동 후의 현재 방, 상·하·좌·우 상대 위치와 연결선 수를 검사하고 Setup 두 번, Scene GUID·계층 단일성과 HUD-3C·HUD-7A·Flow-4 회귀를 확인한다.
- HUD-4B 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-4B Explored Minimap`. 방문한 방과 그 인접 미방문방을 층 그래프에 누적하고, `?` 미확인·`P` 현재·`V` 클리어·`S/T/B` 특수 문 표식을 구성한다. 인접한 보물방·보스방은 문 종류와 함께 `T`·`B`를 공개하지만 실제 진입 전에는 `V`를 표시하지 않는다.
- HUD-4B 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud4BVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 보물방까지 실제 그래프 경로를 이동하며 누적 공개, 이전 방 유지, 특수 문 공개, 보물방 선클리어와 실제 방문 분리, 진입 전 `V` 은닉, 패널 자동 맞춤과 HUD-4A·HUD-3C·HUD-7A·Flow-4 회귀를 검사한다.
- HUD-4C 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-4C Floor Name`. 미니맵 머리글은 `요정의 숲 · N층`을 상시 표시하고, 첫 층과 다른 층 진입 때만 같은 문구를 화면 중앙보다 180px 위에 1.5초 표시한다. 같은 층의 방 이동에는 알림을 다시 표시하지 않으며 일반 방 이름·번호도 노출하지 않는다.
- HUD-4C 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud4CVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 숫자 층 이름과 미래의 층별 고유 이름 대체, 초기화 순서가 달라도 첫 층 알림 보장, 같은 층 방 이동 시 무알림, 층 전환 시 갱신, 1.5초 unscaled 시간 경계, 단일 TMP 메시 생성·높이, 입력·시간 불변, Setup 두 번과 HUD-4B·Flow-4 회귀를 검사한다.
- HUD-5 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-5 Boss Status`. Game Scene 하단 중앙 720×64 영역에 현재 방의 활성 보스 이름, 현재·최대 HP 게이지와 페이즈를 표시한다. 현재 임시 보스는 실제 구현 상태에 맞춰 `보스`, `페이즈 1 / 1`을 사용한다.
- HUD-5 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud5Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 활성 보스방에서만 표시, 피해·페이즈 즉시 갱신, 처치·일반 방 복귀 시 숨김, 입력 비차단과 하단 안전 영역, Setup 두 번, Scene GUID와 HUD-4C·Flow-4 회귀를 검사한다.
- HUD-7B 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup HUD-7B Pause Menu`. HUD-3C 일시정지 화면을 실제 `PlayerStats` 상세 수치, 전체 아티팩트 목록과 `게임으로 돌아가기` 버튼을 갖춘 메뉴로 확장하고 Game Scene EventSystem을 구성한다.
- HUD-7B 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud7BVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 실시간 상세 스탯, 일시정지 중에만 활성화되는 UI 입력, 첫 포커스·팝업 내부 제한·이전 선택 복원, 다른 시간정지 화면 중첩 거부, Setup 두 번과 HUD-3C·Flow-4 회귀를 검사한다.
- HUD-7C 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud7CVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 홈 나가기 확인 UI와 안전 행동 첫 포커스, Setup 두 번, Game Scene GUID와 HUD-7B·Flow-5 회귀를 검사한다.
- HUD-7C Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud7CPlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다. 확인 취소 시 같은 Run·일시정지·API 요청 0회를 유지하고, 확정 시 결과 저장·보상 없이 Run 상태를 정리해 Frontend 홈의 시간과 첫 포커스를 복원하는지 검사한 뒤 Editor를 종료한다.
- HUD-7D 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud7DVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 같은 캐릭터 재시작 버튼과 공용 확인 UI, Setup 두 번, Game Scene GUID와 HUD-7C 회귀를 검사한다.
- HUD-7D Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Hud7DPlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다. 취소 시 기존 Run ID·seed·진행을 유지하고, 확정 시 결과 저장 없이 같은 캐릭터와 새 Run ID·seed, 1층 1번 방·처치 0·빈 인벤토리로 시작하는지 검사한 뒤 Editor를 종료한다.
- Setting-1A 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup Setting-1A Audio`. `Assets/Audio`의 홈·전투·보스방 BGM(`BGM_Boss.mp3`)과 UI 클릭음을 임포트 규칙에 맞추고 Frontend·Game Scene의 영속 오디오 컨트롤러에 연결한다. 같은 경로의 음원 교체 후에도 이 메뉴를 다시 실행한다.
- 보스방 BGM·층 이동 암전: 보스 등장 연출이 시작되면 층 BGM이 0.25초에 멎고, VS 효과음이 울리고 0.5초 뒤 보스방 BGM이 0.6초에 걸쳐 들어온다(곡 도입이 길어 VS 꼬리와 겹쳐 시작한다. 연출을 VS 전에 건너뛰면 연출 끝에 바로 시작). 보스를 쓰러뜨리면 보스방 BGM이 2.5초에 걸쳐 사라지고 층 BGM이 다시 시작된다. 보스가 살아 있는 동안 보스방을 벗어나면(개발 패널 이동 등) 0.6초에 걸쳐 바뀐다. 보스방 포탈을 타면 대각선 띠가 왼쪽부터 차례로 화면을 덮고(`RoomTransitionWipe`, 게임 시간 정지), 암전 중 다음 층을 불러온 뒤 띠가 오른쪽으로 빠지며 열린다. Edit Mode 검증기의 `FloorAdvancePortal.TryEnter`는 암전 없이 즉시 층을 불러온다.
- Setting-1A 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Setting1AVerification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 두 번, 음원 임포트 설정, Scene별 단일 컨트롤러·두 Source, Scene GUID, BGM 라우팅과 저장 음량 계산을 검사한다.
- Setting-1A Play Mode: Unity `-batchmode -nographics -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Setting1APlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다. 실제 버튼 클릭음, 즉시 음량 적용, `Frontend → Game → Frontend` BGM 전환과 저장값 재로드를 검사한 뒤 Editor를 종료한다.
- Setting-1B 구성: Unity 메뉴 `Trickal Fan Game > Week 13 > Setup Setting-1B Display`. Frontend·Game 카메라와 두 UI 기준 프레임에 중앙 16:9 비율 제어를 중복 없이 구성하고 기본 빌드 화면을 1920×1080 테두리 없는 전체 화면, 크기 조절 불가 창으로 설정한다.
- Setting-1B 자동 구성·회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Setting1BVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 지원 해상도·저장 계약, 16:9·4:3·울트라와이드 뷰포트 계산, 두 Scene 구성, Setup 두 번과 Scene GUID를 검사한다.
- Setting-1B Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week13Setting1BPlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다. 설정 UI에서 1280×720 창 모드를 적용·재로드하고 Game Scene 전환 뒤 카메라와 HUD 기준 프레임을 검사한 뒤 Editor를 종료한다.
- Room-0 Basic 방 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room0RegressionVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 기존 Basic Prefab GUID, `16 × 9` 방과 `20 × 13` 격자, 카메라·문·안전 진입점·SpawnPoint, 고정 seed의 3층 결과, 양방향 이동·전투 클리어·재방문 상태를 함께 검사한다.
- Room-1 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Room-1 Profile and Template Contract`. 기존 Prefab이나 Scene을 수정하지 않고 `basic` Room Profile과 `basic-standard` Room Template 에셋을 생성·갱신한다.
- Room-1 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 재실행 GUID, Profile·Template 필드와 Prefab 좌표 일치, 누락·중복 ID 거부, Run 상태 분리와 전체 Room-0 회귀를 검사한다.
- Room-2 축별 카메라 경계: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Small·Basic 고정, Wide 가로, Tall 세로, Large 양축 추적과 극단 좌표 제한, 잘못된 입력 거부, 방 로컬 좌표 런타임 적용 및 Room-0~1 회귀를 검사한다.
- Room-3 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Room-3 Small Basic Wide Templates`. 기존 Basic Prefab을 보존하면서 Small `12 × 6.75`와 Wide `24 × 9` Profile·Prefab·Template을 생성·갱신한다.
- Room-3 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 재실행 GUID, 세 Template의 벽·문·안전 진입점·Encounter·SpawnPoint·카메라 계약, 필수 통로 침범 거부와 Room-0~2 회귀를 검사한다.
- Room-4 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Room-4 Seeded Template Selection`. Game Scene의 `FloorGenerator`에 콘텐츠 버전 1과 Small·Basic·Wide Template 카탈로그를 중복 없이 연결한다.
- Room-4 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 같은 seed·버전 결정성, 카탈로그 순서 독립성, RoomType·방향·AABB 필터, 128 seed의 세 Template 선택과 겹침 방지, 콘텐츠 버전 변화·누락 호환 실패 및 Room-0~3 회귀를 검사한다.
- Room-5 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Room-5 Runtime Room Transitions`. Room-4 카탈로그를 보존하고 런타임 조립기가 선택된 Small·Basic·Wide Prefab과 Profile을 사용하도록 준비하며 플레이어 물리 보간을 켜 Wide 카메라의 렌더 프레임 추적을 안정화한다.
- Room-5 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room5Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 세 크기의 실제 Prefab 인스턴스, 플레이어 물리 보간, 서로 다른 Profile 사이 양방향 이동과 반대편 안전 진입점, 현재 방 단독 활성화, 카메라 유효 경계, RunProgress·미니맵 실루엣 갱신, Setup 재실행과 Room-0~4 회귀를 검사한다.
- Encounter-1 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Encounter-1 Contract`. Small·Basic·Wide와 1~3층을 허용하는 추적형·원거리형·돌진형 단일 역할 Encounter 에셋을 생성·갱신하고 Game Scene의 `FloorGenerator`에 콘텐츠 버전 1 카탈로그를 연결한다.
- Encounter-1 자동 검증기는 2026-10-13에 제거했다. Encounter 3종만 있는 카탈로그를 기대했고, 현재 카탈로그는 `Week19Encounter4Verification` 이후 검증기가 확인한다.
- Encounter-2 구성: Unity 메뉴 `Trickal Fan Game > Week 14 > Setup Encounter-2 Mixed Encounters`. 역할 로스터를 기존 추적형·원거리형·돌진형 Prefab에 연결하고 `pressure-chaser-ranged`, `lane-charging-ranged`, `crossfire-ranged` 세 Encounter를 콘텐츠 버전 2 카탈로그로 구성한다.
- Encounter-2 자동 검증기는 2026-10-13에 제거했다. 사유는 Encounter-1과 같다.
- Encounter-3 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Encounter3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 2~3층 2웨이브 선택, 필수 적 전멸 경계, 웨이브 단일 시작·종료, 완료 웨이브 복원, 클리어 드롭 1회 추첨(검증용 100% 표), 재진입·방 재구성 중복 방지, Setup 재실행 GUID와 Room-0~5 회귀를 검사한다.
- Room-6 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room6Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Tall 세로·Large 양축 카메라, 1~3층별 Wide/Tall/Large 보스 후보, Template 층 범위, 512 seed 결정성·AABB 비겹침·후보 선택, Tall/Large Encounter 해석, Setup 재실행 GUID와 Encounter-3·Room-0~5 회귀를 검사한다.
- Room-7 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room7Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Large 중앙 고정 기둥의 비파괴·무드롭 계약, 네 방향 우회 통로, 플레이어 이동 sweep, 양쪽 투사체 사선, 추적 Rigidbody와 돌진 정지, 1,024 seed의 `pillar-crossfire` 호환 선택, Setup 재실행 GUID와 Room-0~6 회귀를 검사한다.
- Room-8 3층 Run 종합 자동 검증: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room8Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 256개 3층 seed의 Template·Encounter·웨이브 결정성과 전체 후보 노출, 이종 크기 좌우문 양방향 전환의 단일 활성 방·카메라 첫 프레임 제한, 부분 웨이브 복원과 층 재로딩 뒤 클리어·SP 보상 단일성을 Room-0~7 회귀와 함께 검사한다.
- Room-8 렌더 잔상 수동 확인: `FrontendScene`에서 Play 후 Wide/Large 방의 좌·우 카메라 추적 끝에서 Basic/Small/Tall 방으로 이동하고 다시 돌아온다. 전환 직후와 카메라 정지 뒤 모두 넘어온 쪽 화면 끝에 이전 방 사각형, 방 사이 빈 공간과 비활성 방이 보이지 않아야 한다. Game 카메라는 `SolidColor`와 배경 알파 `1`이어야 한다. Room-8 완료 시에는 이 화면 확인을 자동 Play Mode 검증과 함께 남긴다.
- Encounter-2 수동 확인: `FrontendScene`에서 Play 후 일반 전투방을 진행한다. 추적형+원거리형에서는 추적형이 접근하는 동안 원거리형에게 파고들 수 있어야 하고, 돌진형+원거리형에서는 돌진 예고 후 옆으로 피할 공간이 남아야 한다. 원거리형 3마리 방에서는 입장 위치에 투사체가 즉시 겹치거나 모든 회피 방향이 동시에 막히지 않아야 한다. 세 조합 모두 적이 출입구 위에 생성되지 않고 전멸 시 문이 열려야 한다.
- Room-8 물리 보간 Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week14Room8PlayVerification.RunBatch -logFile <로그 경로>`. `-quit`와 `-nographics`는 넣지 않는다. 별도 빈 Scene에서 실제 Room Prefab·문 트리거·보간 Rigidbody로 Wide/Large ↔ Basic/Small/Tall의 좌우 왕복 24개 전환을 실행하고, 첫 5프레임의 표시/물리 좌표 일치·안전 진입점·카메라 경계·단일 방 활성·보간 설정 보존을 검사한다. 게임 Run 생성이나 API 요청 없이 성공 0/실패 1로 자동 종료한다.
- Enemy-0 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Enemy0Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 세 일반 적 Prefab에 공유 행동 컨텍스트를 중복 없이 구성하고 GUID를 보존하며, 방 전투 시작·피격 경계, 감지 거리 밖 지속 추적, 플레이어·적 사망, 넉백, 방 비활성화 정리와 기존 추적형·원거리형·돌진형 행동 회귀를 검사한다.
- Enemy-3 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Enemy3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 두 번의 Prefab GUID·컴포넌트 단일성, 추격 → 방향 고정 예고선 → 돌진 → 회복 → 즉시 재추격, Large 방 대비 돌진 거리, 벽 충돌과 넉백·사망·방 비활성화 정리 및 Enemy-0~1·기존 적 밸런스 회귀를 검사한다.
- Enemy-4 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Enemy4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 기존 원거리 Prefab 보존과 신규 저격형 Prefab의 Setup 재실행 GUID·컴포넌트 단일성, 재배치 → 방향 고정 조준선 → 발사 → 회복, 근거리 사격, 선택적 좌우 이동, 시간·막힘 방향 반전, 플레이어보다 느린 후퇴, 넉백·사망·방 비활성화 정리 및 Enemy-0~1·기존 적 밸런스 회귀를 검사한다.
- 일반 적 임시 식별 색상 검증기는 2026-10-13에 제거했다. 원화 연결로 임시 색을 쓰지 않는다.
- Enemy-5 자동 검증기는 2026-10-13에 제거했다. 초기 스프라이트 연결과 Week 15 Encounter 구성을 기대했고, 원화는 `FairyKingdomArtworkVerification`, Encounter는 Week 19 이후 검증기가 확인한다.
- Boss-0 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Boss0Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 큰 임시 보스 Prefab의 GUID와 Setup 재실행 안정성, 콘텐츠 seed 기반 패턴 순서, 예고 → 실행 → 후딜 → 재사용 대기 시간 경계, 즉시 반복 방지, HP 3단계 HUD, 세 보스 Room Profile의 충돌 여유, 사망·방 비활성화 시 소환물·투사체 정리와 HUD-5 회귀를 검사한다.
- Boss-2 구성: Unity 메뉴 `Trickal Fan Game > Week 15 > Setup Boss-2 Saemaeum Vault`. 부스러기 Prefab을 보존하면서 사용자 에셋 `Boss_SaemaeumGeumgo.png`, 새마음금고 전용 Prefab, 접근 투척·연속 점프·보물 회복과 2페이즈 수치를 멱등 구성하고 Run 조립기의 2층 보스 슬롯에 연결한다.
- Boss-2 즉시 전투: `Trickal Fan Game > Debug > Open Boss-2 Test Room`을 선택하고 Play한다. 처음 실행하면 기존 ItemTestScene을 복사해 별도 `Assets/Scenes/Boss2TestScene.unity`를 만들고 새마음금고 한 마리만 시작 시 생성한다. 오른쪽 패널에서 플레이어와 살아 있는 보스의 현재/최대 HP를 함께 확인하며, `Heal / Reset HP`와 `Respawn Enemies`로 반복 테스트한다. 이후에는 해당 Scene을 직접 열어 Play해도 된다. `Debug > Verify Boss-2 Test Room`에서 참조·단일 보스 생성·HP 표시 대상·Scene GUID 유지 검사를 실행할 수 있다.
- Boss-2 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Boss2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 Prefab·사용자 Sprite GUID, 전용 런타임과 Tall Room 충돌 여유, 탄성 실루엣, 5회×5발 부채꼴 투척, 같은 seed의 1페이즈 3~5회·2페이즈 4~6회와 거리 4.8 점프, 착지 예고 정리·피해·넉백, 회복량 15와 1페이즈 무제한 재선택, 2페이즈 회복 제외·가속, 생성된 2층 보스방의 새마음금고 Prefab·Sprite 연결과 Boss-0~1·HUD-5 회귀를 검사한다.
- Boss-3 자동 구성·회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Boss3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 보스·4종 졸개 Prefab과 사용자 Sprite GUID, Large Room 충돌 여유, 가중 패턴 선택, 압박 공격 3회와 9/7.5초 절대 간격을 요구하는 내려찍기, 이동을 유지하는 2~3회 검격, 25/50/25%·25/30/45%의 1~3회 추적 대시와 연계 종료 뒤 0.3초 완전 정지, 원거리 2+근거리 2 소환과 최대 HP 15% 피해 재활성화, 황금 3방향 중첩 피해 치명 등급 3회(1층 기준 9칸), 3층 보스방 연결 및 Boss-0~2·HUD-5 회귀를 검사한다.
- Boss-4 구성·3층 Run 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week15Boss4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회와 Scene GUID 보존, 세 층 보스·Room Profile·Encounter 연결, 여러 seed의 3층 그래프, 1·2층 보상 단일 생성, 포털 층 이동, 최종 클리어 이벤트 1회와 재진입·재호출 중복 방지를 검사한다.
- Reward-1 선택 세션 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Reward1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Reward-0 후보 회귀와 함께 열린 후보의 재구성·원본 풀 순서 독립 복원, 선택 중 전투·방·층 이동 차단, 취소 시 차단 해제와 동일 후보 재개, Item 또는 회복의 단일 적용, 반복 입력·완료 보상 재방문 중복 방지와 Run 초기화를 검사한다.
- Reward-2 가디자인 구성: Unity 메뉴 `Trickal Fan Game > Week 16 > Setup Reward-2 Placeholder Cards`. `SampleScene`의 Game HUD에 `1920 × 1080` 기준 단색 Overlay와 교체 가능한 세로 카드 3장, 별도 `선택`·`취소` 버튼을 멱등 구성하고 종류·이름·등급·효과·스택 또는 회복 HP 필드와 마우스·키보드 입력을 연결한다.
- Reward-2 카드 UI 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Reward2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회와 Scene GUID, 활성 Item 전체·회복 카드 정보, 긴 문구 높이, 명시적 Navigation·포커스 범위·키보드 Submit·마우스 Pointer, 선택·취소와 동일 후보 재개, 색상 외 상태 표식, 확정 직후 Item HUD와 스탯 갱신을 검사한다.
- HP-1 반 칸 단위 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp1HealthUnitsVerification.VerifyRegressionBatch -logFile <로그 경로>`. 플레이어 시작 10단위(5칸), 적 피해 등급·층 단위표와 최소 1칸, 회복·방어막 단위 내림, 최대 HP 비례 최소 1단위, 풍선 갑옷 +1칸·방어막 3칸, 적 HP 연속값 유지를 검사하고 영향받는 적·보스·아이템·HUD-1·Reward 검증기 25개를 함께 실행해 실패 수를 비정상 종료로 반환한다. 단일 규칙 검사는 메뉴 `Trickal Fan Game > HP > Verify HP-1 Health Units`를 사용한다.
- HP-2 하트 HUD 구성·검증: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp2HeartHudVerification.SetupAndVerifyBatch -logFile <로그 경로>`. HUD-1 → HUD-2 Setup을 두 번 실행해 `Survival HUD`의 HP 게이지를 `HP Hearts` 줄로 교체하고, 반 칸 채움·최대 HP 증가·방어막 파란 하트·아이콘 축소와 HUD-1·2 검증을 실행한다. 하트 Sprite는 `Assets/Art/UI/HudHeart.png`에 없을 때만 생성하므로 최종 아트로 같은 경로를 교체하면 된다. 메뉴는 `Trickal Fan Game > HP > Setup HP-2 Heart HUD` / `Verify HP-2 Heart HUD`.
- HP-2 넓은 회귀: Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp2HeartHudVerification.VerifyBatch -logFile <로그 경로>`. HUD-1, HUD-2~5, HUD-7D, Setting-1C, Reward-2·3 SetupAndVerifyBatch와 HP-1·HP-4 검증을 함께 실행한다. 다른 Setup도 다시 실행하므로 Room Prefab·FrontendScene·ProjectSettings의 무관한 재직렬화 변경이 생길 수 있어, 실행 뒤 `git status`로 확인하고 되돌린다.
- HP-3 아이템 효과 구성·검증: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp3ItemEffectsVerification.SetupAndVerifyBatch -logFile <로그 경로>`. Phase G-1 아티팩트 계약 Setup과 아티팩트 설명 글리프 추가를 두 번 실행한 뒤, 코미의 베개(26: 2처치마다 반 칸, 스택당 -1)·광기의 가면(27: 공격력 20%)·풍선 갑옷(+1칸) 에셋과 설명, 기존 10·14번 계산식 유지, Phase G-1 계약, HP-4, HP-1 회귀 25개를 검사한다. 메뉴는 `Trickal Fan Game > HP > Setup HP-3 Item Effects` / `Verify HP-3 Item Effects`.
- HP-5 적 쪽 10배 검증: 메뉴 `Trickal Fan Game > HP > Verify HP-5 Enemy Scale` 또는 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp5EnemyScaleVerification.WideRegressionBatch -logFile <로그 경로>`. 적·보스·장애물 Prefab 15종 HP(×10), 새마음금고 회복 150, 코드 기본값과 플레이어 Scene 4개의 공격력 10·HP 10단위를 검사한 뒤, 적 HP·플레이어 피해·적 회복을 다루는 정적 `Verify()` 49개를 차례로 실행해 PASS/FAIL/SKIP을 기록하고 실패가 있으면 비정상 종료한다. 2026-09-28 기준 Scene Setup 선행이 필요한 `Week8FloorDifficulty`·`Week14Encounter1~3`·`Week14Room7~8`과 기존 실패 `Week6Item`·`Week15Enemy0`·`Week15Enemy2`·`Week15Enemy5`·`Week15Boss4`(실행 순서에 따른 Run seed 고정) 11개는 HP-5 이전 기준선에서도 실패한다.
- HP-4 생명의 보석 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Hp4LifeGemVerification.VerifyBatch -logFile <로그 경로>`. HP 30% 이하 진입 시 1회 발동, 최대 HP 45% 내림 단위를 3초에 걸쳐 반 칸씩 지급, 임계치 아래 획득 시 즉시 시작, 치명타 피격 미발동, 사망 시 중단, 2번째 스택 거부, 풍선 갑옷과의 최대 HP 연동을 검사하고 Content-0 계약과 HP-1 회귀를 함께 실행한다. 단일 검사는 메뉴 `Trickal Fan Game > HP > Verify HP-4 Life Gem`.
- Reward-3 방·보스 연결 구성: Unity 메뉴 `Trickal Fan Game > Week 16 > Setup Reward-3 Room Integration`. 모든 Room Prefab의 보물방 중앙에 상호작용 마커와 `[E] 보상 선택` 안내를 구성하고, 활성 아티팩트·스펠 통합 풀을 보물방 선택 보상과 1·2층 보스 단일 Pickup에 연결한다.
- Reward-3 통합 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Reward3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Reward-0~2 회귀, Setup 2회와 Scene GUID, 보물방 진입 시 자동 미표시·중앙 상호작용·취소 후 동일 후보 재개·선택 후 단일 지급·재구성 복원, 1·2층 보스의 통합 풀 Pickup 하나와 즉시 포털 해제·중복 방지, 최종 보스 무보상을 3층 연속 Run으로 검사한다.
- Spell-1 스펠 효과 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Spell1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 세 스펠의 공통 획득·스택 상한, 시작방·보물방·클리어한 방 비소비, 다음 미클리어 전투방 기본 공격 10% 단일 소비, 미클리어 보스방 공격속도·이동속도 조건과 클리어·재방문 해제, 새 Run 초기화 및 Phase G 단순·조건부 효과·HP-4 회귀를 검사한다.
- Artifact-1 아티팩트 효과 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Artifact1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 생명의 보석 층당 1회 반 칸 분할 회복, 30KG 케틀벨 2스택의 스킬 피해 증가·이동속도 감소, 날씨는 맑음 카드의 실제 기본 근접/투사체 9회·10회 경계와 비치명 공격력 150% 번개, 스킬·오라·번개 비집계, 번개 처치·새 Run 초기화 및 Phase G·Spell-1 회귀를 검사한다.
- Test-1 명확한 피드백 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Test1FeedbackVerification.SetupAndVerifyBatch -logFile <로그 경로>`. 망원경 2~6m 거리 보정, 돌진몹 경량 접촉 피해와 강한 돌진 피해 분리, 생명의 보석 층당 1회, 고학년 Q 취소·80% 쿨타임, 광기의 가면 2.5m 범위와 Scene Gizmo 표시를 검사한다.
- Test-0 전체 자동 회귀: Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week16Test0Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Reward-0~3, Spell-1, Artifact-1, 방 생성 결정성·보상 취소와 재방문 상태·중복 입력 방지·스택 상한·획득 순서 Run 기록 및 HP-1~5 핵심 계약을 한 번에 검사한다. Backend의 전체 Jest와 `pnpm build`, Web의 `pnpm lint`와 `pnpm build`, HP-5 넓은 회귀 기준선 비교는 별도로 함께 수행한다.
- Resource-0 체력 회복 픽업: 메뉴 `Trickal Fan Game > Week 17 > Setup Resource-0 Health Pickup`이 `Assets/Prefabs/HealthPickup.prefab`을 GUID를 보존하며 멱등 구성한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week17Resource0Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID·컴포넌트 단일성, `Pickup` 레이어가 Player·Environment·Pickup과만 충돌하는지, 1칸 회복·최대 HP/반 칸 부족 시 미획득·단일 지급·사망/플레이어 외 충돌 무시를 검사한다. 수동 확인은 `Trickal Fan Game > Debug > Open or Create Item Test Room`으로 테스트방을 열어 프리팹을 연결한 뒤 Play하고, 패널의 `Spawn Heart`로 하트를 만들어 최대 HP에서 밀리기만 하는지, `HP -1.5 Hearts` 후 1개만 획득되고 남은 반 칸 상태에서 다음 하트가 밀리는지, 적과 투사체가 하트를 통과하는지 확인한다.
- Resource-1 골드·열쇠·폭탄 픽업(Gold-0 이전 이름 엘리프, 프리팹 경로 유지): 메뉴 `Trickal Fan Game > Week 17 > Setup Resource-1 Run Resource Pickups`가 `Assets/Prefabs/ElifPickup.prefab`, `KeyPickup.prefab`, `BombPickup.prefab`을 GUID를 보존하며 멱등 구성한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week17Resource1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID·컴포넌트 단일성, 픽업 1개 획득·99 상한과 초과분 버림·99일 때 미획득·단일 지급·플레이어 외 충돌 무시·Run 종료 후 미획득·`ResetProgress`와 새 Run의 0개 시작을 검사한다. 수동 확인은 `Trickal Fan Game > Debug > Open or Create Item Test Room`으로 프리팹을 연결한 뒤 Play하고, 패널의 `Spawn Gold/Key/Bomb`으로 1개씩 늘어나는지, `+98 All` 후 한 번 더 주워 99에서 멈추고 그다음 픽업은 밀리기만 하는지, 적과 투사체가 픽업을 통과하는지 확인한다.
- Resource-3 방 클리어 드롭: 메뉴 `Trickal Fan Game > Week 17 > Setup Resource-3 Room Clear Drops`가 `Assets/Items/Drops/room-clear-drop-table.asset`(33%, 하트 30·SP 30·골드 20·열쇠 12·폭탄 8, 드롭 ID는 `elif` 유지)을 멱등 구성하고 Game Scene의 `RoomGraphAssembler`에 연결하며, 삭제한 `PlayerSPDropper`가 남긴 Missing Script를 Game·Item Test·Boss Test·Boss-2 Test Scene의 플레이어에서 제거한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week17Resource3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 표 계약, 30000 seed의 드롭률·후보 비율과 seed 재현, 클리어 1회 추첨·재방문/드롭 없음 결과의 재추첨 방지, 실제 Game Scene assembler의 방별 드롭 seed와 층 재로드 후 재추첨 방지, 자원 드롭의 Run 연결, SP 드롭퍼 제거와 Phase C 회귀를 검사한다. 수동 확인은 Game Scene에서 전투방 여러 개를 클리어해 약 3번에 1번꼴로 방 중앙에 하트·SP·골드·열쇠·폭탄 중 하나가 떨어지는지, 적 처치로는 SP가 나오지 않는지, 클리어한 방을 다시 들어가도 추가 드롭이 없는지 확인한다.
- 주의: `Week14Encounter3Verification.SetupAndVerifyBatch`처럼 Week 14 Setup을 다시 실행하는 배치는 현재 Game Scene의 Room Template·Encounter 카탈로그(`roomContentVersion` 2, `encounterContentVersion` 6)와 Encounter/Room 에셋을 옛 구성으로 되돌린다. 검증만 필요하면 Setup이 없는 `Verify`를 쓰고, 실행했다면 변경된 에셋과 Scene을 되돌린다. Room-7/8 `Verify`는 HEAD 기준에서도 `roomContentVersion` 전제 조건으로 실패한다.
- Obstacle-0 적 장애물 우회: 메뉴 `Trickal Fan Game > Week 18 > Verify Obstacle-0 Enemy Obstacle Avoidance`. 기존 적 검증까지 함께 돌리는 배치는 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week18Obstacle0Verification.VerifyWithEnemyRegressionsBatch -logFile <로그 경로>`. 직선 우선 이동, 단일·컵 모양 장애물 우회 경로가 장애물 안으로 들어가지 않고 도착하는지, 경로 결정성, 갇힘 시 직선 복귀, 사선 판정, 원거리형·저격형의 사격 보류와 우회, 돌진형의 직선 확인 후 예고와 예고 종료 시 막힘 회복, 장애물 입사각 `80°` 경계의 접선 미끄러짐과 정면 충돌 정지, 진입·유지 충돌 콜백과 반복 스침의 접선 안정성을 검사하고, 빈 Scene에서 Phase E-1~4와 Week 15 Enemy-1·4 적 검증을 함께 돌린다. Week 15 Enemy-0·2·3·5 검증은 현재 프리팹·추적 기본값과 맞지 않아 실패하므로 제외했다. Enemy-0은 HEAD 코드에서도 기본 추적 1.1초 때문에 즉시 예고하지 않고, Enemy-2·3·5는 Obstacle-0이 건드리지 않는 프리팹 값(레거시 보스 컴포넌트, 추적 시간, 스프라이트 색) 검사에서 멈춘다. 수동 확인은 고정 기둥 방(`pillar-crossfire`)에서 기둥 뒤에 서서 추적형·돌진형이 기둥을 돌아오는지, 원거리형이 기둥 너머로 쏘지 않고 옆으로 돌아 나오는지 확인한다. 돌진형은 벽·장애물을 거의 평행하게 스칠 때만 남은 돌진 시간 동안 벽을 따라 이동하고, 이전 돌진 뒤 벽 접촉이 유지된 상태에서도 같은 판정을 반복하며, 정면·모서리·문 충돌에서는 즉시 회복해야 한다.
- Obstacle-1 파괴 가능한 장애물: 메뉴 `Trickal Fan Game > Week 18 > Setup Obstacle-1 Destructible Obstacle`이 `Assets/Prefabs/DestructibleObstacle.prefab`과 `Assets/Items/Drops/obstacle-basic-drop-table.asset`(3%, 하트 25·SP 25·열쇠 10·폭탄 8·골드 30·구덩이 2)을 GUID를 보존하며 멱등 구성한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week18Obstacle1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. 프리팹 계약과 레이어 충돌, 적 이동·사선 차단, 공격력과 무관한 4타 파괴, 근접·투사체·저학년 스킬·궁극기 타격과 중복 방지, 적 투사체·돌진 미집계, 20만 seed 드롭률·후보 비율과 seed 재현, 구덩이 무드롭, 1회 드롭과 방 재구성 시 파괴 유지, Resource-3 회귀를 검사한다. 장애물을 방에 배치하는 수동 확인은 Obstacle-2 Layout 이후에 한다.
- Obstacle-2 장애물 Layout: 메뉴 `Trickal Fan Game > Week 18 > Setup Obstacle-2 Obstacle Layouts`가 Large 크기의 `large-cover-blocks`·`large-split-lanes`·`large-scattered-rubble` Template과 `room-large-*.prefab`을 GUID를 보존하며 멱등 구성하고, Obstacle-1 장애물 프리팹을 중첩 인스턴스로 배치한 뒤 기둥 방과 함께 Game Scene 카탈로그(Room 콘텐츠 버전 4)에 등록한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week18Obstacle2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 두 번 실행 후 GUID 보존, 빈 방·기둥 방과 같은 Large Profile, Layout 전용 SpawnPoint, 장애물 ID·위치·4타 프리팹 계약, 겹침·필수 통로·도달성·원거리 사선(35%) 검증, 실제 콜라이더에서 적 A\* 경로 교차 확인, 빈 방이 받는 Encounter를 모든 Layout이 받는지, 8종 위반(겹침, 문 통로 막힘, SpawnPoint 덮음, 진입점 고립, 시야 없는 SpawnPoint, 격자 이탈, 영역 이탈, ID 중복)의 명시적 실패와 Room 카탈로그·층 생성 실패, 1024 seed 안의 결정적 선택과 다섯 Large Template 노출을 검사한다. 수동 확인은 `FrontendScene`에서 Play 후 Large 방에서 장애물이 문과 통로를 막지 않는지, 4타에 부서지는지, 추적형·원거리형이 장애물을 돌아오는지 본다. Room-7 검증은 현재 Encounter 카탈로그에 `pillar-crossfire`가 없어 Obstacle-2와 무관하게 실패한다(2026-09-29 확인). Room-8 검증도 Encounter 5종을 가정하므로 같은 원인으로 실패할 수 있다.
- Obstacle-3 장애물 방 적 끼임 Play Mode: Unity `-batchmode -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week18Obstacle3PlayVerification.RunBatch -logFile <로그 경로>`. `-quit`는 넣지 않는다(검증기가 성공 0/실패 1로 종료). 메뉴 `Trickal Fan Game > Week 18 > Play Verify Obstacle-3 Enemies Never Stall In Obstacle Rooms`는 끝나면 Play Mode만 종료한다. 먼저 Edit Mode에서 원거리형 후퇴(직선·45°·몰림 시 제자리 사격)를 확인하고, Game Scene 생성기로 seed를 늘려 가며 장애물 Layout 3종과 기둥 방마다 Encounter가 붙은 방 5개씩을 모은 뒤 빈 Scene의 Play Mode에서 실제 Room Prefab·적 Prefab·RoomController 웨이브를 4배속으로 돌린다. 방마다 플레이어가 연결된 문 입구와 SpawnPoint에서 가장 많이 가려지는 장애물 뒤 엄폐 위치에 각각 서 있고, 모든 적이 생성 후 20초 안에 공격(근접 예고·접촉, 사격, 돌진 예고)에 도달하고 중심이 장애물 안에 들어가지 않으며 모든 웨이브가 클리어되는지 검사한다. 실행별 가장 늦은 첫 공격 시간과 클리어 시간이 로그에 남는다. 수동 확인은 장애물 Layout 방에서 장애물 뒤에 붙어 서서 원거리형이 가까이 와도 등 뒤 장애물에 밀착한 채 멈추지 않고 옆으로 빠지거나 사격하는지, 추적형·돌진형이 돌아오는지 본다.
- Spawn-1 SpawnPoint 배치 역할: 메뉴 `Trickal Fan Game > Week 19 > Setup Spawn-1 Placement Roles`가 모든 Room Template의 SpawnPoint에 근접 압박·후방 사격·돌진 경로 역할을 멱등 저장하고 Encounter 콘텐츠 버전을 6으로 올린다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Spawn1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회와 Scene·Template GUID 보존, 전체 Normal Layout의 역할 계약, 추적·고속형/원거리·저격형/돌진형 역할 매핑, 그룹 및 명시 SpawnPoint의 부적합 배치 거부, 512 seed의 결정적 Encounter 선택과 모든 웨이브의 역할 적합성을 검사한다.
- Spawn-2 스폰 위치별 가중치 후보: 메뉴 `Trickal Fan Game > Week 19 > Setup Spawn-2 Weighted Spawn Candidates`가 프로필별 `pressure`·`crossfire` Encounter 10개, 일반 원거리형 임시 Prefab `QuickRangedFairy`, 역할 로스터와 Encounter 콘텐츠 버전 7을 멱등 구성한다. 일반 원거리형은 선호 거리 5.6(저격형의 70%)에서 이동 속도 3.25로 한 방향 선회하며, 플레이어 속도를 최대 0.25초까지 짧게 예측해 0.4초 간격 3발 60% / 4발 40% 묶음을 이동 사격한다. 마지막 탄 직후 정지해 1.5초 쉰 뒤 다음 묶음과 함께 이동을 재개한다. 피해 등급은 Tune-1 상수(약)를 따르며 전용 아트 전까지 저격형 Sprite를 다른 색으로 표시한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Spawn2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID, 짧은 이동 예측 사격, 3/4발 경계, 마지막 탄 직후 정지와 1.5초 휴식, 장애물 때만 선회 반전, 잘못된 후보 계약 거부, Small/Basic/Wide/Tall/Large 저격 비율 10/20/50/50/60%, 동일 seed 결정성, 모든 후보 노출, 생성 노드의 선택 결과 보존, 256 생성 그래프와 실제 웨이브 바인딩을 검사한다.
- Difficulty-1 방 난이도: 메뉴 `Trickal Fan Game > Week 19 > Setup Difficulty-1 Room Difficulty`가 `Assets/Encounters/room-difficulty-table.asset`(위협 점수 추적 2·고속 3·원거리 3·저격 4·돌진 4, 쉬움 ≤11·보통 12~15·어려움 ≥16, 층별 상한 18/20/22, 거리 곡선 40/45/15 → 10/40/50), `pressure` 10~14·`crossfire` 15~19 선언 위협 범위, 장애물 Layout 7종의 +1 보정과 Encounter 콘텐츠 버전 8을 멱등 구성한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Difficulty1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID, 표 값과 잘못된 표 5종 거부, 선언 범위 위반·미선언 시 Encounter 검증과 층 생성 실패, Layout 보정, 거리 곡선 보간, 층 범위를 채울 후보가 없을 때의 명시적 실패, 512 seed의 방 점수·등급·거리 저장과 64 seed 결정성, 목표 등급 또는 가장 가까운 가능 등급 선택, 먼 방 어려움 비율 증가와 가까운 방 어려움 존재를 검사한다.
- Tune-1 원거리 적 밸런스: 메뉴 `Trickal Fan Game > Week 19 > Setup Tune-1 Ranged Enemy Balance`가 `QuickRangedFairy` 체력 20·투사체 피해 등급 약과 `HighBloodSugarFairy` 투사체 속도 11, `ChargingEnemy` 돌진 속도 9.5를 멱등 구성한다. 값은 `Week19Tune1Setup` 상수에 있으며 Spawn-2·Enemy-3·Enemy-4·E-4 Setup도 같은 상수를 쓰므로 재실행해도 되돌아가지 않는다. 저격형 탄속·돌진 속도를 조정할 때는 `SniperProjectileSpeed`·`ChargingDashSpeed`를 바꾸고 Setup을 다시 실행한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Tune1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID, 1층 공격력 10 기준 정확히 2타 처치, 1층 투사체 하트 1칸, 저격형 탄속이 이전 7과 일반 원거리형보다 빠르고 체력 30·강 등급 유지, 돌진 속도가 이전 8보다 빠르고 돌진 거리 6 이상 12 미만·체력 70·강 등급 유지를 검사한다.
- Door-1 문 통과 판정: 메뉴 `Trickal Fan Game > Week 19 > Setup Door-1 Doorway Passage`가 `Assets/Rooms/Prefabs`의 모든 Room Prefab 문 슬롯 전환 트리거를 문 방향 길이 `RoomLayout.TransitionLength`(1.6, 입구 2.4의 66.7%)로 멱등 구성한다. Room-F5 Setup(`Week8GridFloorSetup`)도 같은 상수를 쓰므로 재실행해도 되돌아가지 않는다. 트리거에 닿아도 플레이어 중심이 트리거 폭 안에 있어야 통과하며(`RoomDoorway.ContainsPassageCenter`), 통과 뒤 무적 0.75초와 들어온 문 재통과 금지 0.4초는 `RoomGraphController`의 `doorwayInvulnerabilityDuration`·`returnDoorwayBlockDuration` 직렬화 값이다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Door1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID, 모든 Room Prefab 트리거 크기·위치, 열린 문 장벽 면이 트리거 안에 있어 밀면 닿는지, 안전 진입점이 트리거 밖인지, 좌우·상하 문의 중심 폭 판정, 폭 밖 중심 접촉 거부, 통과 무적 0.75초, 들어온 문만 차단·다른 문 허용·만료 후 허용·층 초기화 시 해제를 검사한다. 수동 확인은 `FrontendScene`에서 Play 후 문 옆 벽을 따라 미끄러질 때 넘어가지 않는지, 문 중앙으로 밀면 넘어가는지, 넘어간 직후 바로 되돌아가지 않는지, 적이 문 앞에 있을 때 진입 직후 피해를 받지 않는지 본다.
- Encounter-4 적 수 확장: 메뉴 `Trickal Fan Game > Week 19 > Setup Encounter-4 Expanded Encounters`가 Normal Room Template 13종의 SpawnPoint를 기존 1~3번 뒤에 추가(Small 4, Basic·Wide·Tall 5, Large 6)하고 방 Prefab의 `Spawn N` Transform과 RoomController 목록을 맞추며, 난이도 표에 방 전체 2~7·웨이브당 4·후방 사격 3 제한을 넣고, 프로필별 `swarm`·`elite-pair` Encounter 10개와 Encounter 콘텐츠 버전 9를 멱등 구성한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week19Encounter4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 GUID와 `Spawn N` 개수 유지, 기존 1~3번 좌표·역할 보존, Layout 검증, 선언 위협과 규모 제한, 잘못된 규모 4종의 명시적 실패, 15가지 출입구 조합의 `swarm`·`elite-pair` 배치, 512 seed의 적 수 2~7·웨이브 4 이하·지점 중복 없음과 네 조합 선택, 64 seed 결정성, 실제 웨이브 바인딩을 검사한다. Room-3·Room-6·Obstacle-2 Setup을 다시 실행하면 해당 방의 SpawnPoint가 3개로 돌아가므로 Encounter-4 Setup을 다시 실행한다(Spawn-1·Spawn-2 Setup은 추가 지점 역할과 추가 Encounter를 보존한다).
- Special-1 잠긴 보물방: 보물방은 독립 seed의 50% 후보로 잠기되, 보물방을 제외해도 시작방에서 보스방까지 갈 수 있는 선택 경로에서만 잠긴다. 잠긴 보물방 방향의 황금색 문에 닿으면 열쇠 1개를 자동 소비해 Run 동안 영구 해제하며, 열쇠가 없으면 통과하지 않는다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Special1Verification.Verify -logFile <로그 경로>`. 512 seed 결정성·잠김/열림 노출·필수 보스 경로 우회, 열쇠 부족·정확히 1개 소비·Run 종료 후 소비 차단, 중복 소비 방지와 층 재구성 뒤 해제 상태 복원을 검사한다. 수동 확인은 `FrontendScene`에서 Play 후 열쇠 없이 황금색 보물방 문이 열리지 않는지, 열쇠를 얻고 다시 닿으면 1개만 줄며 진입하는지, 나갔다 다시 들어갈 때 추가 소비가 없는지 확인한다.
- Special-2 플레이어 폭탄: 메뉴 `Trickal Fan Game > Week 20 > Setup Special-2 Player Bomb`이 `Assets/Prefabs/PlacedBomb.prefab`과 Game Scene 플레이어의 단일 `PlayerBombController`를 GUID를 보존하며 멱등 구성한다. `F`를 누르면 폭탄 1개를 즉시 소비해 현재 위치에 설치하고, 0.75초 뒤 반경 1.6(Obstacle-6에서 2.5 → 2, Tele-0에서 2 → 1.6)에서 적에게 고정 30 피해, 플레이어에게 1칸(2 단위) 자해, 파괴 가능한 장애물 즉시 파괴를 한 번 적용한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Special2Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 Scene·Prefab GUID와 컴포넌트 단일성, 빈 자원·대기 중 중복·보상 선택·궁극기·사망·Run 종료 거부, 정확한 1개 소비·퓨즈 경계·범위 안팎·복수 콜라이더 단일 피해·자해·장애물 상태 보존을 검사한다. 수동 확인은 `FrontendScene`에서 Play 후 폭탄을 획득해 `F`로 설치하고, 0.75초 뒤 주황색 반경 표시와 함께 근처 적·플레이어·장애물에만 효과가 적용되는지, 설치 중 연타해도 하나만 소비되는지 확인한다.
- Special-3 비밀방: 메뉴 `Trickal Fan Game > Week 20 > Setup Special-3 Secret Rooms`가 `Assets/Prefabs/SecretPit.prefab`(Pickup 레이어 트리거)을 GUID를 보존하며 멱등 구성하고, 기본 짱돌·마리 폭탄박스 드롭 표의 `pit` 후보를 이 Prefab에 연결하며, Room 콘텐츠 버전 6·Encounter 콘텐츠 버전 10으로 올린다. 층마다 독립 seed 50%로 비밀방(보물방과 같은 3택1 보상, Basic `16 × 9`)을 하나 추가하며, 시작방·보스방과 닿지 않는 빈 칸 중 인접 방이 가장 많은 칸에 두고 닿는 방 전부와 숨김 통로로 잇는다. 폭탄 폭발 반경이 닿은 벽의 통로만 열리고, 폭탄으로 열린 통로는 양쪽에서 동일하게 열린다. 보상 비밀방·교단방·골디 상점의 사다리는 구덩이로 진입했을 때 귀환 경로를 갖는다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Special3Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 Prefab·Scene GUID, 드롭 표 가중치·구덩이 연결, 512 seed×3층의 결정성·최대 1개·약 50% 생성·인접 최다 칸·시작/보스 비인접·숨김 통로가 보스 거리를 줄이지 않음, 비밀방 없는 층의 구덩이 재가중, 폭탄 범위 밖 미개방·닿은 벽만 개방·양쪽 동시 개방, 폭탄으로 연 문을 통과해도 다른 문은 밀폐 유지, 구덩이 진입 시 문 밀폐 유지와 사다리 귀환, 전투방 구덩이 진입 시 출발 방 리셋과 구덩이 가장자리 접촉 거부, 발견 후 구덩이 지름길, 층 재구성 뒤 통로·구덩이 복원을 검사한다. 수동 확인은 `FrontendScene`에서 여러 seed로 Play해 비밀방 인접 벽에 폭탄을 터뜨리면 갈색 통로가 열리고 미니맵에 비밀방(`H`)이 그때 나타나는지, 구덩이 중앙을 밟으면 비밀방 중앙보다 조금 아래에 떨어지고 비밀문은 닫혀 있는지, 사다리 앞에서 `E`를 누르면 같은 구덩이 옆으로 돌아오는지, 비밀방 보상 3택1이 한 번만 지급되는지 확인한다. 비밀방 seed·폭탄·구덩이는 아래 Game Scene 개발 패널(`F1`)로 준비하되, 벽 위치 강조를 끈 상태로도 한 번 확인한다.
- Special-4 상점: 메뉴 `Trickal Fan Game > Week 20 > Setup Special-4 Shop`이 `Assets/Rooms/Definitions/shop-standard.asset`(RoomType Shop), `Assets/Items/Shop/shop-catalog.asset`(가격표), `Assets/Prefabs/ShopRoom.prefab`(Shop-0 이후 시스트 1명, Pickup 레이어 트리거. 이전에는 상품대 4개)을 GUID를 보존하며 멱등 구성하고, Basic 템플릿에 Shop 타입을 허용하며, Game Scene 생성기 정의 목록·Room 콘텐츠 버전 7·Encounter 콘텐츠 버전 11과 조립기의 상점 참조를 설정한다. 층마다 독립 seed 60%로 시작방·일반 전투방 옆에 열쇠 잠금 상점을 붙이고, 아티팩트 3개(일반 10·고급 15·희귀 20·영웅 25 골드)와 소모품 3개를 판다(Shop-0 이전에는 2개 + 2개). 소모품은 딸기맛 캡슐(하트 픽업, 3)·열쇠(5)·폭탄(5)·소다맛 캡슐(SP 픽업, 3, 2026-11-13 추가) 중 서로 다른 3개다. 이름·가격만 바꿀 때는 Scene·Prefab을 건드리지 않는 `Trickal Fan Game > Week 20 > Setup Special-4 Shop Catalog`(`Week20Special4Setup.SetupCatalog`)로 카탈로그와 글꼴 글리프만 갱신한다. 자동 검증은 Unity `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Special4Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 Prefab·카탈로그·정의·Scene GUID, 가격표와 픽업 연결, 시스트 트리거·이름·안내 문구와 옛 상품대 제거, 512 seed×3층의 결정성·최대 1개·약 60% 생성·마지막 번호의 막다른 잠금 방·상점 없는 생성기와 기존 방·통로 동일, 비밀방 비연결, 재고의 결정성·서로 다른 상품·등급 가격·부족 시 소모품 보충, 열쇠 없는 진입 거부·1개 소비, 골드 부족 거부, 아이템 1회 구매·재구매 거부, 소모품 바닥 드롭, 층 재구성 뒤 재고·판매 상태·열린 문·골드 유지, Run 종료 후 구매 거부를 검사한다. 수동 확인은 `FrontendScene`에서 Play하고 개발 패널(`F1`)의 `Find shop F1`·`Restart Run with this seed`·`+10 Key/Gold`·`Go to shop door`로 상점 문 앞에 가서, 미니맵 `$`와 황금색 문을 확인한다. 상점 안의 구매 화면 확인은 아래 Shop-0 항목을 따른다.
- Game Scene 개발 패널: Editor Play 또는 Development Build의 Game Scene에서 `F1`로 연다(정식 빌드 제외, Setup 불필요). `Find secret F1`·`Find shop F1`·`Find Goldi shop F1`이 입력한 seed(비어 있으면 현재 seed) 다음부터 1층에 비밀방·상점·골디 상점이 있는 seed를 찾고, `Restart Run with this seed`가 그 seed로 Run을 다시 시작한다(Frontend를 거치지 않고 Game Scene을 직접 Play한 경우 씬을 다시 로드). `+10 Bomb/Key/Elif`, `Full HP/SP`, `Invulnerable`, `Kill current wave`(방의 정상 사망 처리로 웨이브·클리어·보상 진행), `Show secret room and walls`(미니맵에 비밀방·숨김 통로 표시, 닫힌 비밀 벽을 분홍색으로 강조), `Next broken obstacle drops a pit`(비밀방이 있는 층에서 다음 첫 파괴 1회만 구덩이, 층 재구성 시에는 원래 드롭 결과로 복원), `Go to secret neighbor`/`Go to secret room`(전투 중이 아닐 때 방 이동, 비밀방 진입은 실제 발견으로 처리), `Go to shop door`(상점 문이 있는 방으로 이동), `Boss F1`/`Boss F2`/`Boss F3`(전투 중이 아닐 때 해당 층을 포탈과 같은 경로로 로드한 뒤 보스방으로 이동. 앞 층을 건너뛰거나 이전 층으로 돌아갈 수 있고, 아이템 없이 도착하므로 필요하면 `Invulnerable`·드롭 버튼을 함께 쓴다)를 제공한다. 훅 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20DevPanelVerification.Verify -logFile <로그 경로>`. 보스방 이동은 Game Scene의 생성 층이 필요해 별도 진입점 `Week20DevPanelVerification.VerifyBossJumpBatch`(Game Scene을 열고 3→1→2층 보스방 이동, 같은 방·전투 중 거부, 전투 시작 시 보스 소환을 검사. 저장하지 않음)로 검증한다.
- Obstacle-4 요정왕국 장애물·Layout: 메뉴 `Trickal Fan Game > Week 20 > Setup Obstacle-4 Fairy Kingdom Obstacles and Layouts`가 기존 Large 장애물 Layout 3종과 신규 Small·Basic·Wide·Tall Layout 4종의 짱돌을 특수 장애물 후보 슬롯으로 구성한다. 장애물 방마다 seed로 40%를 추첨해 최대 한 슬롯만 분홍색 `marie-bomb-box`로 바꾸며, 상자는 20% 확률로 폭탄 가중치 60인 전용 표를 사용한다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Obstacle4Verification.SetupAndVerifyBatch -logFile <로그 경로>`, 기존 장애물·난이도·Encounter·폭탄까지 포함한 회귀는 `VerifyWithRegressionsBatch`를 사용한다. 수동 확인은 `FrontendScene`에서 여러 seed로 Play해 네 크기의 신규 Layout이 실제로 나오고, 문과 필수 통로가 열려 있으며, 한 방에 분홍색 마리 상자가 두 개 이상 나오지 않고 일반 짱돌보다 폭탄을 체감상 자주 주는지 확인한다.
- Move-1 벽 비빔 저항 제거: 메뉴 `Trickal Fan Game > Week 20 > Setup Move-1 Frictionless Actors and Player Collider`가 `Assets/Settings/FrictionlessActor.physicsMaterial2D`(마찰 0, 반발 0)를 Physics2D Default Material로 지정하고, 플레이어가 있는 4개 Scene의 플레이어 `CircleCollider2D` 반지름을 0.5로 맞춘다(0.38도 시험했으며 마찰 제거 단독 효과를 확인하는 중). 재질을 지정하지 않은 플레이어·적·장애물 콜라이더 전체에 적용된다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week20Move1Verification.SetupAndVerifyBatch -logFile <로그 경로>`. Setup 2회 재질 GUID 보존, Default Material 연결, 마찰 있는 재질로 덮어쓴 액터 Prefab 부재, 4개 Scene 플레이어 반지름, 벽 대각선 비빔 시뮬레이션에서 접선 속도 95% 이상 유지(기존 마찰 0.4 대조군 60%)를 검사한다. 수동 확인은 `FrontendScene`에서 Play 후 벽·장애물에 대각선으로 붙어 이동해도 속도가 줄지 않는지, 대각선으로 엇갈린 장애물 사이와 벽-장애물 틈을 끼지 않고 지나가는지, 적도 장애물을 따라 끼지 않고 돌아 나오는지 확인한다.
- 보스 테스트방: `Trickal Fan Game > Debug > Open Boss Test Room`에서 Play Mode를 시작한다. 오른쪽 패널에서 보스 3종을 바꾸고, 활성 아이템·스펠 16종과 호환용 `item-06`을 각각 `+1`로 획득해 같은 보스전에서 효과를 비교할 수 있다. `HP 25% (Life Gem)`과 `Next Floor`는 생명의 보석의 층당 1회 재발동을 빠르게 확인한다. 크레용사용 선택 후 `Show Crayon Recognition Radius`를 켜면 약 `6.36`의 검격 인지 반경이 파란 원으로 표시된다. 보스는 원 안에서도 계속 접근하며 2~3회 검격해야 한다. 대시는 첫 `0.2초`와 연속 대시 사이 `0.1초` 동안 플레이어를 추적 조준한 뒤 고정 방향으로 출발하고, 전체 연계가 끝난 뒤에는 `0.3초` 동안 완전히 멈춰야 한다. 첫 소환 뒤 최대 HP 15% 피해를 줄 때마다 원거리 2+근거리 2 소환이 다시 후보가 되며, 황금 내려찍기는 세 예고선의 근거리 중첩에서 치명 등급 피해를 최대 3회(1층 기준 9칸) 줘야 한다. Edit Mode의 `Trickal Fan Game > Debug > Verify Boss Test Room`은 보스 3종 생성, 17개 개별 획득 항목과 크레용사용 인지 반경 표시 토글을 검사한다. 패널의 `Patterns` 목록에서 `Start <패턴 ID>`를 누르면 진행 중인 패턴을 끊고 그 패턴을 예고부터 바로 시작한다(재사용 대기·선택 조건 무시, `BossController.ForcePattern`). `Boss HP 49% (phase 2)`는 2단계가 있는 보스를 바로 2단계로 넘긴다(Boss-Pattern-3). `Start crayon-leap-whirlwind` 아래의 `only Launched`/`only Zone`/`only Spinning`은 도약-회오리의 모든 동작을 그 종류 하나로 시작한다(Boss-Pattern-4).
- Boss-2 수동 플레이: `ItemTestScene`에 `Assets/Prefabs/SaemaeumVaultBoss.prefab`을 임시 배치하고 다른 적을 비활성화한 뒤 Play한다. 작은 탄성 이동과 깊은 점프 웅크림이 구분되고, 계속 이동하면 연속 착지를 피할 수 있으며 가만히 있으면 맞아야 한다. 최종 착지와 회복 중 공격 기회가 있고, HP 50% 이하 전환 뒤에는 회복하지 않으며 접근·점프 리듬이 빨라져야 한다. 확인 뒤 임시 Scene 변경은 저장하지 않는다.
- 같은 프로젝트를 연 Unity가 있으면 배치 실행이 잠길 수 있다. 기존 Editor를 강제 종료하지 않고 수동 메뉴를 실행하거나 독립된 복사본에서 검증한다.
- Boss-2 점프 후속 확인: `Trickal Fan Game > Week 15 > Verify Boss-2 Saemaeum Vault`는 공중 Trigger, 포물선 높이, 근거리 착지 피해와 종료·취소 복원을 추가 검사한다. Play에서 착지 예고 안에 서면 공중 몸체에 먼저 밀려나지 않고 착지 순간 피해·넉백을 받아야 하며, 예고 밖으로 이동하면 피할 수 있어야 한다. 몸체는 도약 중 상승했다 착지점으로 내려와야 한다.

수동 확인: `FrontendScene`을 열고 Game View에 Fixed Resolution `1280 × 720`, `1920 × 1080`을 각각 추가하여 Play한다. 타이틀에서 저장 프로필의 홈 진입과 새 사용자의 닉네임 등록 진입을 각각 확인한다. 홈에서는 네 버튼의 마우스 호버, 위·아래 키 순환과 Enter/Space를 확인한다. 게임 시작에서는 에르핀 카드 선택 표시, 확인 활성화, 뒤로가기와 재진입 시 선택 초기화를 확인한다. 확인을 누르면 Game Scene으로 한 번 이동해 1층 첫 방에서 전투를 시작해야 하며 이전 캐릭터 선택 창이 다시 나타나지 않아야 한다. Run 종료 전에는 Backend 전적이 생성되지 않아야 한다.

저장소 공통 불변 규칙은 루트 `AGENTS.md`에 둔다. 기능 하나를 계획부터 검증과 체크리스트 갱신까지 진행할 때는
`.agents/skills/trickal-feature-cycle/SKILL.md`의 저장소 전용 스킬을 사용한다.

Codex용 검증·출하 스킬은 `.agents/skills/`에 있다. `$ship`은 요청 범위에 맞춰 커밋·푸시·PR까지 진행하고,
`$pre-commit-check`는 커밋 범위의 파일·계약·검증 근거를 점검한다. `$contract-drift-check`는 Backend 카탈로그·seed,
Unity 정의·DTO와 Web 소비자를 비교하며, `$unity-verification-runner`는 현재 Editor 코드에서 관련 검증기를 찾아
배치 실행하거나 수동 메뉴와 기대 결과를 안내한다. 예: “커밋 전 점검해줘”, “Run DTO 계약 검증해줘”, “이번 Unity 변경 검증해줘”.
안내만 요청하면 실행하지 않는다. 각 스킬의 상세 절차는 해당 디렉터리의 `SKILL.md`를 기준으로 한다.

`.claude/skills/`와 `.claude/settings.json`의 훅은 Claude용으로 유지한다. main 커밋·푸시 차단 훅이 Codex에서도
자동 실행되는 것으로 간주하지 않으며, Codex는 `AGENTS.md`와 ship 절차에 따라 브랜치와 푸시 대상 ref를 확인한다.

향후 Unity 콘텐츠 생성기·검증기, Unity ↔ Backend 계약 검사, 플레이테스트 텔레메트리와 조건부 Unity MCP는
[개발 생산성·검증 인프라 계획](../plans/active/13-development-tooling-plan.md)에 따라 도입한다.

현재 구현된 Phase C·D·F Unity 도구:

- `Trickal Fan Game > Debug > Open or Create Item Test Room`: 랜덤 층 생성과 Backend Run 저장에서 분리된 `Assets/Scenes/ItemTestScene.unity`를 생성하거나 연다. Hierarchy의 `Item Test Room`을 선택하고 `Item Loadout`에서 시작 스택을, `Enemy Placements`에서 적 Prefab·활성 여부·로컬 좌표·회전을 설정한 뒤 Play Mode를 시작한다. 활성 아이템·스펠 16종과 호환성 확인용 비활성 `item-06`이 기본 목록에 포함되며, 기본 적 배치에는 불효자손·원거리 적·돌진형·산사모·고혈당 요정이 들어 있다.
- 기존 `ItemTestScene`에 산사모·고혈당 요정이 없다면 `Trickal Fan Game > Debug > Add Week 15 Enemy Color Samples`를 실행한다. 기존 배치는 유지한 채 두 디버그 샘플만 추가한다.
- Play Mode 오른쪽 `Item Test Room` 패널에서 현재 층·HP·방어막·공격력·공격속도·치명타·이동속도·투사체·관통 수치를 확인한다. 각 아이템·스펠의 `+1`로 즉시 한 스택을 획득하고, `Heal / Reset HP`와 `Respawn Enemies`로 같은 설정을 반복 검증한다. 생명의 보석은 `+1` 후 `HP 25% (Life Gem)`으로 1회 발동을 본 다음 같은 층에서 재발동하지 않는지 확인하고, `Next Floor` 뒤 다시 `HP 25%`를 눌러 새 층에서 한 번 더 발동하는지 확인한다. 광기의 가면 획득 뒤에는 Scene 뷰에서 2.5m 분홍색 Gizmo가 표시된다. 스택 감소와 완전 초기화는 Play Mode를 다시 시작한다.
- `Trickal Fan Game > Debug > Verify Item Test Room`: 전용 씬 격리, 16개 활성+1개 호환 항목의 목록·중복·최대 스택, 적 Prefab의 `Health`, Backend 저장 세션 부재를 검사한다. `ItemTestScene`을 연 상태에서 Edit Mode와 Play Mode에 각각 실행하며 성공 시 Console에 `Item Test Room verification passed`가 출력되고 오류가 없어야 한다.

- `Trickal Fan Game > Setup Phase C Lower Grade Skill`: Play Mode 밖에서 Player 컴포넌트와 SP 픽업·유도탄 프리팹을 생성 또는 갱신하고 씬을 저장한다.
- `Trickal Fan Game > Verify Phase C Lower Grade Skill`: SP 경계, 처치 드롭, 입력 방향 중심 36° 부채꼴과 `1→3→2→4` 슬롯 순서, 0.08초 간격 4발 연사, 다수 적 거리순 배분, 현재 공격력 100% 중첩 폭발, 타깃 없음과 SP 부족 경로를 검사한다. 성공 시 Console에 `Phase C verification passed`가 출력되고 불변조건 위반 시 예외로 실패한다.
- `Trickal Fan Game > Setup Phase D High Grade Skill`: Play Mode 밖에서 Player 행동 상태·고학년 스킬 컴포넌트와 적 넉백 수신기를 생성 또는 갱신하고 씬·적 프리팹을 저장한다. 재실행해도 중복 컴포넌트를 만들지 않는다.
- `Trickal Fan Game > Verify Phase D High Grade Skill`: Q 쿨타임, 조향·무적 돌진, 행동·전환 게이트, 200% 범위 피해, 일반/보스 넉백 후 경직, 충돌 후 플레이어 무적 경직, 시간 만료 감속과 사망 정리를 검사한다. 성공 시 Console에 `Phase D verification passed`가 출력되고 불변조건 위반 시 예외로 실패한다.
- `Trickal Fan Game > Setup Phase F-1 Random Room Definitions`: Play Mode 밖에서 `Assets/Rooms/Definitions`의 일반방 3종·보상방 1종·보스방 1종 정의 에셋과 씬의 `Phase F Floor Generator`를 생성 또는 갱신한다. 재실행해도 오브젝트나 에셋을 중복 생성하지 않는다.
- `Trickal Fan Game > Setup Phase F-2 Generated Room Graph Binding`: F-1 Setup을 갱신한 뒤 생성 결과를 Phase E에서 검증된 9개 방의 정의·몬스터 구성·보상방 활성 상태·출입구 순서에 적용하고 `RoomGraphController`를 연결한다. 완료된 Phase E-7 그래프가 선행되어야 하며 재실행해도 assembler나 출입구를 중복 생성하지 않는다.
- Phase E-5~E-7 고정 그래프와 Phase F-1·F-2·F-4·F-5 검증 메뉴는 2026-10-13에 제거했다. 고정 9방 그래프와 초기 생성기 설정을 기대해 현재 Game Scene에서 통과할 수 없었다. 생성·바인딩 불변조건은 `RoomLayoutImporterVerification`과 Week 19 이후 검증기가 확인한다.
- `Trickal Fan Game > Setup Phase H-5 Meta Progression`: Play Mode 밖에서 기존 `RunSession`에 `PlayerProgressClient`를 하나만 추가하거나 갱신하고 `test-player`, 저학년 스킬과 고학년 스킬 참조를 연결해 씬을 저장한다. Backend와 seed가 먼저 실행 중이어야 실제 온라인 진행을 조회할 수 있다.
- `Trickal Fan Game > Verify Phase H-5 Meta Progression`: 온라인·캐시·Lv.1 폴백, Lv.1/Lv.10 실제 스킬 효과, 새 스냅샷 덮어쓰기, 클리어·사망 Run DTO, 중복 종료 방지, 동일 `clientRunId` 재시도, 성공·네트워크 실패·충돌 결과 표시를 검사한다. Edit Mode와 Play Mode에서 각각 실행해 `Phase H-5 verification passed`와 Console 오류 0개를 확인한다.

- Floor-1 층 규모: 메뉴 `Trickal Fan Game > Week 20 > Setup Floor-1 Expanded Floors`가 Game Scene의
  생성기에 층별 설정 3개(총 방 수 8~12/8~12/12~18, 보스 최소 거리 4/5/5)와 Room 콘텐츠 버전 8·Encounter
  콘텐츠 버전 12를 GUID를 보존하며 구성한다. Special-4까지 구성된 Scene이 필요하다. 총 방 수에 시작·보스·
  보물·상점·비밀방이 모두 들어가며, 보스 거리는 숨김 통로를 제외한 최단 이동 횟수다. 예약한 비밀방·상점
  수를 먼저 빼고 보스 필수 경로와 가지를 생성한다. 새 Run마다 층별 범위에서 추첨하되 같은 seed로 재현한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 20 > Setup and Verify Floor-1 Expanded Floors`다.
  배치 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week20Floor1Verification.VerifyWithRegressionsBatch -logFile <로그 경로>`를 사용한다.
  Setup 2회 Scene GUID, 1,024 seed×3층의 모든 총 방 수·연결성·보스 막다른 방과 층별 거리·열쇠 없는 필수 경로,
  특수방 최대 수량·50%/60% 등장률·콘텐츠 적합성, 64 seed의 동일 결과, 잘못된 설정 5종 실패를 검사한 뒤
  Special-1·3·4, Difficulty-1, Encounter-4, Room-0을 실행한다. 핵심 검증 실패는 예외와 배치 실패로 표시된다.
  수동 확인은 `Assets/Scenes/FrontendScene.unity`에서 Play하고 `F1` 개발 패널의 seed 변경·Run 재시작으로
  여러 맵을 비교한다. 1~2층보다 3층 탐색 범위가 커지고, 열쇠·폭탄 없이 보스에 도달하며, 보스 처치 후
  1→2→3층 전환과 3층 클리어 종료가 유지되는지 확인한다. 전체 Run 플레이 증거는 Play-1에 별도로 기록한다.
  예전 공통 층 생성 Setup을 다시 실행해 콘텐츠가 바뀌었다면 최신 선행 Setup과 Floor-1 Setup을 다시 적용한다.

- Play-1 기록과 통합 검증: Editor Play 또는 Development Build의 `RunSession`이 Run 시작부터 층별
  실시간(일시정지·메뉴 포함)을 누적한다. `F1` 개발 패널의 Play-1 영역에서 현재 초를 확인하고
  `Copy Play-1 record`로 복사한다. 클리어·사망·포기·재시작·Scene 종료 때 Console의 `[Play-1]`에
  seed·캐릭터·콘텐츠 버전·결과·진입한 층의 초·보조 도구 사용을 한 번 남긴다. 결과 화면에서는 `F1`의
  `Copy last Play-1 record`로 직전 종료 기록을 복사한다. 개발 패널은 스크롤로 작은 화면에서도 조작한다.
  측정은 정식 빌드에서 제외하며 기존 Run API·DB·Web 계약을 바꾸지 않는다. Console과 복사한 기록을
  [20-fifth-month-playtest.md](../plans/done/20-fifth-month-playtest.md)의 실제 결과 표에 남긴다. 정상 Run 권장 seed는
  1·8·12이며, 특수방 기능 확인에 자원 추가·무적 등을 썼으면 별도 보조 Run으로 기록한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 20 > Verify Play-1 Preparation and Integration`이다.
  배치는 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week20Play1Verification.VerifyBatch -logFile <로그 경로>`를 사용한다. 실제로
  전체 Run을 자동 플레이하지 않고 시간 기록·RunSession 종료 연결 및 기존 Room-8·Resource-1·3·
  Obstacle-4·Special-1~4·Reward-3를 저장된 Scene별로 분리 검증한다. 실패 시 예외로 배치를 중단한다.
  2026-10-01 Unity 배치 통과·종료 코드 0을 확인했으며, 실제 Run 완료와 시간 증거는 별도로 필요하다.

- Gold-0 Run 화폐 골드 전환: `RunResourceType.Elif = 0`을 `Gold = 0`으로 이름만 바꿨다. 값 0과
  `Assets/Prefabs/ElifPickup.prefab`의 경로·GUID, 드롭 표의 드롭 ID `elif`, 99 상한과 상점 가격은 그대로다.
  상점 가격·`골드 부족` 프롬프트·상품대 기본 문구, 개발 패널 `+10 Gold`, 아이템 테스트 패널 `GOLD`가 바뀐다.
  계약은 [23-item-classification-contract.md §6](./23-item-classification-contract.md)을 따른다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Gold-0 Run Currency`다. 배치는 Unity
  `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week21Gold0Verification.Verify
  -logFile <로그 경로>`를 사용한다. enum 값 0/1/2와 `Elif` 이름 부재, 픽업 프리팹 GUID·값, 상품대 기본 문구와
  바인딩된 가격·부족 프롬프트의 골드 표기를 검사한 뒤 Resource-1(99 상한)·Special-4(상점 구매) 회귀를 실행한다.
  2026-10-02 Unity 배치 통과·종료 코드 0을 확인했다. 수동 확인은 상점에서 가격과 `골드 부족`이 보이는지,
  `F1` 패널의 `+10 Gold`로 구매되는지 본다.

- Slot-0 스펠·짱셈스펠 공용 슬롯: 메뉴 `Trickal Fan Game > Week 21 > Setup Slot-0 Spell Slot`이
  `Assets/Prefabs/SingleUseItemPickup.prefab`(트리거 바닥 픽업)을 GUID를 보존하며 멱등 구성하고, Game Scene
  플레이어에 `PlayerSpellSlot`·`PlayerSingleUseEffects`를, HUD `ReferenceFrame`에 `Spell Slot HUD`(스킬 패널
  왼쪽, (480, -430))를 한 번만 추가한다. 입력은 **Left Shift**로 사용, 빈 슬롯은 닿으면 획득, 찬 슬롯은 닿으면
  자동 교체하며 기존 아이템을 그 자리에 배출한다. 배출된 아이템은 플레이어가 한 번 벗어난 뒤에 다시 주울 수 있다.
  E는 향후 액티브 키로 예약했다(D1). 자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Slot-0 Spell Slot`,
  배치는 Unity `-batchmode -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week21Slot0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다. Setup 2회
  Prefab·Scene GUID, `ItemKind` 값 0~3과 접두사 비중첩, 일회용 `maxStacks = 1`, 인스턴스당 1회 Run 기록,
  교체 시 유실·중복 없음과 재획득 미기록, 배출 Prefab이 없으면 교체 거부, `TryAcquire`의 일회용 거부,
  효과 미연결·조건 실패·일시정지·사망·Run 종료 시 미소비, 성공 시 1회 소비와 재진입 차단, HUD 표시와 입력
  비차단을 검사한다. 2026-10-02 Unity 배치 통과·종료 코드 0을 확인했고, Item-0·HUD-1·2·3A·3B·Reward-2·
  Setting-1C 회귀도 통과했다. 실제 일회용 아이템은 Spell-0부터 추가되므로 현재 수동 확인은 Game Scene HUD
  오른쪽 아래에 `비어 있음` 슬롯이 스킬 패널·보스 체력바와 겹치지 않는지 보는 것까지다. 획득·교체·Shift 사용의
  화면 확인은 첫 스펠 구현 뒤 진행한다.

- Spell-0 아로마 테라피·명상의 시간: 메뉴 `Trickal Fan Game > Week 21 > Setup Spell-0 SP Spells`가
  `Assets/Items/single-spell-aroma-therapy.asset`·`single-spell-meditation-time.asset`을 GUID를 보존하며 멱등
  구성한다. 선택 보상 풀에는 넣지 않는다. 자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Spell-0 SP Spells`,
  배치는 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week21Spell0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다. Setup 2회 GUID,
  효과 타입 28/29와 에셋 계약, 선택 보상 풀 미포함, SP 반 칸·초과 충전 규칙, 아로마의 4/3 충전·초과 상태 거부·
  미소비, 명상의 첫 틱(1초)·12틱 상한·최대치 버림·일시정지 정지·방 이동 유지·재사용 갱신·사망/Run 종료 중단,
  HUD `SP 1.5 / 3`·초과 슬롯 표시를 검사한다. 2026-10-02 Unity 배치 통과·종료 코드 0을 확인했고, Slot-0·HUD-1·
  HUD-3B·Phase C·G-4·Item-0·Content-0·Reward-0·Reward-2·개발 패널 회귀도 통과했다.
  수동 확인: Game Scene Play → `F1` 패널 `— Spell slot —`의 `Drop 아로마 테라피`/`Drop 명상의 시간`으로 플레이어
  오른쪽에 픽업을 떨어뜨려 줍고 Shift로 사용한다. 아로마는 SP가 금색 초과 슬롯까지 차고(`SP 4 / 3`) 초과 상태에서는
  `[Shift] 사용 불가`로 남아야 한다. 명상은 SP를 비운 뒤 사용하면 1초마다 반 칸씩 차고(`SP 0.5 / 3`…), 패널의
  `SP regen` 남은 시간이 방 이동 중에도 줄고 Esc 일시정지 중에는 멈춰야 한다. Drop 버튼은 Editor 전용이며 Run을
  보조 Run으로 표시한다.

- Spell-1 저놈 잡아라 일회용 전환: 메뉴 `Trickal Fan Game > Week 21 > Setup Spell-1 Catch That One`이
  `Assets/Items/single-spell-catch-that-one.asset`을 GUID를 보존하며 멱등 구성하고, Game Scene 선택 보상 풀(상점 아이템
  상품 공유)에서 레거시 `spell-catch-that-one`을 뺀다. 은퇴 목록은 `Editor/LegacySpellRetirement.cs`이며 Reward-3
  Setup을 다시 실행해도 은퇴한 레거시 스펠은 풀에 돌아오지 않는다. 레거시 에셋·ID·Backend 카탈로그는 그대로 활성이다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Spell-1 Catch That One`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week21Spell1Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, 효과 타입 30과 레거시 21 보존, 에셋·설명 계약, 레거시 계약 불변과 풀 제외,
  시작방·보물방·클리어한 방 사용 거부·미소비, 일시정지 거부, 미클리어 전투방/보스방 사용 시 기본 공격·투사체 ×1.1
  (스킬 ×1), 같은 방 재사용 +10% 누적, 클리어 후에도 방 안에서는 유지, 방·층 이탈 해제와 재방문 미발동, 레거시
  스펠과 합산(×1.2), Run 종료·사망 해제, 인스턴스별 획득 기록을 검사한다. 2026-10-02 Unity 배치 통과·종료 코드 0을
  확인했고 Reward-3·Week16 Spell-1(레거시)·Content-0·Spell-0·Slot-0·Special-4 상점·아이템 테스트 룸·개발 패널
  회귀(`Verify`)도 통과했다.
  수동 확인: Game Scene Play → `F1` 패널 `Drop 저놈 잡아라`로 픽업을 떨어뜨려 줍는다. 시작방에서 Shift를 누르면
  슬롯에 남아야 하고, 적이 있는 전투방에서 사용하면 패널에 `Room ATK +10%`가 표시되며 기본 공격 피해가 늘어야 한다.
  방을 나가면 표시가 사라지고 같은 방에 다시 들어가도 돌아오지 않아야 한다. 보물방 선택 보상·상점 아이템 상품에
  레거시 저놈 잡아라가 더 이상 나오지 않아야 한다.

- Spell-2 그건 내 잔상 일회용 전환: 메뉴 `Trickal Fan Game > Week 21 > Setup Spell-2 Afterimage`가
  `Assets/Items/single-spell-afterimage.asset`을 GUID를 보존하며 멱등 구성하고, Game Scene 플레이어의
  `PlayerSingleUseEffects.roomGraph`를 `RoomGraphController`로 연결하며, 선택 보상 풀(상점 아이템 상품 공유)에서
  레거시 `spell-afterimage`를 뺀다. 레거시 에셋·ID·Backend 카탈로그는 그대로 활성이다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Spell-2 Afterimage`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week21Spell2Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. 실제 Game Scene 층을 고정 seed로 조립해 Setup 2회 GUID, 효과 타입 31 추가와 기존 번호 보존,
  에셋·설명 계약, 레거시 계약 불변과 풀 제외, 씬 연결, 시작방·전투 시작 전·클리어한 방·일시정지·방 이동 차단 시
  사용 거부·미소비, 2웨이브 전투방의 2웨이브 도중 탈출 시 시작방 이동·남은 적 제거(처치 수 불변)·미클리어·웨이브
  0·문 열림·클리어 보상 미지급, 부순 장애물·바닥 픽업 유지, 시작방 재사용 거부, 재진입 시 같은 1웨이브 재시작과
  실제 클리어 1회 보상, 보스방 탈출 후 같은 보스 최대 HP 재시작을 검사한다. 관련 회귀를 함께 돌리려면
  `VerifyWithRegressionsBatch`(Encounter-4·Special-3·Spell-1 포함)를 사용한다. 2026-10-02 두 배치 모두 통과·종료
  코드 0을 확인했고 Slot-0·Spell-0·Reward-3 회귀(`Verify`)도 통과했다. `Week14Encounter3Verification.Verify`는 이후
  Encounter 목록 변경으로 이번 변경과 무관하게 실패한다(`Encounter-3 catalog or content version is not configured`).
  수동 확인: Game Scene Play → `F1` 패널 `Drop 그건 내 잔상`으로 픽업을 떨어뜨려 줍는다. 시작방과 적이 나오기 전
  방에서는 Shift를 눌러도 슬롯에 남아야 한다. 전투 중인 방에서 사용하면 시작방으로 이동하고 미니맵에서 그 방이
  미클리어로 남아야 하며, 다시 들어가면 문이 잠기고 첫 웨이브부터 시작해야 한다. 그 방에서 부순 장애물과 떨어진
  픽업은 그대로여야 한다. 보스방에서 보스 HP를 깎은 뒤 탈출하고 다시 들어가면 보스 HP가 가득 차 있어야 한다.

- Spell-3 막판 스퍼트 일회용 전환: 메뉴 `Trickal Fan Game > Week 21 > Setup Spell-3 Final Sprint`가
  `Assets/Items/single-spell-final-sprint.asset`을 GUID를 보존하며 멱등 구성하고, 선택 보상 풀(상점 아이템 상품 공유)에서
  마지막 레거시 스펠 `spell-final-sprint`를 뺀다. 이제 풀은 아티팩트만 담으므로 `Week16Reward3Setup`·검증은 레거시 스펠이
  없어야 통과한다. 레거시 에셋·ID·Backend 카탈로그는 그대로 활성이다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Spell-3 Final Sprint`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week21Spell3Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, 효과 타입 32 추가와 레거시 22·23 보존, 에셋·설명·값 검증, 레거시 계약 불변,
  은퇴 목록 3종과 아티팩트 전용 풀, 시작방·전투방·보물방·클리어한 보스방 사용 거부·미소비, 일시정지 거부, 미클리어
  보스방 사용 시 공속 ×1.3·이속 ×1.05(피해 ×1), 같은 방 재사용 누적, 저놈 잡아라와 동시 적용, 보스 처치 후 방 안 유지,
  방·층 이탈 해제와 재방문 미발동, 레거시 스펠과 합산(공속 ×1.6), Run 종료·사망 해제, 인스턴스별 획득 기록을 검사한다.
  관련 회귀는 `VerifyWithRegressionsBatch`(Spell-1·Spell-2·Week16 Spell-1·Reward-3 포함)다. 2026-10-02 두 배치 모두
  통과·종료 코드 0을 확인했고 `Week16Reward3Verification.SetupAndVerifyBatch`, Special-4 상점, 개발 패널, Slot-0, Spell-0
  회귀도 통과했다. Special-4 검증기는 편집 모드에서 플레이어 인벤토리를 깨우지 않아 아티팩트 상품 구매 시 실패했으므로
  구매 전에 `PlayerInventory.Awake`를 호출하도록 고쳤다(이전에는 같은 seed의 첫 상품이 레거시 스펠이라 드러나지 않았다).
  수동 확인: Game Scene Play → `F1` 패널 `Drop 막판 스퍼트`로 픽업을 떨어뜨려 줍는다. 시작방·일반 전투방에서 Shift를
  누르면 슬롯에 남아야 하고, 보스방에서 사용하면 패널에 `Room ASPD +30% MS +5%`가 표시되며 공격·이동이 빨라져야 한다.
  보스방을 나가면 표시가 사라져야 한다. 보물방 선택 보상·상점 아이템 상품에 스펠이 더 이상 나오지 않아야 한다.

- Range-0 투사체 사거리(사거리 = 체공 시간 × 탄속): 메뉴 `Trickal Fan Game > Week 21 > Setup Range-0 Projectile Lifetimes`가
  원거리 적 Prefab 5종의 `projectileLifetime`만 멱등하게 맞춘다(원거리형 1.8초·빠른 원거리형 1.4초·저격형 1.3초·크레용 궁수
  1.7초·마법사 1.4초). 이전 Setup(Week7 원거리형·밸런스, Enemy-4, Spawn-2)도 같은 상수를 써서 다시 실행해도 값이 되돌아가지
  않는다. 플레이어 체공 시간은 `PlayerProjectileAttack.baseProjectileLifetime` 기본값 2/3초(사거리 약 5.3)다(Game Scene에서 덮어쓰지 않음).
  자동 검증 메뉴는 `Trickal Fan Game > Week 21 > Verify Range-0 Projectile Range`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week21Range0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 효과 타입 33·34 추가와 32 보존, 효과 검증·설명, 탄속·체공 시간 효과는 어느 아이템이든 쓸 수 있되 양수 보너스여야 함(2026-12-08 사용 아이템 제한 삭제)
  (+30%, 세 효과 모두 설명에 표시, 획득 시 사거리 약 6.9), 적 5종 수명과 사거리(방 너비 16 미만),
  플레이어 기본 사거리 8과 탄속·체공 시간 가산 스택, 체공 시간 만료 시 즉시 소멸과 직렬화 수명 대체값, 적 투사체 만료를
  검사한다. 2026-10-02 배치 통과(종료 코드 0)를 확인했고, 투사체 회귀 `PhaseGProjectileEffectsVerification`,
  `Week7RangedEnemyVerification`, `Week7DamageContextVerification`, `Week15Enemy4Verification`, `Week19Spawn2Verification`의
  `Verify`도 통과했다. 망원경 추가 후 Range-0 배치, `PhaseGArtifactContractVerification`·`PhaseGProjectileEffectsVerification`·
  `Week13Hud3BVerification`의 `Verify`와 Backend 카탈로그 Jest도 통과했다. 아이템 설명은 이제 앞 2개가 아니라 모든 효과를 보여준다.
  수동 확인: Game Scene Play → 빈 방에서 한 방향으로 공격하면 탄이 방 너비의 1/3쯤(약 5.3)에서 페이드 없이 사라져야 하고,
  앞으로 이동하며 쏘면 조금 더, 물러나며 쏘면 조금 덜 날아가야 한다. 일반 원거리형 탄은 약 9, 저격형 탄은 약 14에서
  사라져야 하며 보스 탄막은 이전처럼 벽까지 날아가야 한다. 장난감 망원경을 얻으면 기본 공격이 약 6.9까지 날아가야 하고,
  획득 알림 설명 끝에 `사거리 +30%`가 보여야 한다.

- Chest-0 상자 3종·개봉 상태: 메뉴 `Trickal Fan Game > Week 22 > Setup Chest-0 Chest Prefab`이
  `Assets/Prefabs/TreasureChest.prefab`(Environment 레이어, 고체 `BoxCollider2D`와 full contacts Kinematic `Rigidbody2D`, `TreasureChest`, 0.8 크기 자리표시 스프라이트)을
  GUID를 보존하며 멱등 구성한다. 종류(`ChestKind` Normal 0·Golden 1·Diamond 2)와 방 내부 ID는 배치할 때 인스턴스마다
  정하고, 개봉·소멸 상태는 `RoomRunState`의 상자 기록에 남는다. 안전 위치는 `ChestPlacement.TryFindSafeLocalPosition`이
  고른다. 아직 Game Scene이나 클리어 보상에는 연결하지 않는다(Chest-1).
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Chest-0 Chests`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week22Chest0Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, enum 값, Prefab 고체 충돌체·Kinematic 바디·레이어·크기와 Environment 레이어 충돌(플레이어·적·플레이어 탄·픽업·벽),
  스크립트 시뮬레이션 1초 밀기(상자 약 1.2 vs 같은 조건 하트 약 4.25, 반대·옆 입력 미이동, 벽 앞 정지),
  플레이어 위치 회피, 모든 Template에서 내용물 7개 낙하 지점 확보,
  상자 기록의 멱등 등록·종류 고정·잘못된 ID 거부·1회 개봉·미개봉만 소멸, 일반상자 접촉 1회 개봉, 황금상자 열쇠 0개
  미개봉·열쇠 1개만 소비, 폭탄의 일반·황금 미개봉, 다이아몬드 접촉 미개봉·사거리 밖 미개봉·겹친 폭발 1회 개봉·자원
  미소비, 재구성 시 개봉 유지와 종류 불일치 거부, 소멸 상자 미복귀, Run 종료 후 미개봉, 모든 Room Template의 안전
  배치(장애물·문 통로·진입점·다른 상자 회피, 도달 가능, 같은 결과 재현, 중앙 기둥 회피)와 실제 조립 방에서
  Environment 충돌체 미중첩, 같은 층 이동 시 유지·실제 층 이동 시 미개봉 상자만 소멸을 검사한다. 관련 회귀는
  `VerifyWithRegressionsBatch`(Room-8·Obstacle-1·Special-3·Spell-2 포함)다. 2026-10-03 두 배치 모두 통과·종료 코드 0을
  확인했다. Room-8은 Special-3 뒤에 같은 프로세스에서 돌리면 남은 방 전환 쿨다운 때문에 경로 이동이 실패하므로
  회귀 순서에서 먼저 실행한다(단독 실행은 통과).
  수동 확인: 상자가 실제 Run에 나오는 Chest-1 이후 진행한다.

- Chest-1 클리어 상자·내용물: 메뉴 `Trickal Fan Game > Week 22 > Setup Chest-1 Clear Chests`가
  `Assets/Items/Drops/chest-content-table.asset`(상자 33%, 종류 75/20/5, 일반 1~3개 60/30/10·스펠 5%, 황금 2~4개,
  다이아몬드 4~6개, 구 클리어 드롭과 같은 픽업·가중치, 구현된 일회용 스펠 전부, Chest-0 상자 Prefab, Slot-0 픽업 Prefab)을
  GUID를 보존하며 멱등 구성하고 Game Scene `RoomGraphAssembler.chestContentTable`에 연결한다. 표가 있으면 전투방 클리어는
  구 드롭 표(`room-clear-drop-table`, 비교용으로 유지)를 쓰지 않는다. 개발 패널 `F1` → `— Chest —`의 `Chest Normal`·
  `Chest Golden`·`Chest Diamond`는 현재 방에 상자를 강제로 놓고 보조 Run으로 표시한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Chest-1 Clear Chests`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week22Chest1Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, 표 값과 구 드롭 가중치·픽업 일치, 스펠 목록(짱셈·레거시 제외), 잘못된 표 거부,
  20만 seed 상자 33%·종류 75/20/5, 종류별 6만 seed 개수 분포·소모품 비율·스펠 확률·seed 재현, 구 드롭 대비 자원별 기대
  지급량(로그에 표 출력, docs/21 Chest-1 비교표와 대조), 모든 층 전투방의 상자 전용 클리어 보상, 상자 없는 클리어의 1회
  추첨, 상자 1개 배치·재클리어 무시·구 드롭 없음, 같은 층 재구성 시 미개봉 상자 복원, 개봉 시 seed 내용물 1회·상자 주변
  배치, 개봉 후 재구성 시 내용물 미재지급, 층 이탈 시 미개봉 상자 소멸, 개발 상자 3종 ID·간격·개봉, 스펠 픽업 인스턴스 ID와
  벗어난 뒤 획득을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Room-8·Resource-3·Chest-0·개발 패널 포함)다.
  Room-8·Resource-3의 클리어 드롭 검사는 상자 모드를 따르도록 갱신했다(Resource-3은 표·seed·스포너 단위 검사를 그대로
  두고 조립기 통합만 Chest-1 검사로 넘긴다). 2026-10-03 두 배치와 Chest-0 회귀 배치 모두 통과·종료 코드 0을 확인했다.
  Setup의 Game Scene 저장 때 Range-0에서 추가된 `baseProjectileLifetime` 기본값(2/3초)이 함께 직렬화되었다(값 변화 없음).
  수동 확인: Game Scene Play → 전투방 몇 개를 클리어하면 일부 방(약 1/3) 중앙 근처에 상자가 나와야 한다. 또는 `F1` 패널
  `Chest Normal`/`Chest Golden`/`Chest Diamond`로 현재 방에 상자를 놓는다. 일반상자는 닿으면 열리며 주변에 픽업 1~3개가
  떨어지고, 황금상자는 열쇠 없이 닿으면 그대로·열쇠가 있으면 1개 줄며 2~4개, 다이아몬드 상자는 닿아도 그대로이고 폭탄을
  옆에서 터뜨리면 4~6개가 떨어져야 한다. 연 상자는 어두워지고 다시 닿아도 아무것도 나오지 않아야 하며, 방을 나갔다
  들어와도 그대로여야 한다. 다음 층으로 가면 열지 않은 상자는 사라진다. 패널에 `Assisted run`이 표시되어야 한다.

- Terrain-0 구덩이 지형: 메뉴 `Trickal Fan Game > Week 22 > Setup Terrain-0 Pit Layouts`가 Physics 레이어 `Pit`(10번,
  Player·Enemy·Pickup과만 충돌)을 TagManager·2D 충돌 행렬에 등록하고, `Assets/Prefabs/RoomPit.prefab`(Pit 레이어, 고체
  `BoxCollider2D`, `RoomPit`, 테두리·구멍 자리표시 스프라이트, 정렬 -10/-9)과 새 Layout `basic-central-pit`·`large-pit-lanes`의
  Template·Prefab을 GUID를 보존하며 멱등 구성한다. Layout은 Game Scene 생성기 카탈로그에 등록하고(방 콘텐츠 버전 9),
  Encounter-4 SpawnPoint 확장과 요정마을 그림 재적용, Layout 난이도 +1을 함께 처리한다. 구덩이는 Layout 검증에서 도달성·문
  통로·SpawnPoint·상자 배치에는 장애물처럼 막히고 사선 검사에서는 제외된다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Terrain-0 Pit Layouts`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Terrain0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  요정마을 그림을 다시 적용하므로 `-nographics`를 넣지 않는다. Setup 2회 GUID, `Pit` 레이어와 32개 레이어 충돌 행렬, 이동/사선
  마스크와 상자 밀기 마스크, Prefab 고체·레이어·정렬과 잘못된 트리거·레이어 거부, `SecretPit`과의 분리, 두 Layout의 프로필·
  Normal 전용·1~99층·난이도 +1·SpawnPoint 5/6개·구덩이 위치와 크기·장애물 후보 슬롯·구덩이의 사선 비차단, Layout 검증기의
  문 통로·SpawnPoint·격자·최소 크기·장애물 중첩·이동 범위·문 단절 거부, 스크립트 시뮬레이션의 Player·Enemy·Pickup 차단과
  플레이어 탄·적 탄 통과, 적 경로가 구덩이를 우회하고 사선은 통과, 상자와 내용물의 구덩이 회피, 512 seed 반복 재현과
  두 Layout의 1~3층 등장을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Obstacle-2·Difficulty-1·Encounter-4·
  Obstacle-4·Chest-0·Chest-1 포함)다. 적 이동 마스크 변경은 `Week18Obstacle0Verification.VerifyWithEnemyRegressionsBatch`로,
  새 방 그림은 `FairyVillageArtworkVerification.Verify`(18개 Template)로 확인했다. 2026-10-03 위 배치 모두 통과·종료 코드 0.
  수동 확인: Game Scene Play → 전투방을 돌다 보면 일부 방(전투방 약 7개 중 1개)에 어두운 사각 구덩이가 있다. Basic 방은
  중앙 4×2, Large 방은 좌우 3×2 구덩이 4개와 가운데 바위 4개다. 플레이어는 구덩이 위로 걸어갈 수 없고, 구덩이 너머로 쏜
  기본 공격은 그대로 날아가야 한다. 근접 적은 구덩이를 돌아서 다가오고, 원거리 적은 구덩이 건너편에서도 사격해야 한다.
  상자는 구덩이 위에 생기지 않고, 밀어도 구덩이 안으로 들어가지 않아야 한다. 방 클리어가 멈추지 않아야 한다.

- Flight-0 시스트의 가짜 날개·비행: 메뉴 `Trickal Fan Game > Week 22 > Setup Flight-0 Fake Wings`가
  `Assets/Items/artifact-sist-fake-wings.asset`(Epic 아티팩트, 효과 35 `Flight`, 최대 1스택)을 GUID를 보존하며 멱등 구성하고,
  `chest-content-table`의 황금 전용 아티팩트 풀(`ItemPickup` Prefab 포함)에 넣는다. Game Scene 선택 보상 풀에 황금 전용
  아티팩트가 있으면 빼고(Reward-3 Setup도 `GoldenChestExclusivePool` 목록을 제외), 이름·설명 글리프를 추가한다. Chest-1을 먼저
  실행해야 한다. 개발 패널 `F1` → `— Chest —` 아래 `Golden exclusive`에 비행 여부와 `Drop 시스트의 가짜 날개`(보조 Run)가 있다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Flight-0 Fake Wings`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Flight0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 효과 35 번호, 아이템 계약·ID 접두사·설명 한 줄·글리프, 황금 전용 풀 단독 소속과 잘못된 풀(스펠·중복·
  Prefab 없음) 거부, 선택 보상 풀 제외, 프로젝트 전체 직렬화 파일 중 날개 GUID 참조가 상자 표 하나뿐인지, Game Scene
  플레이어의 비행 미직렬화·`Pit` 미제외와 정적 비행 상태 없음(새 Run은 걸어서 시작), 이동 분류(장애물 2종만 낮은 장애물,
  벽·문·상자·비밀 통로 벽 제외), 스크립트 시뮬레이션에서 걷기는 구덩이·장애물 2종·벽·상자에 막히고 비행은 구덩이·장애물 2종만
  통과·벽·상자는 막힘, 적은 계속 구덩이에 막힘, 장애물 안에서 시작한 비행 플레이어 미밀림, 정렬 +2·그림자 1개, 인벤토리
  획득 시 비행 시작·Environment 전체 미제외·2번째 획득 거부·Run 기록 1회, 비행 중 적 탄·폭탄 자해 피해 유지, 폭탄의 구덩이
  위 거부·미소비와 장애물 2종 위 최근접 보행 지점(옆 구덩이도 회피), 적이 구덩이·장애물 위 플레이어 앞 가장자리까지 와서
  대기를 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Terrain-0·Chest-0·Chest-1·Special-2·Special-3·Reward-3·HUD-3B·
  Obstacle-0 포함)다. Obstacle-0의 "막힌 목표는 직선 대체" 검사는 D3 결정에 따라 "가장 가까운 도달 지점에서 대기"로 바꿨다.
  적 경로 변경은 `Week18Obstacle0Verification.VerifyWithEnemyRegressionsBatch`, 패널은 `Week20DevPanelVerification.Verify`로
  확인했다. 2026-10-03 위 배치 모두 통과·종료 코드 0, Backend Jest 132개·빌드 통과.
  수동 확인: Game Scene Play → `F1` → `Drop 시스트의 가짜 날개` → 오른쪽 픽업을 주우면 획득 알림이 뜨고 발밑에 그림자가
  생기며 패널에 `flying yes`가 보여야 한다. 구덩이 방에서 구덩이 위로, 바위 위로 지나갈 수 있어야 하고 벽·문·상자는 막혀야
  한다. 구덩이 위에서 `F`는 아무 일도 없고 폭탄 수가 그대로여야 하며, 바위 위에서 `F`를 누르면 폭탄이 바위 옆 바닥에 놓여야
  한다. 근접 적은 구덩이 가장자리까지 와서 멈추고, 원거리 적은 계속 쏴야 한다. 적 탄과 내 폭탄에 피해를 받아야 한다.
  비밀방 구덩이 위로 날아가면 바로 비밀방으로 떨어져야 한다. Run을 끝내고 새 Run을 시작하면 그림자 없이 걸어서 시작해야 한다.

- Chest-2 황금 특별 보상·다이아몬드 스펠: 메뉴 `Trickal Fan Game > Week 22 > Setup Chest-2 Special Rewards`가 Chest-1의 표
  구성(`Week22Chest1Setup.EnsureTable`)을 다시 실행해 `chest-content-table`의 종류 규칙에 황금 `specialRewardChance` 0.25,
  다이아몬드 `spellChance` 1·`jjangsemShare` 0.25를 넣고, 활성·유효한 짱셈스펠 에셋을 `jjangsemSpells`에 모은다(현재 0개).
  GUID와 Flight-0의 황금 전용 풀은 보존한다. 전용 풀이 비어 있으면 실패하므로 Chest-1 → Flight-0 → Chest-2 순서로 실행한다.
  Game Scene은 바꾸지 않는다. 짱셈스펠을 새로 구현하면 이 Setup을 다시 실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Chest-2 Special Rewards`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week22Chest2Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, 종류별 규칙 값(황금 25%가 20~30% 안), 풀별 허용 분류(전용 풀은
  `GoldenChestExclusivePool`의 유효 아티팩트, 스펠 목록은 일회용 스펠, 짱셈 목록은 구현된 짱셈스펠)와 잘못된 표(일반·
  다이아몬드의 특별 보상, 황금의 짱셈 비율, 짱셈 목록의 스펠·중복) 거부, 종류별 6만 seed의 특별 보상 25%·일반/다이아몬드
  0%·다이아몬드 스펠 100%·seed 재현, 임시 짱셈스펠을 넣은 복사본의 다이아몬드 짱셈 비율 25%와 일반·황금 미등장·소모품과
  당첨 불변, 실제 클리어 경로의 황금상자 당첨 시 전용 아티팩트 픽업 1개 + seed 소모품·상자 주변 배치·재개봉과 층 재구성 시
  미재지급, 미당첨 상자의 소모품 전용, 최대 스택 보유 시 특별 보상 미지급·소모품 유지, 다이아몬드 상자의 스펠 픽업 1개
  (인스턴스 ID·벗어난 뒤 획득)와 소모품 4~6개를 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Chest-1·Chest-0·개발
  패널·Flight-0 포함, Flight-0 때문에 `-nographics` 없이 실행)다. Chest-1 검증의 다이아몬드 스펠 확률(0 → 1)과 클리어당 스펠
  기대값(0.0124 → 0.0289)을 함께 갱신했다. 2026-10-05 두 배치 모두 통과·종료 코드 0.
  수동 확인: Game Scene Play → `F1` → `+10 Key`·`+10 Bomb` → `Chest Golden`을 여러 번 눌러 상자를 열면 약 4개 중 1개에서
  소모품과 함께 `시스트의 가짜 날개` 픽업이 나와야 한다. 주우면 비행이 시작되고, 그 뒤에 여는 황금상자에서는 날개가 더
  나오지 않고 소모품만 나와야 한다. `Chest Diamond` 옆에서 폭탄을 터뜨리면 소모품 4~6개와 스펠 픽업 1개가 항상 나와야 하고,
  스펠은 한 번 벗어났다가 다시 닿으면 슬롯에 들어와야 한다. 연 상자는 다시 닿거나 방을 나갔다 와도 아무것도 나오지 않아야 한다.
  2026-10-05 사용자 화면 확인 완료.

- Jjangsem-0 빅우드의 열매: 메뉴 `Trickal Fan Game > Week 22 > Setup Jjangsem-0 Bigwood Fruit`가
  `Assets/Items/jjangsem-bigwood-fruit.asset`(Rare 짱셈스펠, 효과 36 `ReduceAndRecoverDamageTaken`: `magnitude` 1 = 피해
  감소 반 칸, `integerAmount` 2 = 추가 회복 1칸, `intervalSeconds` 2, `durationSeconds` 10)을 GUID를 보존하며 멱등 구성하고,
  이름·설명 글리프를 추가한 뒤 Chest-1의 표 구성을 다시 실행해 `chest-content-table.jjangsemSpells`에 넣는다. Game Scene은
  바꾸지 않는다. Backend `ITEM_CATALOG`에 같은 ID·등급·효과를 추가했으므로 로컬 DB는 `backend/`에서 seed를 다시 실행해야
  이 아이템을 가진 Run이 저장된다(없으면 `ITEM_NOT_FOUND`).
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Jjangsem-0 Bigwood Fruit`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Jjangsem0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다
  (글리프 추가 때문에 `-nographics` 없이 실행). Setup 2회 GUID, 효과 36 번호와 필드 검증, 아이템 계약·ID 접두사·설명·글리프,
  표의 짱셈 목록 단독 소속과 다이아몬드 상자 등장·선택 보상 풀 제외, `Health`의 피해 감소(방어막보다 먼저, 해제·초기화),
  사용 시 10초 창과 소비, 1칸 피해 → 반 칸 피해 → 2초 뒤 1.5칸 회복, 일시정지 중 정지, 방·층 이동 유지, 방어막 전부 흡수 시
  미회복·방어막 관통분만 회복, 피해별 개별 회복과 최대 HP 상한, 10초 뒤 피해의 미감소·미회복과 예약 회복 도착, 재사용 시
  10초 갱신·감소 미중첩, Run 종료와 사망 시 효과·예약 회복 제거(사망 방지 없음), 스펠과의 슬롯 교체·일시정지 미사용·1회
  소비·인스턴스별 획득 기록을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Slot-0·Spell-0~3·Chest-2·Chest-1·개발
  패널 포함)다. 2026-10-05 두 배치 통과·종료 코드 0, Backend Jest 133개 통과.
  수동 확인: Game Scene Play → `F1` → `— Spell slot —`의 `Drop 빅우드의 열매` → 픽업을 주우면 슬롯 HUD에 보라색 짱셈스펠로
  표시되어야 한다. 전투방에서 Left Shift로 사용하면 슬롯이 비고 패널에 `Fruit 10.0s`가 줄어들어야 한다. 그동안 적에게
  맞으면 하트가 평소보다 반 칸 덜 줄고, 약 2초 뒤 줄어든 양보다 1칸 더 회복되어야 한다. 10초가 지난 뒤 맞으면 평소대로
  줄고 회복되지 않아야 한다. `Chest Diamond`를 여러 번 열면 약 4개 중 1개에서 스펠 대신 빅우드의 열매가 나와야 한다.
  2026-10-05 사용자 화면 확인 완료.

- Jjangsem-1 멜룬카드: 메뉴 `Trickal Fan Game > Week 22 > Setup Jjangsem-1 Melune Card`가
  `Assets/Items/jjangsem-melune-card.asset`(Rare 짱셈스펠, 효과 41 `DuplicateRoomChestsAndPickups`, 수치 필드 없음)을 GUID를
  보존하며 멱등 구성하고, 이름·설명 글리프를 추가한 뒤 Chest-1의 표 구성을 다시 실행해 `chest-content-table.jjangsemSpells`에
  넣는다. Game Scene 플레이어의 `PlayerSingleUseEffects.chestContentTable`에 같은 표를 연결한다(이미 연결돼 있으면 Scene을
  저장하지 않음). Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시 실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Jjangsem-1 Melune Card`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Jjangsem1Verification.SetupAndVerifyBatch -logFile <로그 경로>`다
  (글리프 추가 때문에 `-nographics` 없이 실행). Setup 2회 아이템·표·Scene GUID, 효과 41 번호와 무수치 검증, 아이템 계약·ID
  접두사·설명·글리프, 표의 짱셈 목록 단독 소속과 다이아몬드 상자 등장·선택 보상 풀 제외·Scene 플레이어의 표 연결, 복제할
  것이 없는 방에서 미소비, 미개봉 3종 상자의 같은 종류 복제(`melune-chest-01~03`)·열린 상자와 아이템 픽업·지갑 제외, 바닥
  소모품(하트·SP·골드·열쇠·폭탄과 상자 드롭)의 같은 종류 복제, 상자 몸체 미겹침·도달 가능 배치, 복제 상자별 내용물 seed
  기록·원본과 다른 seed, 황금 복제의 열쇠 1개 소비·다이아몬드 복제의 폭탄 개봉과 원본 미개봉, 복제 상자의 seed 내용물 드롭,
  복제 골드의 개별 획득, 두 번째 사용에서 이전 복제물 포함·같은 사용의 복제물 제외(대상 고정)·다음 ID 번호, 재방문 유지,
  층 재구성 시 모든 상자의 위치·열림 상태 복원과 미재지급, 층 이탈 시 미개봉 복제 상자 소멸, 상자의 대각선 밀기·벽을 따라
  미끄러짐·스치는 입력 무시·벽에 붙은 상자의 벽을 따라/벽 반대 밀기·붙은 하트 밀어내기·벽에 막힌 하트 앞 정지를 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Chest-0·Chest-1·Chest-2·Jjangsem-0·Slot-0·
  개발 패널 포함)다. 2026-10-05 두 배치(Spell-5 단독 검증 포함) 통과·종료 코드 0, Backend Jest 134개 통과.
  수동 확인: Game Scene Play → `F1` → `+10 Key`·`+10 Bomb` → `Chest Normal`·`Chest Golden`·`Chest Diamond`로 상자를 놓고,
  `— Spell slot —`의 `Drop 멜룬카드`로 카드를 주워 Left Shift로 사용한다. 각 상자 옆에 같은 색의 상자가 하나씩 더 생겨야 하고,
  복제 황금상자는 열쇠 1개, 복제 다이아몬드 상자는 폭탄으로 열려야 하며 원본과 다른 내용물이 나올 수 있어야 한다. 바닥에
  하트·SP·골드 등이 있으면 옆에 같은 픽업이 하나씩 생겨야 한다. 상자와 픽업이 없는 방에서는 사용되지 않고 슬롯에 남아야
  한다. 상자를 비스듬히 밀면 4방향이 아니라 플레이어 반대쪽으로 밀려야 한다. 2026-10-05 사용자 화면 확인 완료. 이때 찾은
  벽에 붙은 상자·하트에 붙은 상자가 밀리지 않던 문제를 고쳤다. 벽에 붙인 상자를 벽을 따라 밀고, 하트를 상자 앞에 두고 밀어
  하트가 함께 밀리는지 다시 확인한다.

- Jjangsem-2 짱셈스펠 4종: 메뉴 `Trickal Fan Game > Week 26 > Setup Jjangsem-2 Four Jjangsem Spells`가
  `Assets/Items/jjangsem-pastel-light.asset`(효과 73·78·74), `jjangsem-suspicious-potion.asset`(75·79),
  `jjangsem-thread-of-reason.asset`(76), `jjangsem-surprise-box.asset`(77)을 GUID를 보존하며 멱등 구성하고(모두 Rare 짱셈스펠),
  이름·설명 글리프를 추가한 뒤 Chest-1의 표 구성을 다시 실행해 `chest-content-table.jjangsemSpells`에 넣는다. Scene은 바꾸지
  않는다. 표 구성이 `TreasureChest.prefab`을 플레이스홀더 그림으로 되돌리던 부작용은 2026-10-16 Spell-6에서 고쳤다(아래 Spell-6
  항목). Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시 실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 26 > Verify Jjangsem-2 Four Jjangsem Spells`, 배치는 Unity `-batchmode -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week26Jjangsem2Verification.SetupAndVerifyBatch -logFile <로그
  경로>`다(글리프 추가 때문에 `-nographics` 없이 실행). Setup 2회 GUID, 효과 73~79·`PlayerSpell` 번호와 수치 검증, 아이템
  계약·설명·글리프, 짱셈 목록 단독 소속과 다이아몬드 상자 등장, 파스텔빛의 사용 방 조건·미소비·간격 뒤 첫 틱·2.5초 간격 7회 피해와 6회
  회복·SP 반 칸 3회·나중에 나온 적과 보스 피격·일시정지·클리어/이탈/사망 종료, 수상한 물약의 반 칸 단위 올림·최소 반 칸·함정 제외·방 밖
  미적용·10초 갱신과 종료·사용 시 방 안 적 중독 3중첩, 이성의 끈의 출처별 2배/제외(권능 제외)·다른 보너스와 곱연산·같은 방 재사용 거부·이탈/Run 종료 해제, 깜짝상자의
  적 없음 미소비·서로 다른 2명·보스 포함·최대 체력 50%(보스 20%) 감소·피격과 같은 피해 표시 이벤트·처치 없음·무적 제외·2초 스턴, 스턴 중 보스 패턴 취소와 스턴 뒤 새 패턴
  선택(Stun-1, 2026-12-05), 빠른 원거리의 스턴 중 연사 중단과 스턴 뒤 새 연사를 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Jjangsem-0·1, Slot-0, Spell-1, Power-1, Enemy-7,
  Boss-0~4, Chest-2·1, 개발 패널)다. 2026-10-15 두 배치가 종료 코드 0으로 통과했고 Backend Jest(140개)도 통과했다. 2026-10-15·16 수치
  조정 뒤에도 두 배치가 종료 코드 0으로, Backend Jest(140개)와 `pnpm build`가 다시 통과했다.
  수동 확인: Game Scene Play → `F1` → `— Spell slot —`의 `Drop 파스텔빛`·`Drop 수상한 물약`·`Drop 이성의 끈`·`Drop 깜짝상자`로
  주워 Left Shift로 쓴다. 시작방·클리어한 방에서는 앞의 셋이 사용되지 않고, 적이 없는 방에서는 깜짝상자가 사용되지 않아야
  한다. 전투방에서 패널 줄에 `Pastel`·`Potion`·`Reason` 상태가 보이고, 파스텔빛은 2.5초마다 적 체력이 깎이고 3초마다 하트 1칸이,
  6초마다 SP 1칸이 차고(2026-12-05 상향), 수상한 물약은 적에게 중독(패널 `poison x3`)이 걸리고 1칸 피해가 반 칸으로, 이성의 끈 중 공격 피해가 두 배로 보여야 한다. 깜짝상자는 적 2명이 멈추고
  최대 체력의 절반만큼 체력이 줄며 피해 숫자와 일반 적 체력바가 보이고, 보스는 최대 체력의 20%만큼 줄며, 보스에게 쓰면 예고 중이던 패턴이 끊기고 2초 뒤 다른 패턴의 예고가 나와야 한다(Stun-1). 시각 이펙트는 아직 없다.

- Spell-6 스펠 5종: 메뉴 `Trickal Fan Game > Week 26 > Setup Spell-6 Five Spells`가
  `Assets/Items/single-spell-netti-map.asset`(효과 80·81), `single-spell-eshur-grimoire.asset`(82),
  `single-spell-tig-challenge.asset`(83), `single-spell-goldi-invitation.asset`(84), `single-spell-ellis-tarot-card.asset`(85)를
  GUID를 보존하며 멱등 구성하고 이름·설명 글리프를 추가한 뒤, Chest-1의 표 구성을 다시 실행해 `chest-content-table.spells`에
  넣고 희귀 스펠을 떨구는 장애물 변형(`mayo-collection-box`·`sist-vault`)의 스펠 목록도 구현된 스펠 전체로 맞춘다. Scene은 바꾸지
  않는다. 표 구성이 다시 만드는 `TreasureChest.prefab`은 그림을 그대로 유지한다(2026-10-16 수정: `Week22Chest0Setup`이
  요정왕국 그림이 붙은 상자의 그림·색을 보존하고, `SetupAndVerifyBatch`가 이를 확인한다). Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시 실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 26 > Verify Spell-6 Five Spells`, 배치는 Unity `-batchmode -quit -projectPath <game
  경로> -executeMethod TrickalFanGame.Editor.Week26Spell6Verification.SetupAndVerifyBatch -logFile <로그 경로>`다(글리프 추가
  때문에 `-nographics` 없이 실행). Setup 2회 GUID, 효과 80~85 번호와 값 검사, 아이템 계약·설명·글리프, 상자 스펠 목록 단독 소속과
  상자 등장·희귀 스펠 장애물 소속·선택 보상 풀 제외, 타로카드 추첨의 seed·순번 재현과 확률(60/40, 30%, 70/30)·증감 값·증가/하락
  비중복, 네티의 지도의 미니맵 전체 공개(비밀방은 표시만, 숨은 통로 선 없음·통로 미개방)와 골드 5·99에서도 사용, 에슈르의 마도서의
  시작방·클리어한 방 미소비·계수 0.5 합산 1.0·범위 4·실제 기본 공격 탄에 유도 전달·방 이탈 해제, 티그의 도전장의 이동 차단 시
  미소비·보스방 문 진입점 도착·즉시 보스전·떠난 전투방 초기화(처치 미집계)·보스방 안 미소비·클리어한 보스방 이동, 골디의 초대장의
  전투 중·비밀방 없는 층·보상 받은 비밀방 미소비·제자리에서 골디 상점 변환(이동 없음, 골디 재고, 보물 보상 비활성, 깨어난 뒤에도 골디
  상점지기 그림·이름)·숨은 통로 미개방·이미 골디 상점이면 미소비·비밀방 안에서 미소비, 앨리스의 타로카드의 순번별 추첨과 누적·Run 초기화, 유도 조향(계수당 초당 360°, 속력 유지, 앞쪽 180°,
  범위 밖·뒤쪽·이미 맞힌 적 제외)과 타로 능력치 증감·탄속·사거리 하한 0.1을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`
  (Spell-1·2·5, Jjangsem-2, Special-3, Shop-1, Room-5 미니맵, Range-0, Passive-3, Obstacle-5, Chest-2·1, 개발 패널)다.
  2026-10-16 `SetupAndVerifyBatch`가 종료 코드 0으로 통과했고 Backend Jest(140개)도 통과했다. 같은 날 `VerifyWithRegressionsBatch`도 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → `F1` → `— Spell slot —`의 `Drop 네티의 지도`·`Drop 에슈르의 마도서`·`Drop 티그의 도전장`·
  `Drop 골디의 초대장`·`Drop 앨리스의 타로카드`로 주워 Left Shift로 쓴다. 네티의 지도는 미니맵에 층 전체가 나타나고 비밀방은
  `H`(또는 `G`) 칸만 선 없이 보이며 골드가 5 오른다(99에서도 사용되고 99 유지). 에슈르의 마도서는 시작방에서 사용되지 않고,
  전투방에서 패널에 `Homing 0.5 r4`가 보이며 기본 공격이 앞쪽 적 쪽으로 휘고, 방을 나가면 표시가 사라진다. 티그의 도전장은
  전투 중에 쓰면 보스방 문 앞으로 이동해 바로 보스전이 시작되고, 떠난 방에 다시 들어가면 첫 웨이브부터 나온다. 보스방
  안에서는 사용되지 않는다. 골디의 초대장은 비밀방이 있는 층(`F1`의 `Find secret F1`으로 seed를 찾는다)에서 쓰면 플레이어는 제자리에 있고,
  폭탄이나 패널의 비밀방 버튼으로 비밀방에 들어가면 골디가 서 있는 상점이 되어 있으며 미니맵에 `G`로 보인다. 전투 중, 비밀방이
  없는 층, 보상을 이미 받은 비밀방, 이미 골디 상점인 층에서는 사용되지 않는다. 앨리스의
  타로카드는 패널 아래 줄에 `Tarot x1`과 바뀐 능력치(예: `AttackDamage +0.08`)가 보이고 같은 seed로 다시 시작해 같은 순서로
  쓰면 같은 결과가 나와야 한다. 시각 이펙트는 아직 없다.

- Spell-4 멤버십카드: 메뉴 `Trickal Fan Game > Week 22 > Setup Spell-4 Membership Card`가
  `Assets/Items/single-spell-membership-card.asset`(Epic 일회용 스펠, 2026-12-02 Rare에서 상향, 효과 42 `FreeCurrentShopOffers`, 수치 필드 없음)을
  GUID를 보존하며 멱등 구성하고, 이름·설명과 상점 화면의 `무료`·`받기` 글리프를 추가한 뒤 Chest-1의 표 구성을 다시 실행해
  상자 스펠 풀에 넣는다. Scene과 Prefab은 바꾸지 않는다. Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서
  `pnpm prisma:seed`를 다시 실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Spell-4 Membership Card`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Spell4Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 효과 42 번호, 계약·설명·글리프, 상자 스펠 목록 편입과 선택 보상 풀 제외, 상점 밖(시작·전투·보물·보스방)
  미소비, 일시정지 미사용, 상점에서 소비와 전 상품 가격 0(진열 가격 기록은 유지), 다른 상점 가격 유지, `무료` 표시,
  골드 없이 아이템 1회 수령·재수령 거부, 골드가 있어도 미차감, 이미 무료인 상점에서 재사용 시 효과 없이
  소비, 상점 재구성 후 무료·판매 상태 유지, 전 상품 판매 완료 상점에서 효과 없이 소비, 새 Run에서 재고 초기화를 검사한다.
  관련 회귀는 `VerifyWithRegressionsBatch`(Gold-0과 그 안의 Special-4 상점·Slot-0·Spell-5·Jjangsem-1·Chest-2·Chest-1·개발 패널
  포함)다. 2026-10-06 두 배치 통과·종료 코드 0, Backend Jest 134개 통과.
  수동 확인: 위 Setup 메뉴 실행 → Game Scene Play → 열쇠로 상점에 들어가기 전에 `F1` → `— Spell slot —`의
  `Drop 멤버십카드`로 카드를 주워 Left Shift로 사용하면 사용되지 않고 슬롯에 남아야 한다. 상점 안에서 사용하면 카드가
  사라지고, 시스트에게 `E`로 연 상점 화면의 남은 상품 가격이 모두 `무료`로 바뀌며, 골드가 0이어도 `받기`로 하나씩 받을 수
  있고 골드가 줄지 않아야 한다. 받은 칸은 `판매 완료`가 되어야 한다. 방을 나갔다 들어와도 남은 상품이 `무료`로 남아 있어야
  한다(Shop-0 이후 화면 기준. 이전에는 월드 진열대에서 `[E] 받기`로 받았다).

- Shop-1 골디 상점: 새 에셋은 없다. 메뉴 `Trickal Fan Game > Week 22 > Setup Shop-0 Shop UI`를 다시 실행하면 `ShopView`에
  제목·상점지기 이름·대사·패널 참조가 연결되고 골디 문구 글리프가 추가된다(멱등, GUID 보존). 층 생성이 비밀방의 20%를
  골디 상점으로 표시하고(`GeneratedRoomNode.IsGoldiShop`), 조립기가 그 방에 같은 `ShopRoom` Prefab을 골디 재고
  (`ShopKind.Goldi`: Rare 이상 아티팩트 3 + 소모품 3, 일반 가격)로 놓는다. 골디 그림은
  `Assets/Resources/UserArtwork/goldi.png`를 쓴다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Shop-1 Goldi Shop`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week23Shop1Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  seed 1~1000의 비밀방 대비 골디 비율(15~25%)과 재현, 골디 상점이 일반 비밀방과 같은 구조(보상형 정의·무잠금·숨김
  통로)인 점, 재고 6개의 재현·Rare 이상 우선·부족분만 하위 등급·일반 가격, 방의 골디 이름표와 그림·보물 보상 없음·
  같은 층 일반 상점과 재고 분리, 멤버십카드의 골디 상점 인식, 화면의 골디 제목·이름·대사·초상화·금색 패널, 골드 부족
  거부와 1회 구매, 무료 전환과 무료 수령, 층 재구성 뒤 종류·판매·무료 상태 유지, 이어서 연 일반 상점의 원래 모습
  복원, 골디가 없는 층의 비밀방 보상 유지를 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Special-3, Shop-0과 그
  안의 Gold-0·Special-4·Resource-1·Spell-4·Slot-0·Reward-3·개발 패널)다. 2026-10-08 두 배치 통과·종료 코드 0. 이 과정에서
  Shop-0·Special-4 검증기가 아티팩트 그림과 `PlayerStats` 초기화를 반영하도록 고쳤다.
  수동 확인: `FrontendScene` Play → `F1`의 `Find Goldi shop F1` → `Restart Run with this seed` → `— Shop —`의
  `Go to Goldi shop`(또는 `+10 Bomb`으로 비밀 벽을 폭파)으로 들어간다. 방 중앙에 골디와 `골디` 이름표가 보이고, 옆에서
  `E`로 연 화면이 금색 패널·`골디의 상점`·골디 초상화로 보여야 한다. 윗줄 아티팩트 3개가 희귀 이상이고 가격이 일반
  상점과 같아야 하며, `+10 Gold`로 구매·`판매 완료`, 멤버십카드(`— Spell slot —`의 `Drop`)로 `무료` 전환이 되어야 한다.
  방을 나갔다 돌아와도 판매·무료 상태가 유지되고, 같은 Run의 일반 상점은 시스트 화면 그대로여야 한다. 미니맵에서 발견한
  골디 상점이 `G`로 보여야 한다. 시스트와 골디가 플레이어와 같은 크기로 보이고, 걸어서 통과할 수 없으며, 몸에 붙어 선
  상태에서 `[E] 상점 열기`가 보여야 한다.
- Chapel-1 교단(2026-11-30, [32-chapel-plan.md](../plans/active/32-chapel-plan.md)): 원화는 `python -I docs/art-prompts/chapel-room-v1/build_unity_art.py`가
  Downloads의 `교단.png`·`네르.png`·`네르 따라하는 스피키.png`에서 만든다. 메뉴 `Trickal Fan Game > Chapel > Setup Chapel-1 Chapel`이
  `Assets/Art/Chapel`·키퍼 그림 가져오기 설정, `Assets/Prefabs/ChapelRoom.prefab`(네르·말풍선·`[E]대화하기`·몸·Enemy 레이어 피격 판정),
  `Assets/Chapel/chapel-definition.asset`, Game HUD의 `ReferenceFrame/Dialogue`(대화창)를 만들고 `RoomGraphAssembler`에 연결한다(멱등).
  자동 검증 메뉴는 `Trickal Fan Game > Chapel > Verify Chapel-1 Chapel`, 배치는 Unity `-batchmode -quit -projectPath <game 경로>
  -executeMethod TrickalFanGame.Editor.ChapelVerification.SetupAndVerifyBatch -logFile <로그 경로>`(Setup이 Game Scene을 저장한다),
  회귀는 `VerifyWithRegressionsBatch`. 개발 패널: `— Seed —`의 `Find Nere chapel F1`·`Find Speaky chapel F1`, `— Chapel —`의
  `Go to chapel`, `Secret room -> Nere chapel`/`Speaky chapel`(보상 받기 전 비밀방을 바로 교단으로), `Talk to keeper`, `Attack keeper`,
  `Forgive chapel expulsion`(층을 다시 불러야 교단이 열린다). 수동 확인 순서는 32번 §3.4.
- Dynamite-0 마리의 다이너마이트(2026-12-01): 원화 `Assets/Resources/UserArtwork/artifact-mari-dynamite.png`(Downloads의
  `마리의 다이너마이트.png`). 메뉴 `Trickal Fan Game > Dynamite-0 > Setup Mari Dynamite`가 `Assets/Items/artifact-mari-dynamite.asset`
  (희귀·1스택·보물방 풀)을 만들고 Game Scene 선택 보상 풀과 TMP 글리프에 넣는다(멱등, Game Scene 저장). 자동 검증 메뉴는
  `Trickal Fan Game > Dynamite-0 > Verify Mari Dynamite`, 배치는 `-executeMethod TrickalFanGame.Editor.Dynamite0MariDynamiteVerification.SetupAndVerifyBatch`,
  회귀는 `VerifyWithRegressionsBatch`. 수동 확인: Game Scene Play → `F1` `— Resources —`의 `+10 Bomb` → `— Artifact —`의
  `Drop 마리의 다이너마이트` → 줍는다. HUD 폭탄 칸과 바닥 폭탄 드랍이 다이너마이트 그림으로 바뀌고 개수는 그대로여야 한다.
  `F`로 설치하면 다이너마이트 그림과 반경 2.2m(폭탄의 1.375배, Tele-0 전에는 2.75m)의 빨간 점선 원이 함께 점점 빠르게 깜박이다 0.75초 뒤 폭탄보다 넓게 터진다
  (일반 폭탄·폭발 장애물도 반경 2m 점선 원이 깜박인다, Dynamite-1). 불꽃 3개가 꼬리를 그리며 바깥쪽으로 날아가 떨어지고,
  떨어질 자리에 반경 1m 빨간 점선 원이 먼저 보인 뒤 본 폭발 약 0.7초 후부터 하나씩(0.12초 간격) 작게 터져야 한다(각 10 피해).
  불꽃 방향은 폭발마다 137.5°씩 돌아간다. 패널 `— Artifact —` 위쪽 상태 줄에 `Dynamite: damage 60  radius 2.2m  sparks 3 x 10`이 보인다.
- Exclusive-0 캐릭터 전용 아티팩트(2026-12-01): 메뉴 `Trickal Fan Game > Exclusive-0 > Setup Exclusive Artifacts`가 `item-13`
  에르핀의 지팡이와 `item-11` 다야의 다이아몬드 커터의 효과를 `PhaseGArtifactCatalog` 값으로 다시 쓰고 지팡이에 에르핀 전용 효과를 넣는다
  (멱등, GUID·풀 유지, Scene 저장 없음). 자동 검증 메뉴는 `Trickal Fan Game > Exclusive-0 > Verify Exclusive Artifacts`, 배치는
  `-executeMethod TrickalFanGame.Editor.Exclusive0ArtifactVerification.SetupAndVerifyBatch`, 회귀는 `VerifyWithRegressionsBatch`.
  Run의 캐릭터는 `RunSession.BeginRun`이 `PlayerInventory.ConfigureCharacter`로 넘기고, RunSession이 없는 테스트 방은 에르핀으로 본다.
  수동 확인: Game Scene Play → `F1` `— Artifact —`의 `Drop 에르핀의 지팡이` → 줍는다. 획득 알림·ESC 목록 설명이
  `공격력 +5% · 최대 SP +1 · 고학년 쿨타임 -8%` 다음 줄에 황금색 `에르핀 전용: 저학년 투사체 +2`이고 SP 칸이 하나 늘며, 저학년 스킬이 6발,
  고학년 스킬 쿨타임 표시가 8% 짧아야 한다(기본 30초 기준 27.6초). `Drop 다야의 다이아몬드 커터`는 설명 끝에
  `디버프 걸린 적에게 주는 직접 피해 +20%`가 보여야 한다(디버프는 지금 중독·화상·감전).
  네르가 맞은 뒤 대화창 초상화(2026-12-01): 마지막 줄 앞까지는 `nere-dialogue-hurt`, 마지막 줄은 `nere-dialogue-angry`(`ChapelScript.NereExpulsionArtworkKey`).
  `python -I docs/art-prompts/nere-dialogue/build_portraits.py <불편한 표정의 꼬마 수녀 캐릭터.png> <도끼 든 앙증맞은 수녀 캐릭터.png>
  game/Assets/Resources/UserArtwork`가 기존 `nere-dialogue.png`와 같은 원형 테두리로 자른다. 개발 패널 `— Chapel —`의 `Attack keeper`로 확인한다.
- Debuff-0 적 디버프 아이콘(2026-12-01): 일반 적 체력바 오른쪽에 걸린 디버프 아이콘을 `DebuffKind` 순서(중독·화상·감전)로
  보여주고, 2스택부터 아이콘 옆에 `×2`처럼 표시한다(화상은 중첩이 없어 숫자 없음). 보스는 보스 HUD의 이름 글자 끝 바로 오른쪽에
  조금 더 크게(26px) 표시한다(`GameBossHudView` 아래 `Boss Name/Debuff Icons`). 아이콘은 투명한 128px PNG로
  `Assets/Resources/StatusIcons/<id>.png`에 저장한다. 새 원화는 `python -I docs/art-prompts/status-icons/build_icons.py
  --poison <독.png> --burn <화상.png> --shock <감전.png>`로 변환할 수 있다. 메뉴 `Trickal Fan Game > Debuff-0 > Setup Enemy Debuff Icons`가 아이콘
  임포트 설정과 Game Scene의 HUD-6 체력바 템플릿·HUD-5 보스 이름 아래 `Debuff Icons` 줄을 구성한다(멱등, Game Scene 저장).
  아이콘 그림만 바꿀 때는 같은 이름의 png를 덮어쓰면 된다(Setup 재실행 불필요). 자동 검증 메뉴는
  `Trickal Fan Game > Debuff-0 > Verify Enemy Debuff Icons`, 배치는
  `-executeMethod TrickalFanGame.Editor.Debuff0EnemyDebuffIconsVerification.SetupAndVerifyBatch`, 회귀는 `VerifyWithRegressionsBatch`.
  새 디버프는 `EnemyStatusEffects`의 `DebuffKind`·`DebuffStacks`·`DebuffId`에 추가하고 같은 id의 아이콘을 넣으면 HUD에 표시된다.
  수동 확인: Game Scene Play → `F1` `— Artifact —`에서 `Drop 비비의 수은`·`Drop 활활 불타활`·`Drop 앗땃따건`을 주워
  적을 때린다. 체력바 오른쪽에 연두색 해골·주황색 불꽃·하늘색 번개가 붙고, 중독·감전이 2스택 이상이면 검은 테두리가 있는 흰색 `×N`이 보여야 한다. 같은 상태로
  `— Boss room —`에서 보스방으로 가 보스를 때리면 보스 HUD 이름 바로 오른쪽에 같은 아이콘이 보여야 한다.
- 상점지기 NPC(2026-10-08): `Week20Special4Setup`(Shop-0 Setup이 호출)이 `ShopRoom.prefab`의 `Shopkeeper` 아래에
  `Body`(Environment 레이어, 반지름 0.5 원형 충돌체, 트리거 아님)를 두고 초상화를 플레이어 스프라이트 크기
  (`ShopKeeper.PortraitWorldSize` 1.254)에 맞춘다. 런타임에 그림이 바뀌어도 `ShopKeeper`가 같은 크기로 다시 맞춘다.
  `Week23Shop1Verification`이 Game Scene의 플레이어 스프라이트와 크기를 비교하고 충돌체·대화 범위를 검사한다.
- NPC 표시 순서와 말풍선(2026-10-09): 같은 Setup이 초상화의 정렬 순서를 `NpcPresentation.BodySortingOrder`(-2, 플레이어 0·
  비행 그림자 -1보다 아래)로 두고, `NpcSpeechBubbleSetup.Ensure`로 `Shopkeeper/Speech Bubble`(검은 테두리·흰 상자·꼬리·
  글자, 숨긴 채 저장)을 만든다. 말풍선 스프라이트는 `Assets/Art/Npc/speech-bubble.png`(9-slice)다. 새 NPC의 Setup도 같은
  `Ensure`를 호출하면 된다. 런타임에는 `ShopKeeper`가 대화 범위 안에서 `NpcSpeechBubble.Show(대사)`를 부르고 글자 길이에
  맞춰 상자 크기를 잡는다. `Week23Shop1Verification`이 정렬 순서, 두 상점지기의 대사·색·크기·이름표 위 배치, 범위 이탈과
  상점 화면 개방 시 숨김을 검사한다. 2026-10-09 `SetupAndVerifyBatch`·`VerifyWithRegressionsBatch` 통과·종료 코드 0.
  실제 화면 확인(사용자, 2026-10-09): 말풍선이 뜨고 대사가 잘 보인다. 충돌체와 대화 범위도 확인했다. 말풍선 디자인은
  이후 에셋으로 교체할 예정이라 지금 모양은 임시다. 플레이어가 NPC 앞에 그려지는 것도 확인했다.
- 기본 글꼴(2026-10-08): `ONE Mobile POP`. 메뉴 `Trickal Fan Game > Fonts > Setup Default Font (ONE Mobile POP)`가
  `Assets/Fonts/ONE Mobile POP.ttf`를 기존 TMP 글꼴 에셋 `Assets/Fonts/Frontend Noto Sans KR.asset`의 원본 글꼴로 바꾸고
  (에셋 이름·GUID·Material은 유지, 담겨 있던 글자를 새 글꼴로 다시 생성) TMP Settings의 기본 글꼴로 지정한다. 멱등이다.
  검증 메뉴는 `Trickal Fan Game > Fonts > Verify Default Font`, 배치는 `-executeMethod
  TrickalFanGame.Editor.DefaultFontSetup.SetupAndVerifyBatch`다. 2026-10-08 배치 통과·종료 코드 0, 이어서 Shop-1 회귀 배치
  통과. 글자 폭이 달라졌으므로 Frontend·HUD·보상 선택·일시정지·상점 화면에서 글자가 칸을 넘치지 않는지는 실제 화면으로
  확인해야 한다(미확인). 글꼴 라이선스는 `Assets/Fonts/README.md` 참고.

- Shop-0 일반 상점 3×3 화면: 메뉴 `Trickal Fan Game > Week 22 > Setup Shop-0 Shop UI`가 Special-4의 카탈로그와
  `Assets/Prefabs/ShopRoom.prefab`을 다시 구성해 옛 상품대(`Stall 1~4`)를 지우고 방 중앙에 `Shopkeeper`(시스트
  플레이스홀더, Pickup 레이어 트리거, 이름표와 `[E] 상점 열기` 안내)를 두며, Game Scene HUD `ReferenceFrame` 아래에
  `Shop Overlay`(왼쪽 시스트 초상화·보유 골드, 가운데 3×3 칸, 오른쪽 상품 설명·`구매`·`닫기`)와 `ShopSession`·`ShopView`를
  만들고 조립기 `RoomGraphAssembler.shopSession`에 연결한다. GUID를 보존하며 멱등이고 화면 글리프를 추가한다. 시스트
  에셋이 생기면 Prefab의 `Shopkeeper/Portrait` 스프라이트와 Scene의 `Shop Overlay/Shop Panel/Keeper Portrait` 스프라이트를
  바꾸면 되고, Setup을 다시 실행해도 지정한 스프라이트는 유지된다. Special-4 Setup(`Week20Special4Setup`)도 같은 Prefab
  구성 코드를 쓰므로 다시 실행해도 상품대가 돌아오지 않는다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Shop-0 Shop UI`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Shop0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 상품 수 3+3과 9칸, 가격·무료·판매 완료 표기와 글리프, Scene의 세션·화면·9칸 참조와 숨김 저장, Prefab의
  시스트와 누락 스크립트 없음, 시스트에서 떨어져 있으면 미개방, 열쇠 입장 뒤 개방과 이동·공격·스킬·방 이동·재개방 차단,
  재고 그대로 표시와 아랫줄 빈 칸, 칸 이동과 가장자리 멈춤, 빈 칸 구매 불가, 골드 부족 거부, 골드 획득 즉시 반영, 아이템
  1회 구매·재구매 거부, 소모품의 시스트 앞 드롭, 닫기 후 조작 복구와 같은 프레임 일시정지 차단, 재개방 시 판매 상태 유지,
  열린 화면에서 무료 전환(`무료`·`받기`)과 무료 1회 수령, 층 재구성 시 화면 닫힘과 재방문 상태 유지, Run 종료 시 닫힘을
  검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Gold-0과 그 안의 Special-4·Resource-1, Spell-4, Slot-0, Reward-3, 개발
  패널)다. 2026-10-06 두 배치 통과·종료 코드 0.
  수동 확인: 위 Setup 메뉴 실행 → `FrontendScene` Play → `F1`의 `Find shop F1`·`Restart Run with this seed`·`+10 Key/Gold`·
  `Go to shop door`로 상점에 들어간다. 방 중앙의 시스트 옆에서 `[E] 상점 열기`가 보이고 `E`로 화면이 열려야 한다. 윗줄
  아티팩트 3개, 가운뎃줄 하트·열쇠·폭탄, 아랫줄 빈 칸이 보이고, 방향키/WASD로 칸이 바뀌며 오른쪽 설명이 따라 바뀌어야
  한다. Enter로 사면 골드가 줄고 칸이 `판매 완료`가 되며, 소모품은 화면을 닫으면 시스트 앞 바닥에 있어야 한다. 화면이 열린
  동안 캐릭터가 움직이거나 공격하지 않아야 하고, Esc는 화면만 닫고 일시정지를 열지 않아야 한다. 글자가 칸 밖으로
  넘치거나 깨지는지, 16:9가 아닌 해상도에서 화면이 잘리지 않는지도 본다.

- Obstacle-5 자원 특화 장애물: 메뉴 `Trickal Fan Game > Week 23 > Setup Obstacle-5 Resource Obstacles`가
  `Assets/Rooms/ObstacleVariants/`의 `gold-rock`·`mayo-key-bundle`·`erpin-snack-box`·`eshur-bread-box`·
  `ricotta-food-box`·`sist-vault` 종류 에셋과 `Assets/Items/Drops/obstacle-<종류>-drop-table.asset` 드롭 표를 만들고,
  `fairy-kingdom-obstacle-variants.asset`에 마리의 폭탄상자와 함께 가중치(25/25/15/15/10/5/5, Obstacle-6의 3종 15/7/3 포함)로 등록하며, Game Scene
  생성기의 Room 콘텐츠 버전을 11로 올린다(Obstacle-6 이전에는 10). GUID를 보존하며 멱등이다. Obstacle-4 Setup(`Week20Obstacle4Setup`)도 같은
  표 구성 코드를 쓰므로 다시 실행해도 새 종류가 빠지지 않는다. 시스트의 금고 희귀 스펠 목록은 Setup 시점의 구현된
  일회용 스펠 전체이므로 스펠을 추가하면 Setup을 다시 실행한다(검증기가 불일치를 실패로 알린다).
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Obstacle-5 Resource Obstacles`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week23Obstacle5Verification.SetupAndVerifyBatch -logFile <로그 경로>`다. Setup 2회와
  Obstacle-4 표 재구성 뒤 GUID, 표 가중치와 40% 방 확률, 종류별 타수·파괴 규칙·드롭 수·드롭 확률과 주 자원 비중,
  음식상자의 희귀도·드롭 순서, 8192 seed의 방당 최대 1개·반복 재현·종류별 등장 비율, 모든 후보 슬롯이 어떤 종류에서도
  제자리의 낮은 장애물로 남는지, 여러 픽업의 칸 안 분산·seed 재현·재구성 시 미재드롭, 금고의 타수 무시·열쇠 1개 소비·
  폭탄 개봉·1회 지급·희귀 아이템 5%와 스펠/아티팩트 픽업을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`
  (Obstacle-4와 그 안의 Obstacle-1·2, Difficulty-1, Encounter-4, Special-2, 그리고 Special-3, Terrain-0)다.
  2026-10-06 두 배치와 개발 패널 회귀 `Week20DevPanelVerification.Verify`가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → 장애물이 있는 전투방에서 `F1` 패널 `— Obstacle —`의 `Make <종류>`로 가장 가까운
  장애물을 바꾼다. 색이 종류별로 바뀌고, 황금돌·열쇠꾸러미·음식상자는 4타 또는 폭탄으로 부서지며 드롭이 성공하면 표의
  개수만큼 픽업이 장애물 자리 주변에 흩어진다. `Make sist-vault`는 공격으로 부서지지 않고, 열쇠 없이 닿으면 변화가
  없으며, `+10 Key` 뒤 닿으면 열쇠 1개가 줄고 골드·열쇠 픽업 3개가 나온다. 폭탄(F)으로도 열쇠 소비 없이 열린다. 방을
  나갔다 돌아와도 부서진 장애물은 다시 생기지 않고 다시 드롭하지 않는다.

- Obstacle-6 나머지 장애물: 메뉴 `Trickal Fan Game > Week 23 > Setup Obstacle-6 Remaining Obstacles`가 Obstacle-5 Setup을
  먼저 실행해 `explosive-box`·`shady-random-box`·`mayo-collection-box` 종류 에셋(폭발 상자는 드롭 표 없음)을 같은 특수
  장애물 표에 등록하고, 나무 4그루가 놓인 `Assets/Rooms/Prefabs/room-basic-tree-grove.prefab`과 템플릿
  `basic-tree-grove`를 만들어 Game Scene 생성기 목록에 추가한 뒤 Encounter-4 Setup으로 SpawnPoint 4~5번을 붙인다. GUID를
  보존하며 멱등이다. 폭발하는 종류는 `Assets/Prefabs/PlacedBomb.prefab`을 그대로 쓰므로 폭탄 수치를 바꾸면 함께 바뀐다.
  새 Layout을 추가하면 `Week19Encounter4Setup.AddedSpawnPoints`와 Difficulty-1의 장애물 Layout 목록에도 등록해야 한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Obstacle-6 Remaining Obstacles`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week23Obstacle6Verification.SetupAndVerifyBatch -logFile <로그 경로>`다. Setup 2회 GUID, 폭탄
  반경 1.6(Tele-0)과 폭탄 Prefab 공유, 폭발 상자의 2타·즉시 폭발(Bomb-Chain, 폭발에 휘말리면 숨김 상태로 0.12초 뒤 연쇄, 랜덤박스 폭발은 보이는 폭탄·도화선 0.5초 유지)·적 30 피해·플레이어 1칸 피해·반경 1.6 안 장애물만 파괴·금고
  개봉·연쇄·1회 적용·재구성 시 미폭발, 랜덤박스의 seed 재현과 폭발 25%·쥬비 5마리 15%·지급 약 50%·네 결과의 배타성, 수집품 상자의 픽업
  2개 확정·아티팩트 25%, 비행 중 금고 겹침 개봉(열쇠 1개, 열쇠 없으면 통과), 나무 Layout의 방 계약·512 seed 선택·높은
  장애물 구성과 기존 기둥의 낮은 장애물 유지를 검사한다(나무의 파괴·비행 차단 규칙은 Obstacle-7 검증기). 관련 회귀는 `VerifyWithRegressionsBatch`(Obstacle-5와 그 안의
  Obstacle-1·2·4, Difficulty-1, Encounter-4, Special-2·3, Terrain-0, 그리고 Flight-0, Chest-0, 개발 패널)다. 2026-10-06 두
  배치가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → 장애물이 있는 전투방에서 `F1` 패널 `— Obstacle —`의 `Make explosive-box`로 바꾼 뒤 2타로
  부수면 폭탄 없이 그 자리에서 바로 폭발해 가까운 적·플레이어가 피해를 받고 주변 장애물이 부서진다. 폭발 상자가 이어진
  방에서는 한 개를 치면 이웃 상자가 0.12초 간격으로 차례로 터진다. `Make shady-random-box`는 부술 때마다
  폭발·쥬비 5마리·픽업 3개·꽝 중 하나(방과 슬롯마다 고정), `Make mayo-collection-box`는 항상 픽업 2개가 나온다. 폭탄(F)의 폭발
  범위가 전보다 작은지 본다. `Golden exclusive`의 가짜 날개를 얻어 비행한 뒤 `Make sist-vault`와 `+10 Key`로 금고 위를
  지나가면 열쇠 1개가 줄고 열린다. seed를 바꿔 `basic-tree-grove` 방(초록 나무 4그루)을 찾아 걸어서도 비행으로도 나무를
  통과하지 못하고 투사체가 막히는지 본다. 나무의 파괴 규칙은 Obstacle-7에서 바뀌었다(아래).

- Obstacle-7 나무 파괴·화상 발화: 별도 Setup 메뉴는 없고 Obstacle-6 Setup(`Week23Obstacle6Setup`)이 나무를 종류가 고정된
  `DestructibleObstacle`(`tree`, 4타, 드롭 표 없음, 비행 차단, 발화 2타)로 만든다. 이전의 `RoomStaticObstacle`은 같은
  오브젝트에서 제거한다. 이 Setup은 Layout Prefab을 원본에서 다시 만들기 때문에 실행할 때마다
  `room-basic-tree-grove.prefab` 내부 fileID가 바뀐다(Prefab GUID와 내용은 유지).
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Obstacle-7 Tree Breaking`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week23Obstacle7Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, Layout 방 계약과 나무 4그루의 구성(고정 장애물·후보 슬롯 없음), 512 seed에서
  드롭·폭발·적·희귀 아이템 없음, 1~3타 동안 비행 차단 유지와 4타 파괴, 폭탄 파괴, 재구성 시 부서진 상태 복원, 화상
  아티팩트 보유 시 2타 발화(1타에는 미발화)·불타는 중 비행 차단·불탄 채 파괴의 Run 기록 1회, 3타 뒤 보유 시 미발화,
  폭탄의 불탄 나무/불붙지 않은 나무 구분, 일반 장애물 미발화, 재구성 시 중복 기록 없음, 새 Run 초기화, 개발 패널 토글,
  Game Scene 조립 경로에서 방 상태·플레이어 스탯 연결을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Obstacle-6과
  그 회귀 전체, Enemy-6, Special-3)다. 2026-10-06 두 배치가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → seed를 바꿔 `basic-tree-grove` 방(초록 나무 4그루)에 들어간다. `F1` 패널 `— Obstacle —`의
  `Nearest tree … n/4 hits` 줄로 타수를 본다. (1) 토글을 끈 채 나무를 4번 때리면 점점 어두워지다 부서지고 아무것도 나오지
  않는다. 부서지기 전에는 걸어서도 `Golden exclusive`의 가짜 날개로 비행해서도 통과하지 못하고, 부서진 칸은 지나갈 수
  있다. (2) 다른 나무 옆에 폭탄(F)을 놓으면 한 번에 부서진다. (3) `Hold a burn artifact (trees catch fire)`를 켜고 나무를
  2번 때리면 주황색으로 불타고 줄에 `BURNING`이 뜨며, 2번 더 때리면 부서지고 `burned this Run`이 1 늘어난다. (4) 방을
  나갔다 돌아와도 부서진 나무는 다시 생기지 않고 `burned this Run`이 다시 늘지 않는다.

- Trap-0 함정 7종: 메뉴 `Trickal Fan Game > Week 25 > Setup Trap-0 Trap Prefabs`가 `Assets/Prefabs/Traps/`에 종류별 Prefab
  7개(`trap-floor-spikes`·`trap-periodic-spikes`·`trap-damage-puddle`·`trap-spiderweb`·`trap-fire`·`trap-spiked-rock`·
  `trap-poison-mushroom`)를 만들고 `Assets/Art/Drafts/FairyKingdom/Traps/`의 원화를 연결한다. 바닥형 4종은 Collider가 없고,
  불·가시 돌·독버섯은 종류가 고정된 `DestructibleObstacle`(Environment 레이어, 3타·4타·2타)이다. GUID를 보존하며 멱등이다.
  기본 장애물 드롭 표(`obstacle-basic-drop-table`)는 읽기만 하고 다시 만들지 않는다. 방에 배치하는 Layout은 Trap-1에서
  추가했다(아래 항목).
  자동 검증 메뉴는 `Trickal Fan Game > Week 25 > Verify Trap-0 Traps`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Trap0Verification.Verify -logFile <로그 경로>`다
  (Setup 2회 GUID 확인까지는 `SetupAndVerifyBatch`). Prefab 7개의 구성과 원화 연결, 플레이어 피해 반 칸·발 중심~발바닥 세로선이 그림 타원에 걸칠 때만 판정(위로 0.3 더 넓음, 칸 안이라도 그림 밖이면 미판정)·
  피격 무적 공유·같은 함정 1초 간격, 적 고정 피해 5와 중심의 그림 타원 판정·처치 미귀속·방의 생존 수 감소, 비행 플레이어·비행 적의
  바닥형 무시, 주기 가시의 1.95초/1.3초(올라오기 0.75초 전 예고, 2026-12-15 1.5/0.4/1.5초에서 변경)·A/B 반 주기·재진입 시 초기화, 거미줄 감속 40%(피해 없음)와 폭탄 제거,
  불 3타·물줄기 1타·비행 차단, 가시 돌 4타·비행 통과, 독버섯 2타·드롭 없음과 독가스(반경 1.5·3초·발 중심 기준 플레이어 1회·적 1초마다
  중독 최대 3스택·중독 처치의 플레이어 귀속), 재구성 시 꺼진 불·부서진 가시 돌·독버섯·제거된 거미줄 보존을 검사한다.
  관련 회귀는 `VerifyWithRegressionsBatch`(Obstacle-1, Obstacle-7, Enemy-6, Special-2, Passive-4, 상태 이상 이펙트, 요정왕국
  원화, 개발 패널의 단독 `Verify`)다. Obstacle-7의 회귀 묶음은 그 안의 Chest-0 검증이 원화 연결 이후의 상자 Prefab 색을
  통과시키지 못해(Trap-0 이전부터) 묶지 않았다. 이 묶음의 개발 패널 검증은 `SecretPit.prefab`을 임시
  스프라이트로 다시 쓰므로 실행 뒤 그 파일은 되돌린다.
  2026-10-12 최종 판정 기준으로 `Verify`와 `VerifyWithRegressionsBatch`가 종료 코드 0으로 통과했고, 아래 수동 확인도
  사용자가 마쳤다.
  수동 확인: Game Scene Play → `F1` 패널 `— Trap —`. `Place <종류>`는 플레이어 오른쪽 칸에 함정을 놓고, 첫 줄에 가장
  가까운 함정의 종류·판정 크기(`hit 1x0.37` 형태, 밟은 것으로 판정되면 `ON`)·주기 가시 상태(`Lowered`/`Raised`, A/B)·타수가, 둘째 줄에 `Web slow`와 `gas clouds`가
  나온다. (1) `Place FloorSpikes`·`Place DamagePuddle` 위에 서면 1초마다 반 칸씩 깎이고, 적에게 맞은 직후에는 깎이지
  않는다. (2) `Place PeriodicSpikes`는 내려간 상태에서 예고 없이 2초 동안 올라와 그때만 피해를 준다. 토글을 켜고
  하나 더 놓으면 반대로 움직인다. (3) `Place Spiderweb` 위에서 `Web slow x0.6`이 되고 공격으로는 없어지지 않으며 폭탄(F)에
  없어진다. (4) `Place Fire`는 닿으면 반 칸이고 3번 때리면 꺼진다. 샤샤의 항아리(`— Artifact —` Drop)를 얻으면 물줄기 1번에
  꺼진다. (5) `Place SpikedRock`은 닿으면 반 칸, 4번 때리면 부서진다. (6) `Place PoisonMushroom`을 2번 때리면 독가스가
  3초 남아 플레이어는 한 번만 반 칸 깎이고, 가스 안의 적은 `Nearest status`에 poison 스택이 3까지 쌓인다. (7) `Golden
  exclusive`의 가짜 날개로 비행하면 가시·장판·거미줄을 무시하고 가시 돌·독버섯 위를 지나가며 불에는 막힌다. (8) 적을
  가시·장판 위로 유인하면 적도 피해를 받고, 그렇게 죽은 적으로도 방이 클리어된다. (9) 방을 나갔다 돌아오면 꺼진 불·부서진
  가시 돌·독버섯·제거된 거미줄은 그대로 없다(개발 패널로 놓은 함정은 층을 다시 만들면 사라진다).

- Enemy-6 쥬비: 메뉴 `Trickal Fan Game > Week 23 > Setup Enemy-6 Jyubi`가 추적형 적 Prefab을 풀어 복사한
  `Assets/Prefabs/JyubiEnemy.prefab`을 만들고(근접 공격·이동 애니메이션 컴포넌트 제거, 크기 0.5, 체력 1, 속도 5.2(2026-10-14 5.5에서 조정), 비행
  추적, 반 칸 접촉 피해, `EnemyFlight` 추가, 2026-10-17부터 `EnemyContactRecoil` 튕김 0.85·0.18초 감속 곡선·멈춤 0.3초) Obstacle-5 Setup을 다시 실행해 셰이디의 랜덤박스 종류에 쥬비 5마리 결과를
  연결한다. GUID를 보존하며 멱등이다. Obstacle-5 Setup도 같은 Prefab 구성 코드를 호출한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Enemy-6 Jyubi`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week23Enemy6Verification.SetupAndVerifyBatch -logFile
  <로그 경로>`다. Setup 2회 GUID, Prefab 구성과 누락 스크립트 없음, 플레이어 기본 속도보다 빠르고 1.25배 이하인 속도,
  1·3층에서 정확히 반 칸 피해와 접촉 쿨다운, 반 칸 옵션이 없는 접촉 피해의 1칸 유지, 1~3층 모두 기본 공격 한
  대 처치, 구덩이·낮은 장애물 무시와 나무·벽·플레이어 충돌 유지, 장애물 너머 대상으로의 직선 이동, 방의 추가 적 등록과
  처치 시 방 상태 불변, 통과 중인 플레이어에 겹친 쥬비의 튕김·멈춤·재추적, 플레이어 몸 안의 적이 탄에 맞고 뒤쪽 적은
  맞지 않음을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Obstacle-6과 그 회귀 전체, 하트 체력
  `Hp1HealthUnitsVerification`)다.
  **원화 보존(2026-10-14)**: Enemy-6 Setup은 Obstacle-5를 거쳐 Resource-0(하트)·Resource-1(열쇠·폭탄)·Special-3(비밀
  구덩이) Setup까지 다시 실행한다. 이 Setup들은 원화보다 먼저 만들어져 실행할 때마다 임시 스프라이트·색을 다시 써서
  쥬비 틴트와 픽업·구덩이 그림을 되돌렸다. 이제 요정왕국 원화가 연결됐거나(`FairyKingdomArtworkView`) 사용자 원화
  (`Assets/Resources/UserArtwork/`) 스프라이트를 쓰는 Prefab은 그림·색을 건드리지 않고(`FairyKingdomArtworkSetup.HasAuthoredArtwork`),
  크기·충돌 같은 게임 값만 다시 쓴다. Enemy-6·Enemy-9의 `SetupAndVerifyBatch`는 Setup 전후 원화 연결 Prefab의 스프라이트·색을
  비교해(`FairyKingdomArtworkVerification.SnapshotBoundArtwork`) 바뀌면 실패한다. 2026-10-14 수정 뒤 Enemy-6
  `SetupAndVerifyBatch`가 Prefab 변경 없이 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → 장애물이 있는 전투방에서 `F1` 패널 `— Obstacle —`의 `Next broken random box releases
  enemies`를 켜고 `Make shady-random-box`로 바꾼 장애물을 부순다. 연보라색 작은 적 5마리가 나와 장애물·구덩이 위를 지나
  플레이어에게 곧장 날아오고, 닿으면 하트가 반 칸 줄며, 한 대 맞으면 죽는다. 클리어된 방에서 부숴도 문이 잠기지 않고
  보상이 다시 나오지 않는지, 전투 중에 부수면 쥬비를 다 잡아야 방이 클리어되는지 본다.

- Enemy-7 표시 이름·쥬비 Encounter·쫄따구 사망 폭발: 메뉴 `Trickal Fan Game > Week 25 > Setup Enemy-7 Jyubi Swarm and
  Crumb Blast`가 난이도 표에 쥬비 위협 점수 1을 넣고, 적 roster에 `Jyubi` 역할 → `JyubiEnemy.prefab`을 더하고, 프로필마다
  `spawn-<프로필>-jyubi-swarm-v1` Encounter(Small·Basic·Wide 3+3, Tall·Large 4+3, 선언 위협 6·7)를 만들고,
  `BuseureogiCrumbMinion.prefab`에 `EnemyDeathExplosion`(예고 0.6초, 반경 1.2, 1칸)을 붙이고, Game Scene의
  `encounterContentVersion`을 13으로 올린다. GUID를 보존하며 멱등이다. **코드만 받고 이 Setup을 실행하지 않으면 난이도
  표에 쥬비 점수가 없어 층 생성이 명시적으로 실패한다.** Spawn-2·Difficulty-1 Setup을 다시 실행해도 쥬비 roster와 점수는
  유지된다. 바뀐 표시 이름(산사모-활발·산사모-순수·저혈당 요정-순수)은 `Week25Enemy7Setup.EnemyDisplayNames`에 있고 Prefab
  이름은 그대로다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 25 > Verify Enemy-7 Jyubi Swarm and Crumb Blast`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Enemy7Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID와 컴포넌트 미중복, 이름이 바뀐 3종의 Prefab·역할 연결 보존, 쥬비 위협 1과
  roster, `jyubi-swarm`의 방 크기별 구성·위협·쉬움 등급과 기존 Encounter의 쥬비 미포함, 15가지 출입구 조합 배치, 512개
  seed의 선택·재현과 런타임 Prefab 연결, 두 웨이브 처치 뒤 방 클리어, 쫄따구 폭발의 0.6초 예고·1·3층 정확히 1칸·반경
  밖과 무적 플레이어·다른 적 무피해·1회 판정·자동 제거, 예고 중에도 방이 바로 클리어되는지, 보스 정리 시 폭발 제거를
  검사한다. 성공 로그는 `Enemy-7 verification passed`로 시작한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Spawn-2,
  Difficulty-1, Encounter-4, Enemy-6의 `Verify`. 검증마다 Game Scene을 새로 연다)다. 2026-10-13 두 배치가 종료 코드 0으로
  통과했다(512개 seed의 전투방 11,709개 중 `jyubi-swarm` 1,415개, 층별 346/367/702). Boss-1 `Verify`는 묶음에서 뺐다.
  쫄따구가 보스 Sprite를 임시로 쓴다는 15주차 단정("Crumb minion must temporarily reuse Buseureogi art…")이 전용 그림
  연결 뒤로 맞지 않아 Enemy-7과 무관하게 실패한다.
  수동 확인: (1) Game Scene Play → `F1` 패널 `— Seed —`의 `Find Jyubi swarm F1` → `Restart Run with this seed`. `— Room
  —`의 `Encounter:`가 `…-jyubi-swarm-v1`인 방에 들어가면 쥬비만 3~4마리 나오고, 다 잡으면 3마리가 한 번 더 나온 뒤
  방이 클리어된다. (2) 아무 방에서 `— Room —`의 `Spawn crumb minion (explodes on death)`로 쫄따구를 불러 잡는다. 죽은
  쫄따구가 그 자리에 멈춘 채 붉어지고 주변에 붉은 원이 0.6초 보이다가 사망 그림과 함께 폭발하고, 원 안에 있으면 하트가 1칸 줄고 밖에 있으면 줄지 않으며, 옆의 적과
  장애물은 그대로다. `Death blasts pending` 숫자가 예고 동안 1이었다가 0이 된다. 클리어된 방에서 불러도 문이 잠기지
  않는다. (3) `— Boss room —`의 버튼으로 부스러기가 나오는 층의 보스방에 가서 소환된 쫄따구가 같은 폭발을 남기는지, 보스를 잡아도
  쫄따구·장애물·날아가던 투사체가 남고 방은 정상 클리어되는지, 남은 쫄따구를 잡으면 여전히 폭발하는지 본다(2026-10-13
  사용자 결정. Setup이 부스러기 보스 Prefab의 `keepsOwnedObjectsOnDefeat`를 켠다. 1~3은 변경 전 구현으로 사용자가 Play
  확인했다. 이 변경 뒤에는 Enemy-7 단독 `Verify`만 다시 통과했고 회귀 묶음은 다시 돌리지 않았다. 플레이 중에는 죽은
  보스 오브젝트를 지우는 처리가 보스의 사망 처리보다 먼저 실행되어 `OnDisable`이 소환물을 지우던 문제가 있었고, 죽은
  보스의 `OnDisable`도 소환물을 넘겨주도록 고쳤다).

- Enemy-8 저혈당 요정-활발: 메뉴 `Trickal Fan Game > Week 25 > Setup Enemy-8 Lively Low Blood Sugar Fairy`가
  `RangedEnemy.prefab`을 풀어 `LivelyLowBloodSugarFairy.prefab`(체력 30, 넉백 무게 1, `FourWayShooterController`)을 만들고,
  요정왕국 원화 `low-blood-sugar-fairy`(폭 1.07, 키 약 1.2)와 임시 빵 발사체 `LivelyFairyBread_Projectile.png`(파와 같은
  PPU 160)를 연결하고, 난이도 표에 `FourWayShooter` 위협 3, roster에 같은 역할 → 이 Prefab을 넣고, `pressure`·`swarm`
  Encounter의 근접 후보를 60/25/15로 다시 구성한 뒤 Game Scene의 `encounterContentVersion`을 14로 올린다. GUID를 보존하며
  멱등이다. **코드만 받고 이 Setup을 실행하지 않으면 난이도 표에 새 역할 점수가 없어 층 생성이 명시적으로 실패한다.**
  Spawn-2·Encounter-4·Difficulty-1 Setup을 다시 실행해도 같은 후보와 점수를 쓴다(`Week25Enemy8Setup.MeleeCandidates`).
  자동 검증 메뉴는 `Trickal Fan Game > Week 25 > Verify Enemy-8 Lively Low Blood Sugar Fairy`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Enemy8Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID와 컴포넌트 미중복, Prefab 수치·원화·파와 같은 크기의 발사체, 이동 방향 분포,
  위협 3·roster·근접 압박 지점, `pressure`·`swarm`에만 60/25/15로 들어가고 선언 위협 범위가 그대로인지, 512개 seed의
  선택·재현·배치 지점과 런타임 Prefab 연결, 한 주기(1.2초 이동 → 0.4초 예고 → 장애물 너머로도 4방향 발사 → 0.6초 회복 →
  다시 이동)와 탄속 5·1.2초 뒤 소멸·1칸 피해, 넉백이 예고를 끊는지, 두 웨이브 처치 뒤 방 클리어를 검사한다. 성공 로그는
  `Enemy-8 verification passed`로 시작한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Enemy-7, Spawn-2, Difficulty-1,
  Encounter-4, 요정왕국 원화의 `Verify`)다. 2026-10-14 두 배치가 종료 코드 0으로 통과했다(512개 seed의 전투방
  11,709개 중 2,750개에 3,518마리, 층별 704/699/1,347방). 같은 날 사용자가 Play로 확인했다.
  수동 확인: (1) Game Scene Play → `F1` 패널 `— Room —`의 `Spawn lively fairy (4-way shots)`로 플레이어 위 3칸에 부른다.
  1.2초쯤 걷다가 멈추고 상하좌우로 경고 화살표가 0.4초 보인 뒤 빵 4개를 쏘고, 빵은 6칸쯤 날아가 사라지며, 맞으면 하트가
  1칸 준다. 0.6초 쉰 뒤 다시 걷고, 걷는 방향은 대체로 플레이어 쪽이다. 예고 중에 때려 밀어내면 그 발사는 나가지 않는다.
  (2) `— Seed —`의 `Find lively fairy F2` → `Restart Run with this seed` 뒤 2층의 이 적이 나오는 방에 들어가 다 잡으면 방이
  클리어되는지 본다.

- Enemy-9 누루링-요정전사: 메뉴 `Trickal Fan Game > Week 25 > Setup Enemy-9 Nururing Fairy Warrior`가 추적형
  `TestEnemy.prefab`을 풀어 분열체 `NururingSplit.prefab`(Prefab 전체 0.7배, 체력 10, 속도 3.25(Play 뒤 3.75에서 조정), 넉백 무게 0.7, 약 등급
  접촉만)과 본체 `NururingFairyWarrior.prefab`(체력 40, 속도 2.5, 넉백 무게 1.2, 추적형과 같은 런지를 중 등급으로, 접촉
  약 등급, `EnemySplitOnDeath` → 분열체 2마리·좌우 0.5)을 만들고, 둘 다 요정왕국 원화 `nururing`(폭 1.3)을 연결한다. 난이도
  표에 `SplittingChaser` 위협 4, roster에 같은 역할 → 본체를 넣고, `pressure` Encounter의 근접 후보를 50/25/15/10으로 바꿔
  선언 위협 범위를 10~16으로 올린 뒤 Game Scene의 `encounterContentVersion`을 15로 올린다(`swarm`은 Enemy-8의 60/25/15
  그대로). GUID를 보존하며 멱등이다. **코드만 받고 이 Setup을 실행하지 않으면 난이도 표에 새 역할 점수가 없어 층 생성이
  명시적으로 실패한다.** Spawn-2·Difficulty-1 Setup을 다시 실행해도 같은 후보와 범위를 쓴다
  (`Week25Enemy9Setup.PressureMeleeCandidates`, `Week19Difficulty1Setup.PressureMaximumThreat`). 자동 검증 메뉴는
  `Trickal Fan Game > Week 25 > Verify Enemy-9 Nururing Fairy Warrior`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Enemy9Verification.SetupAndVerifyBatch -logFile
  <로그 경로>`다. Setup 2회 GUID와 컴포넌트 미중복, 두 Prefab의 수치·원화·0.7배 크기, 위협 4·roster·근접 압박 지점,
  `pressure`에만 50/25/15/10으로 들어가고 10~16을 계산·선언하는지, 512개 seed의 선택·재현·배치 지점과 런타임 Prefab 연결,
  공격·폭탄·중독·함정·원인 불명 사망 모두 좌우 0.5에 분열체 2마리를 한 번만 만들고 분열체가 본체의 층·대상을 이어받아
  0.3초 동안 행동하지 않으며 다시 분열하지 않는지, 개발용 웨이브 처치 뒤에도 분열체 4마리가 웨이브를 붙잡고(Curve-0부터 층 체력
  배율 없음) 마지막 분열체가 죽어야 다음 웨이브와 방 클리어가 오는지 검사한다. 성공 로그는 `Enemy-9 verification passed`로
  시작한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Enemy-8, Enemy-7, Spawn-2, Difficulty-1, Encounter-4, 요정왕국 원화의
  `Verify`)다. 2026-10-14 단독 배치가 종료 코드 0으로 통과했다(512개 seed의 전투방 11,709개 중 781개에 818마리, 층별
  221/211/349방). 같은 날 회귀 묶음과 개발 패널 검증(`Week20DevPanelVerification.Verify`)도
  종료 코드 0으로 통과했다. 같은 날 사용자가 Play로 확인했고, 분열체가 빨라 속도를 3.25로 낮춘 뒤 단독 배치를 다시 통과했다.
  수동 확인: (1) Game Scene Play → `F1` 패널 `— Room —`의 `Spawn nururing (splits on death)`로 플레이어 오른쪽 2칸에
  부른다. 노란 푸딩 누루링이 다가와 런지하고, 죽이면 그 자리 좌우에 더 작은 누루링 2마리가 생겨 잠깐(0.3초) 멈췄다가 더
  빠르게 쫓아오며, 닿으면 하트 1칸을 잃는다. 작은 누루링을 죽여도 더 갈라지지 않는다. 패널의 `Nururing bodies N, splits M`
  표시로 수를 본다. 폭탄으로 죽여도 갈라지는지 본다. (2) `— Seed —`의 `Find nururing F3` → `Restart Run with this seed` 뒤
  3층의 이 적이 나오는 방에 들어가, 본체만 잡은 상태에서는 문이 잠겨 있고 분열체까지 다 잡아야 다음 웨이브·방 클리어가 되는지 본다.

- Passive-1 넉백 교체·칸나의 대포·비비의 콧물: 메뉴 `Trickal Fan Game > Week 23 > Setup Passive-1 Cannon and Snot`이
  `Assets/Items/`에 `artifact-kanna-cannon`(Rare, 최대 2스택, 효과 43 `ProjectileSizePercent` `magnitude` 0.5)과
  `artifact-bibi-snot`(Rare, 최대 2스택, 효과 44 `BasicAttackPoison` `magnitude` 0.15·`secondaryMagnitude` 0.15·
  `durationSeconds` 4·`intervalSeconds` 1·`integerAmount` 3)을 만들고, Game Scene `selectionRewardPool`에 ID 순서로
  추가하며, 적 Prefab 15종의 `KnockbackReceiver.knockbackWeight`를 맞춘다. GUID를 보존하며 멱등이다(이미 맞는 Prefab과
  풀은 다시 저장하지 않는다).
  넉백 무게(밀림 = 공식 ÷ 무게): 쥬비 0.5, 부스러기 0.8, 빠른 원거리형 0.8, 크레용 마법사 0.9, 산사모 0.9,
  원거리형·고혈당 요정·크레용 궁수·추적형 1, 크레용 도끼병 1.3, 돌진형 1.5, 크레용 방패병 2, 보스 3종 4. 표는
  `Week23Passive1Setup.KnockbackWeights`이며, 적 Prefab을 새로 만들면 여기에 넣어야 검증이 통과한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Passive-1 Cannon and Snot`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week23Passive1Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 GUID, 효과 타입 43·44와 피해 원천 `PlayerStatusEffect` 추가, 에셋·설명·풀 소속,
  넉백 공식(기본 0.2, 탄속 비율 0.5~2.0, 무게, 보스 25%)과 모든 적 Prefab의 무게 표 일치, 밀림이 경직·행동 억제를
  만들지 않고 새 밀림으로 교체되며 죽은 적·명시적 넉백 중·돌진·도약·보스 패턴 중에는 거부되는지, 물리 시뮬레이션에서
  약 0.2 이동과 탄이 적을 밀지 않는지, Kinematic 몸이 벽으로 밀리지 않는지, 분열탄의 넉백 상속, 대포의 시각·충돌 반경
  동일 배율과 상한 0.45·피해 불변, 콧물의 확률 합산, 중독 스택·갱신·틱 일정·만료, 틱의 `Periodic` 성질과 처치 1회 귀속,
  피해 0·처치·중독 없는 탄의 미부여를 검사한다. 2026-10-06 배치 통과(종료 코드 0)를 확인했다.
  회귀는 `VerifyWithRegressionsBatch`(투사체 회귀 5종 `PhaseGProjectileEffectsVerification`·`Week7RangedEnemyVerification`·
  `Week7DamageContextVerification`·`Week15Enemy4Verification`·`Week19Spawn2Verification`과 `PhaseGArtifactContractVerification`·
  Range-0·Enemy-6·Reward-3)이며 같은 날 통과했다. 원점 주변에 물체를 두는 예전 검증은 빈 Scene에서 먼저 실행한다.
  `Week13Hud3BVerification.Verify`는 이 조각과 무관한 `HUD-2 graphics must not intercept combat input`에서 실패해
  회귀 묶음에 넣지 않았다(HEAD에서의 재현 여부는 확인하지 않음).
  수동 확인: Game Scene Play → 전투방에서 적을 쏘면 탄에 맞을 때마다 살짝 밀리고(쥬비·부스러기는 더, 방패병·보스는 덜),
  원거리형의 조준·돌진형의 준비 동작이 끊기지 않으며, 돌진 중인 적은 밀리지 않는지 본다. `F1` 패널 `— Artifact —`의
  `Show artifact drops`를 켜고 `Drop 칸나의 대포`·`Drop 비비의 콧물`로 떨어뜨려 줍는다(보물방·보스 선택 보상에도 나온다).
  `칸나의 대포`를 얻으면 탄이 1.5배(두 번째는 2배)로 커지고 1칸 통로를 지나가며 피해는 그대로인지, `비비의 콧물`을
  얻으면 가끔 맞은 적이 초록빛으로 변하고 1초마다 체력이 줄다가 4초 뒤 풀리는지, 중독으로 죽은 적도 처치 회복과
  방 클리어에 세어지는지 본다.

- Hitbox-0 지형 충돌과 피격 판정 분리: 메뉴 `Trickal Fan Game > Week 23 > Setup Hitbox-0 Player Feet Collider`가
  `PlayerFeet` 레이어를 빈 사용자 레이어에 만들고, 2D 충돌 표에서 `PlayerFeet`은 `Environment`·`Pit`과만 충돌하게,
  `Player`는 그 둘과 충돌하지 않게 바꾼 뒤, 플레이어가 있는 4개 Scene의 플레이어에 자식 `Feet`(반지름 0.3, 위치 y −0.2)를
  넣는다. 다시 실행해도 자식이 늘지 않고 값이 같으면 Scene을 저장하지 않는다. 구덩이 구성(`Week22Terrain0Setup`)의 충돌
  대상도 `PlayerFeet`으로 바꿨으므로 이 Setup보다 먼저 실행하면 레이어가 없다는 오류로 멈춘다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Verify Hitbox-0 Player Feet Collider`, 배치는 Unity `-batchmode -nographics
  -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week23Hitbox0Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. Setup 2회 레이어 보존, 충돌 표(발밑은 지형만, 몸통은 지형 제외·Default·Enemy·Pickup 유지),
  4개 Scene의 몸통 원 1개와 발밑 자식 1개, 물리 시뮬레이션에서 벽·구덩이에 위·아래·옆으로 걸어가 발밑 위치에서 멈추는지,
  0.8 틈은 지나고 0.4 틈은 막히는지, 적의 몸은 몸통 원에서 멈추는지, 몸통만 닿은 문 트리거는 진입으로 세지 않는지를
  검사한다. 회귀는 `VerifyWithRegressionsBatch`(Move-1·Door-1·Terrain-0·Chest-0·Chest-2·Flight-0·Obstacle-0·1·5·6·7·
  Enemy-6·Passive-1·`FairyVillageArtworkVerification`·Corner-0·`Week7HighGradeSkillVerification`의 `Verify`)다.
  2026-10-06 두 배치가 종료 코드 0으로 통과했다. `Player` 레이어에 임시 플레이어를 만들던 검증기는 발밑을 붙이거나
  `PlayerFeet` 레이어의 몸을 쓰도록 고쳤다.
  수동 확인: `FrontendScene`에서 Play → 방의 위쪽 벽에 붙으면 몸이 벽에 조금 겹치고 아래쪽 벽은 전과 같은지, 장애물
  사이 1칸 통로를 걸리지 않고 지나는지, 구덩이 가장자리에서 발이 멈추는지, 문은 발이 통로에 들어서야 넘어가고 잠긴 문은
  닿으면 열쇠를 쓰는지, 적의 접촉 피해와 적 투사체가 전과 같은 거리에서 맞는지, 하트·자원 픽업이 몸에 닿으면 주워지는지,
  상자가 밀리고 열리는지, 고등급 돌진이 장애물을 부수는지 본다. `F1` 패널 `Golden exclusive`의 `Drop 시스트의 가짜 날개`로
  떨어뜨려 주운 뒤 낮은 장애물·구덩이 위를 지나고 나무·벽에는 막히는지도 본다.

- Hitbox-1 플레이어 크기 배율: Setup은 없다. `PlayerMovement`가 시작할 때 `PlayerBodySize`를 붙인다. 자동 검증 메뉴는
  `Trickal Fan Game > Week 23 > Verify Hitbox-1 Player Size`, 배치는 Unity `-batchmode -nographics -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week23Hitbox1Verification.VerifyWithRegressionsBatch -logFile <로그 경로>`다.
  배율 0.5·1.5·2·3에서 루트 스케일, 피격 반지름(2배 상한), 발밑 반지름 0.3과 선 자리 유지, 루트가 올라간 높이, 도착 위치
  보정, 최소 배율 0.5, 배율 1 복원을 검사하고, 물리 시뮬레이션으로 배율 1·3에서 벽은 발밑에서 멈추고 0.8 틈은 지나는지,
  배율 1.5·3에서 적의 몸이 커진 몸통 반지름에서 멈추는지를 본다. 회귀는 Hitbox-0 회귀 전체와 `Week20Special2Verification`·
  `Week20Special3Verification`·`Week20DevPanelVerification`의 `Verify`다. 2026-10-06 배치가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → `F1` 패널 `— Player —`의 `x2`·`x3`를 눌러 몸이 발에서 위로 커지고 표시의 `hurtbox r`이
  1에서 멈추는지, 커진 채로 1칸 통로와 문을 지나고 다음 방에서 벽에 끼지 않고 서는지, 적과 적 투사체가 커진 몸에 맞는지,
  폭탄이 발밑에 놓이는지, `x1`로 원래대로 돌아오는지, `x0.5`도 같은 자리에 서 있는지 본다.

- Hitbox-2 일반 적 발 콜라이더와 1칸 통로 통과: 메뉴 `Trickal Fan Game > Week 27 > Setup Hitbox-2 Enemy Feet Collider`가
  `EnemyFeet` 레이어를 빈 사용자 레이어에 만들고 2D 충돌 표에서 `Environment`·`Pit`과만 충돌하게 한 뒤, 루트에 `TestEnemy`가
  있는 Prefab 중 일반 적(`EnemyBehaviorContext`가 있고 `BossController`·`EnemyFlight`가 없으며 몸 반지름이 0.35보다 큰 적. 나는 적인 쥬비·대왕쥬비는
  몸 하나로 지형에 닿는다, 2026-10-30)에 자식
  `Feet`(월드 반지름 0.35, 아래 끝이 몸 아래 끝과 같음)를 넣고 몸 원의 `excludeLayers`에 `Environment`·`Pit`을 넣는다.
  `Enemy` 레이어의 충돌 표는 바꾸지 않으므로 보스는 몸 하나로 지형에 닿는다. 기반 Prefab을 변형보다 먼저 처리하고, 일반
  적에서 상속받은 발이 있는 보스 변형(`TestBoss`)은 발을 끄고 몸의 지형 충돌을 되돌린다. 다시 실행해도 바뀌는 Prefab이 없다.
  구덩이 구성(`Week22Terrain0Setup`)의 충돌 대상에 `EnemyFeet`을 넣었으므로 Terrain-0 Setup보다 먼저 실행한다.
  길찾기(`EnemyObstacleNavigator`)는 발 원의 중심·반지름으로 계획하고(`ResolveFootprint`), 격자 셀 중심을 월드 0.5
  격자에 고정해 1칸 통로의 가운데 셀이 적 위치와 관계없이 열린다. 돌진·근접 돌진의 경로 검사도 발 원을 쓴다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 27 > Setup and Verify Hitbox-2 Enemy Feet Collider`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week27Hitbox2Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. 충돌 표, 적 Prefab별 발 유무(새 적 Prefab은 목록에 넣어야 통과), 발 크기·위치와 몸 반지름 0.5
  유지, 모든 방의 장애물·구덩이 중심이 0.5 격자 위인지, 물리 시뮬레이션에서 벽·구덩이에 발이 멈추는지와 발 없는 몸은
  지금처럼 멈추는지, 장애물 사이·장애물과 벽 사이 1칸 통로를 여러 시작 위치에서 계획하고 불효자손·산사모·원거리 적
  Prefab이 실제로 지나가는지를 검사한다. 회귀는 `VerifyWithRegressionsBatch`(Obstacle-0 적 회귀 묶음과 Obstacle-1·2,
  Terrain-0, Flight-0, Melee-Lunge, Enemy-6·8, Hitbox-0의 `Verify`)다. Obstacle-0의 갇힌 적 검사는 격자가 고정되어 반 칸
  다가간 뒤 멈추는 것으로 바꿨다. 2026-10-20 두 배치가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → 장애물과 벽 사이, 장애물 사이 1칸 통로를 불효자손·산사모·원거리 적이 지나와 쫓아오는지,
  위쪽 벽에 몸이 0.3쯤 겹치는 모습이 괜찮은지 본다. 사용자 Play 확인 완료(2026-10-20).

- Shot-0 장애물에 붙어 쏜 탄: Setup은 없다. `Projectile.PushOutOfWallsBeside`는 사격 원점에서 탄 앞쪽으로 그은 선이 지나는
  벽·장애물을 앞을 막는 것으로 보고 밀어내지 않는다. 검사는 `Week23Hitbox0Verification`의 `ValidateShotIntoHuggedObstacle`
  (장애물 가운데·0.25·−0.4 어긋난 위치에 붙어 위로 쏜 탄이 제자리에 남아 장애물에 맞는지)로, Hitbox-0 배치와 같은 방법으로
  실행한다. 2026-10-20 Hitbox-2 회귀 묶음 안의 Hitbox-0 `Verify`로 통과했다.
  수동 확인: Game Scene Play → 장애물 정면·모서리에 붙어 위·아래·좌·우로 쏘면 탄이 장애물에 맞는지, 위쪽 벽에 붙어 좌우로
  쏘면 탄이 사라지지 않고 날아가는지 본다. 사용자 Play 확인 완료(2026-10-20).

- Grid-1 Room Profile 이동 영역 = 걸을 수 있는 바닥: 메뉴 `Trickal Fan Game > Week 27 > Setup Grid-1 Room Profile Walkable
  Bounds`가 8개 Room Profile의 `movementBounds`·`encounterBounds`를 `FairyVillageArtworkSetup.WalkableFloor`(그린 바닥 안의
  가장 큰 정수 직사각형, 배치 텍스트 격자와 같음)로 맞추고, 템플릿이 쓰는 방 Prefab의 전투 트리거 크기와 Obstacle-4 방의 장애물
  위치를 `Week20Obstacle4Setup`의 명세(basic-diamond-cover 바깥 두 개는 위·아래 벽에 붙음)와 맞춘다. 다시 실행해도 바뀌는
  에셋이 없다. 배치 검증(`RoomObstacleLayout.TryValidate`)은 벽·장애물·구덩이 사이 0 초과 1칸 미만 틈(대각선 포함)을
  실패시키며, 각 물체가 차지한 0.5 격자 칸 기준으로 잰다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 27 > Setup and Verify Grid-1 Room Profile Walkable Bounds`, 배치는 Unity `-batchmode
  -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week27Grid1Verification.SetupAndVerifyBatch
  -logFile <로그 경로>`다. 프로필 영역과 정수 바닥, 배치 텍스트 격자와 프로필 일치, 모든 템플릿의 계약·배치 검증(실패를 한
  번에 모두 기록), 틈 규칙 표본(벽에 붙음·1칸 통로 통과, 반 칸 틈·대각선 틈·구덩이와의 반 칸 틈 실패)을 검사한다. 회귀는
  `VerifyWithRegressionsBatch`(Room-0·1·3·5·6·7, Boss-0~3, Obstacle-2, Trap-1의 `Verify`와
  `RoomLayoutImporterVerification.VerifyWithRegressionsBatch`)다. 2026-10-20 두 배치와
  `RoomLayoutImporterVerification.ImportAndVerifyBatch`가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → 방에 들어서자마자 전투가 시작되는지, 부스러기 보스 패턴이 벽 안쪽에서만 나오는지,
  basic-diamond-cover에서 벽에 붙은 장애물이 어색하지 않은지 본다. 사용자 Play 확인 완료(2026-10-20).

- UX-0 인게임 설정과 사망 종료 연출: 메뉴 `Trickal Fan Game > Week 25 > Setup UX-0 In-game Settings and Game Over`가
  Game Scene 일시정지 메뉴 버튼을 `게임으로 돌아가기 · 설정 · 처음부터 다시하기 · 홈으로 나가기` 순서로 배치하고, Frontend
  Scene의 설정 패널을 그대로 복사해 일시정지 오버레이 위 `In-Game Settings` 층에 둔다(같은 `FrontendSettingsView`·같은
  `LocalSettings`). 다시 실행하면 복사본을 지우고 새로 복사하므로 Frontend 설정 패널을 바꾼 뒤에도 재실행으로 맞출 수 있다.
  같은 Setup이 `Game Over Canvas`(정렬 60, HUD 위)와 `GameOverSequence`를 만들고 `RunSession`에 연결한다. 사망하면
  쓰러짐(0.6초) → 3.6초 대기(`holdAfterFall`) → 플레이어 중심 원형 페이드
  아웃(`irisDuration` 1.2초) → 검은 화면 0.6초 → `GAME OVER` → `결과 보기` 입력 → 결과 화면 순서로 진행하며, 시간만으로는 결과 화면으로
  넘어가지 않는다. 사망 순간 결과 요청을 로컬 대기열에 넣어 연출 중 종료해도 같은 `clientRunId`로 한 번만 저장된다. 연출 중
  보스는 멈추고 일시정지는 열리지 않는다. 쓰러짐에는 에르핀 사망 원화를 사용한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 25 > Verify UX-0 In-game Settings and Game Over`, 배치는 Unity `-batchmode -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Ux0Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 중복 없음·Scene GUID 보존, Frontend와 같은 설정 컨트롤 목록·글꼴, 버튼 순서·겹침·내비게이션, 설정을 연 동안
  일시정지 유지와 Run 행동 차단, 닫기·재개 복귀, GAME OVER 캔버스 순서·전체 화면·숨김 시작, 쓰러짐 뒤 3.6초 대기와
  원형 페이드가 완전히 닫힌 뒤 0.6초 대기, 확인 입력 표시, 600초가 지나도 자동 전환 없음, 확인 1회만 결과 전환을 검사한다. 회귀는
  `VerifyWithRegressionsBatch`(HUD-7C·7D, Flow-5의 `Verify`)이고, 실제 사망→GAME OVER 확인→결과 화면 저장 1회는
  `Week13Flow5PlayVerification.RunBatch`가 확인한다. 2026-10-21 `SetupAndVerifyBatch`·`VerifyWithRegressionsBatch`와 Flow-5
  Play 배치가 종료 코드 0으로 통과했다.
  수동 확인: Game Scene Play → `Esc` → `설정`에서 음량·해상도·전체 화면·상세 스탯을 바꾸고 `뒤로`·`Esc`로 일시정지 메뉴에
  돌아오는지, 해상도를 바꾼 뒤에도 키보드 포커스가 설정 패널 안에 남는지, 개발 패널(`F1`) `— Room —`의 `Die (GAME OVER sequence)`나 적에게 사망한 뒤 쓰러짐→
  3.6초 대기→원형 페이드→0.6초 암전→`GAME OVER`→`결과 보기`(Enter·클릭)→결과 화면이 이어지는지 1920×1080·1280×720에서 본다.
  게임오버 화면에는 에르핀 사망 원화와 보라빛 배경이 나타난다. 타이틀의 각 글자가 왼쪽부터
  차례로 올라갔다 내려오고, 확인 입력을 기다리는 동안 2.2초 주기로 반복한다. 기존 Game Scene을 바로 Play해 확인할 수 있다.
  단독 `Week25Ux0Verification.Verify`는 원화 연결, 타이틀과 배경의 동시 페이드, 글자별 시차와 TMP 메시 재생성 후 위치를 검사한다.

- UX-1 HUD 재배치·미니맵·획득 전 설명: 메뉴 `Trickal Fan Game > Week 27 > Setup UX-1 Right HUD, Minimap and Pickup
  Description`이 HUD-1·HUD-2 Setup을 먼저 다시 돌린 뒤 좌상단(교주의 권능 → 체력·SP → 그 아래 골드·열쇠·폭탄), 상세 스탯
  위치, 우측 열(미니맵 → 아티팩트), 미니맵 마스크·`Content`, 근접 설명 패널(`Pickup Description`)을 구성한다. 위치 상수는
  `Week27Ux1Setup` 한 곳에 있고 HUD-1·HUD-2·HUD-3A·HUD-4A·Setting-1C·Power-1 Setup도 이 값을 쓴다. 스킬 아이콘 타일
  마스크는 `Assets/Art/UI/HudRoundedSquare.png`(`Week13FrontendUiAssets.LoadOrCreateRoundedSquareSprite`)다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 27 > Verify UX-1 Right HUD, Minimap and Pickup Description`, 배치는
  `-executeMethod TrickalFanGame.Editor.Week27Ux1Verification.SetupAndVerifyBatch`다. HUD 패널이 1920×1080·1280×720에서
  화면 안에 있고 서로 겹치지 않는지, 자원 두 자리 표시와 99 상한, 미니맵 실제 간격·현재 방 중앙·방 이동 시 미끄러짐,
  가장 가까운 후보만 설명·획득/이탈/일시정지 시 숨김을 검사한다. 회귀는 `VerifyWithRegressionsBatch`(HUD-1·2·3A·4A·4B,
  Setting-1C, Slot-0, Power-1, Spell-6)이고 HUD-2 검증은 스킬 덮개가 채움 비율만큼만 그려지는지 메시 면적으로 확인한다.
  2026-10-21 회귀 묶음이 종료 코드 0으로 통과했고 사용자 Play 확인을 마쳤다.
  수동 확인: Game Scene Play → `F1` → `— Resources —`의 `+10 Gold/Key/Bomb`, `— Artifact —`·`— Spell slot —`·
  `— Power (R) —`의 `Drop`으로 떨군 아이템에 다가가 설명 표시·전환·숨김, SP 유무에 따른 저학년 덮개, `Q` 뒤 고학년 쿨타임
  덮개 회전, 방 이동 시 미니맵 이동을 본다.

- Elif-2 영구 엘리프(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Elif-2 Permanent Elif`가
  `Assets/Prefabs/PermanentElifPickup.prefab`(Resource-1 사양), 아이시아의 지갑의 엘리프 추첨 효과(Artifact-3 Setup),
  자원 HUD의 엘리프 칸(UX-1 Setup)을 구성한다. 바닥 엘리프는 상자·장애물·방 클리어가 만든 골드 픽업을 7% 확률로 바꿔
  만든다(`PermanentElif`, [27번 §12](./27-permanent-elif-contract.md)). 자동 검증 메뉴는 `Trickal Fan Game > Week 27 >
  Verify Elif-2 Permanent Elif`, 배치는 `-executeMethod TrickalFanGame.Editor.Week27Elif2Verification.SetupAndVerifyBatch`
  (Setup 후 Elif-2·UserArtwork·UX-1 검증), 회귀는 `VerifyWithRegressionsBatch`(Artifact-3, Resource-1/3, Obstacle-1, Gold-0,
  Chest-0/1/2, Jjangsem-1, Obstacle-5, DevPanel). 2026-10-22 회귀 묶음이 종료 코드 0으로 통과했고 사용자 Play 확인을 마쳤다.
  수동 확인: Game Scene Play → `F1` → `— Elif —`의 `Next gold drop → Elif`를 켜고 `Chest with 4 gold (elif path)`(개발 상자를
  열고 골드 4개를 상자 내용물 경로로 떨굼, 첫 개가 엘리프), `Drop Elif pickup`·`+5 Elif (dev)`로 바닥
  엘리프와 HUD 엘리프 칸을 보고, `— Chest —`의 `Drop 아이시아의 지갑`으로 지갑 추첨(`Aisia wallet rolled N elif`)을 본다.
  개발 패널로 얻은 엘리프는 `dev`로만 세고 Run 저장 요청의 `gained`에 넣지 않는다.

- Elif-3 상점 엘리프(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Elif-3 Shop Upgrades`가 Game Scene 상점 화면에
  엘리프 잔액 줄, `투자 [Q]` 버튼, 업그레이드 2종 목록(`Invest Panel`)을 만들고 `ShopView`에 연결한다. 엘리프 가격 칸·할인·
  상품 칸 추가·잔액 동기화 규칙은 런타임 코드(`ShopUpgrades`, `ShopStockBuilder`, `ShopRoom`, `RunProgress`, `RunSession`)에
  있다([27번 §13](./27-permanent-elif-contract.md)). 자동 검증 메뉴는 `Trickal Fan Game > Week 27 > Verify Elif-3 Shop
  Upgrades`, 배치는 `-executeMethod TrickalFanGame.Editor.Week27Elif3Verification.SetupAndVerifyBatch`, 회귀는
  `VerifyWithRegressionsBatch`(Special-4, Shop-0/1, Spell-4/6, Power-2, Gold-0, Flow-5, Elif-2, DevPanel). 2026-10-22 회귀
  묶음이 종료 코드 0으로 통과했고 사용자 Play 확인을 마쳤다. 서버 없이도 엘리프를 쓸 수 있다(마지막 확인 잔액 또는 0에서
  시작). 수동 확인: Game Scene Play → `F1` → `— Elif —`에서 `+5 Elif (dev)`. `— Shop —`의 `Go to shop door`로 상점에 들어가 `Shop here: first item → elif price`로
  엘리프 가격 칸을 만들고 시스트 화면에서 `N 엘리프` 가격·구매, `Q`(또는 `투자 [Q]`)로 투자 목록을 열어 상품 칸 추가·상점
  할인을 사고 `Q`/`Esc`로 돌아와 아랫줄 새 칸과 할인 가격을 본다. `Set upgrade level`의 `Lv0~N`은 이번 Run에만 적용된다.
  상점 할인(8단계 확률형 세일)은 상점 안에서 `— Elif —`의 `Shop sale:` 줄로 지금 상점의 세일 여부·세일 상품·단계 규칙을 보고, 세일
  상품 칸 가격 캡슐이 `골드 아이콘 → 빨간 대각선으로 지운 원래 가격 → 화살표 → 할인 가격` 순서로 보이는지 확인한다(칸 요소는 메뉴
  `Trickal Fan Game > UI > Apply Clover Shop UI`가 만든다).

- Curve-0 체급 곡선(Unity): Setup 없이 런타임 수치만 바꾼다. 일반 적 체력 배율은 모든 층 ×1.0, 보스(`BossController`)만
  ×1.0/×1.5/×2.0(`FloorDifficultyScaler`), 적 피해표는 1·2층 기본값과 3층 한 단계(`HealthUnits`,
  [26번 §3.4](../plans/done/26-seventh-month-plan.md)). 자동 검증 메뉴는 `Trickal Fan Game > Week 27 > Verify Curve-0 Difficulty
  Curve`, 배치는 `-executeMethod TrickalFanGame.Editor.Week27Curve0Verification.Verify`, 회귀는
  `VerifyWithRegressionsBatch`(HP-1 회귀 묶음, Enemy-6, Enemy-9, Tune-1. 실패가 있어도 끝까지 돌고 한 번에 보고). 2026-10-24
  회귀 묶음에서 `Week7RoomGraph`·`Week16Reward2` 2개만 기존 실패로 남았고, 같은 날 사용자 Play 확인을 마쳤다. 수동 확인: Game Scene Play → `F1` 개발 패널로 3층까지
  이동해 일반 적이 1층과 같은 횟수에 죽고 보스만 단단해지는지, 3층 피격 피해가 표와 맞는지 본다.

- Curve-1 층별 적 구성(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Curve-1 Floor Enemy Pool`이 `crossfire`·`elite-pair`
  Encounter 10개를 2~3층으로, `QuickRangedFairy`(산사모-순수)를 4발 확률 0·예측 상한 0으로, Encounter 콘텐츠 버전을 16으로
  멱등 구성한다. 등장 층과 층별 가중치는 런타임 `EncounterEnemyFloorPool`([28번 §9](../plans/done/28-difficulty-enemies-drops-plan.md)).
  배치는 `-executeMethod TrickalFanGame.Editor.Week27Curve1Verification.SetupAndVerifyBatch`(Setup 2회 GUID 보존 포함),
  단독 검증 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Enemy-7·8·9, Spawn-1·2, Difficulty-1, Encounter-4, Tune-1,
  Floor-1, 산사모-순수 모션, Curve-0. 실패가 있어도 끝까지 돌고 한 번에 보고). 검사: 역할별 등장 층·반 단위 가중치,
  카탈로그 층 범위와 층별 위협 범위, 1층 elite-pair 거부, 512 seed에서 등장 전 층 배치 없음과 등장 층부터 모든 층 노출,
  재생성 결정성, 산사모-순수 3발·현재 위치 조준. 2026-10-25 모두 통과했고 같은 날 사용자 Play 확인을 마쳤다. 수동 확인: Game Scene Play → `F1` 개발 패널로
  층을 옮기며 1층에 산사모-순수·돌진·저혈당-활발·누루링이 없고, 2층에 앞의 셋이, 3층에 누루링이 나오는지, 산사모-순수가
  항상 3발을 현재 위치로 쏘는지 본다.

- Enemy-10 자폭형(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Enemy-10 Self Destruct`가 `SelfDestructFairy` Prefab(추적형
  복사본, 임시 그림 `crumb-minion-chocolate`), 위협 점수 3, roster의 `SelfDestruct` 역할, pressure·swarm Encounter 10개의 근접
  후보(가중치 15)와 Encounter 콘텐츠 버전 17을 멱등 구성한다. 사양은 [28번 §8.1](../plans/done/28-difficulty-enemies-drops-plan.md).
  배치는 `-executeMethod TrickalFanGame.Editor.Week27Enemy10Verification.SetupAndVerifyBatch`(Setup 2회 GUID·그림 보존 포함),
  단독 검증 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Curve-1, Enemy-7·8·9, 쫄따구 폭발, Spawn-1·2, Difficulty-1, Encounter-4,
  Floor-1, 요정왕국 그림, 개발 패널. 실패가 있어도 끝까지 돌고 한 번에 보고). 검사: Prefab 수치와 근접·접촉 피해 없음, 쫄따구
  폭발 값 유지, 카탈로그 가중치·위협 범위, 512 seed에서 2~3층·pressure/swarm·근접 압박 지점에만 배치와 재생성 결정성, 런타임
  Prefab 연결, 감지 전·3칸 밖·생성 지연 중 미발동, 1.2 안 1초 예고와 이동 정지, 예고 끝 즉시 폭발(플레이어 층별 중 등급,
  반경 안 적 30 환경 피해, 장애물 파괴, 밖은 무사), 예고 중 사망은 남은 시간 뒤·예고 전 사망은 1초 뒤 폭발, 연쇄 자폭, 방 클리어.
  2026-10-27 모두 통과했고 2026-10-28 사용자 Play 확인을 마쳤다. 수동 확인: Game Scene Play → `F1` 개발 패널 `— Room —`의
  `Spawn self-destruct (blows up near you)`로 플레이어 오른쪽 3칸에 소환한다. (1) 다가와 1.2 안에서 멈추고 붉은 원과 붉어지는
  몸으로 1초 예고한 뒤 터지는지, 원 안이면 하트가 1.5칸(3층 2칸) 줄고 밖이면 안 주는지 본다. (2) 예고 중 기본공격으로 밀거나
  잡으면 밀린·죽은 자리에서 남은 시간 뒤 터지는지, 멀리서 먼저 잡아도 1초 뒤 터지는지 본다. (3) 옆에 다른 적·장애물을 두고
  터뜨려 적이 피해를 받고 장애물이 부서지는지 본다. 같은 섹션의 `Self-destruct alive N, warning M` 표시로 살아 있는 수와 예고
  중인 수를 확인한다. 실제 방에서 보려면 `— Seed —`의 `Find self-destruct F2`로 2층에 자폭형 방이 있는 seed를 찾아
  `Restart Run with this seed` 뒤 2층으로 간다.
- 개발 패널 적 seed 찾기(2026-10-28): `— Seed —`의 `Find lively fairy`·`Find nururing`·`Find self-destruct`는 그 적의 등장 층
  (`EncounterEnemyFloorPool`)을 찾고 버튼 이름에 층을 붙인다(F2·F3·F2). Curve-1 뒤 1층만 찾던 앞의 두 버튼이 seed를 찾지 못하던
  문제를 고쳤다. 상태 줄은 `Seed N has a floor-K ...`다.

- Enemy-11 대왕쥬비(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Enemy-11 Jyubi King`이 `JyubiKing` Prefab(쥬비 복사본,
  루트 배율 1, `JyubiKingController`), 위협 점수 6, roster의 `JyubiKing` 역할, 프로필별 `jyubi-nest` Encounter 5개(3층 전용)와
  Encounter 콘텐츠 버전 18을 멱등 구성한다. 사양은 [28번 §8.2](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는
  `-executeMethod TrickalFanGame.Editor.Week27Enemy11Verification.SetupAndVerifyBatch`(Setup 2회 GUID·그림 보존 포함), 단독 검증
  `Verify`, 회귀 `VerifyWithRegressionsBatch`(Enemy-10, Curve-1, Enemy-6·7·8·9, Passive-1, Spawn-1·2, Difficulty-1, Encounter-4,
  Floor-1, 요정왕국 그림, 개발 패널. 실패가 있어도 끝까지 돌고 한 번에 보고). 검사: Prefab 수치와 쥬비 Prefab 유지, 카탈로그
  구성·위협 14~17·nest 외 배치 금지, 512 seed에서 3층 nest에만·후방 지점 배치와 재생성 결정성, 런타임 Prefab 연결, 거리 유지
  (3칸 안 후퇴·5칸 밖 접근)·속도 상한·방향이 계속 바뀌는 비행, 감지 전·생성 지연 중 정지, 방 안에서 1.5초 뒤 0.6초 예고와
  좌우 0.7칸 쥬비 2마리, 3초 주기, 8마리 상한에서 건너뜀과 1마리 보충, 대왕쥬비 사망 뒤 쥬비 유지와 방 클리어. 2026-10-28 모두
  통과했고 2026-10-28 사용자 Play 확인을 마쳤다. 수동 확인: Game Scene Play → `F1` 개발 패널 `— Room —`의 `Spawn Jyubi king (summons Jyubi)`로 플레이어 위 4칸에
  소환한다. (1) 큰 쥬비가 한자리에 떠 있지 않고 이리저리 꺾이며 날아다니는지, 플레이어가 다가가면 물러나고 멀어지면 따라오는지
  본다. (2) 3초마다 금색으로 깜빡인 뒤 쥬비 3마리(2026-11-22부터, `Make nearest enemy elite`로 엘리트로 바꾸면 4마리)가
  나오는지, 같은 섹션의 `Jyubi kings N, their Jyubi M, summoning K`
  표시에서 쥬비 수가 8에서 멈추는지 본다. (3) 대왕쥬비를 먼저 잡아도 쥬비가 남아 방이 끝나지 않고, 쥬비까지 잡아야 끝나는지
  본다. 실제 방에서 보려면 `— Seed —`의 `Find Jyubi king F3`로 3층에 nest가 있는 seed를 찾아 `Restart Run with this seed` 뒤
  3층으로 간다.

- Enemy-12 곡사형(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Enemy-12 Lobbing Enemy`가 `LobbingFairy` Prefab(`RangedEnemy`
  언팩 복사본, `LobbingEnemyController`, 사용자 원화 저혈당 요정-광기 `low-blood-sugar-fairy-madness` 정지 그림과 그 표시 Prefab, 투척 모션 `LobbingFairyMotion`과
  쇠지렛대 투사체), 위협 점수 4, roster의 `Lobber` 역할, crossfire 후방 후보(가중치
  20)와 Encounter 콘텐츠 버전 19를 멱등 구성한다. 사양은 [28번 §8.3](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는
  `-executeMethod TrickalFanGame.Editor.Week27Enemy12Verification.SetupAndVerifyBatch`(Setup 2회 GUID·그림 보존 포함), 단독 검증
  `Verify`, 회귀 `VerifyWithRegressionsBatch`(Enemy-11·10, Curve-1, Enemy-7·8·9, Passive-1, Spawn-1·2, Difficulty-1, Encounter-4,
  Floor-1, 요정왕국 그림, 개발 패널. 실패가 있어도 끝까지 돌고 한 번에 보고). 검사: Prefab 수치와 `RangedEnemy` 유지, crossfire에만
  후보·위협 15~19 유지, 512 seed에서 3층 crossfire 후방 지점에만 배치와 재생성 결정성, 런타임 Prefab 연결, 감지 전·생성 지연 중
  정지, 0.4초 준비(몸 색 변화 없음) 뒤 그 순간 플레이어 발밑(그림자 자리)으로 던짐, 공중 충돌체 없음, 1.5×0.75 붉은 타원 예고와
  포물선 높이, 착지 때 층별 중 등급 피해, 장애물 너머로 던지고 장애물은 그대로, 타원 밖(아래 0.5) 플레이어·다른 적 무피해, 던진 뒤 사망해도 착지, 3.5칸 안 후퇴·7칸 밖 접근, 넉백의
  준비 취소, 방 이동 때 공중 투사체와 예고 원 제거, 방 클리어. 2026-10-30 모두 통과했고 2026-10-30 사용자 Play 확인을 마쳤다. 요정왕국 그림 카탈로그 개수는
  `FairyKingdomArtworkSetup.ExpectedSpriteCount`(46)가 기준이다. 수동 확인: Game Scene Play → `F1` 개발
  패널 `— Room —`의 `Spawn lobber (throws over obstacles)`로 플레이어 위 5칸에 소환한다. (1) 저혈당 요정-광기 그림이 보이고, 준비 때 쇠지렛대를 머리 위로 들었다가 팔을 뻗어 던지며(플레이어 쪽을 봄) 쇠지렛대가 돌면서
  포물선으로 날아오고, 던진 순간 플레이어 그림자 자리에 그림자보다 큰 붉은 타원이 보이며 점점 진해지는지 본다. (2) 장애물 뒤에 숨어도
  넘어와 맞는지, 타원 밖으로 피하면 맞지 않는지 본다. (3) 다가가면 물러나고 멀어지면 따라오는지 본다. 같은 섹션의 `Lobbers alive N, winding up K, in the air M`
  표시로 상태를 본다. 실제 방에서 보려면 `— Seed —`의 `Find lobber F3`로 3층 crossfire에 곡사형이 있는 seed를 찾아
  `Restart Run with this seed` 뒤 3층으로 간다.

- Enemy-13 잠복형(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Enemy-13 Ambush Enemy`가 `AmbushFairy` Prefab(`TestEnemy` 언팩
  복사본, `AmbushEnemyController`, 사용자 원화 불효자손-냉정 `bulhyojason-cold` 정지 그림과 그 표시 Prefab), 위협 점수 4, roster의
  `Ambusher` 역할, pressure 근접 후보(가중치 15)와 Encounter 콘텐츠 버전 20을 멱등 구성한다. 사양은
  [28번 §8.4](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는 `-executeMethod TrickalFanGame.Editor.Week27Enemy13Verification.SetupAndVerifyBatch`
  (Setup 2회 GUID·그림 보존 포함), 단독 검증 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Enemy-12·11·10, Curve-1, Enemy-7·8·9,
  Passive-1, Spawn-1·2, Difficulty-1, Encounter-4, Floor-1, 요정왕국 그림, 개발 패널). 검사: Prefab 수치와 `TestEnemy` 유지, pressure에만
  후보·위협 10~16 유지, 512 seed에서 3층 pressure 근접 지점에만 배치와 재생성 결정성, 런타임 Prefab 연결, 매복 중 무적·몸 충돌체
  꺼짐·발 충돌체 유지·흙갈색, 감지 전·생성 지연 중 정지, 3.2 속도 접근, 플레이어 앞(0.8)에서 멈추지 않고 발밑(그림자 0.3 안)까지
  추적, 발밑이어도 매복 1초 전 대기, 2×1 타원 0.7초 예고 뒤 튀어나와 타원 안 플레이어만 층별 중 등급 피해(타원 밖 플레이어·다른 적
  무피해), 공격 붉은색·지상 원래 색·피격 가능·Kinematic·넉백과 밀기 무시, 하트 1칸 접촉 피해, 2초 뒤 가라앉아 다시 매복(Dynamic),
  오래 매복해도 강제 출현 없음, 매복 중 방 클리어 불가·지상에서 처치하면 클리어. 2026-10-30 모두 통과했고 2026-10-30 사용자 Play
  확인을 마쳤다. 수동 확인: Game Scene Play → `F1`
  개발 패널 `— Room —`의 `Spawn ambusher (bursts from the floor)`로 플레이어 위 4칸에 소환한다. (1) 흙갈색 반투명으로 다가오는 동안
  공격이 통과하고 피해가 없는지, (2) 발밑까지 와서 붉은 타원 예고 뒤 붉게 튀어나와 타원 안에서만 맞는지, 계속 움직이면 따라오기만
  하는지, (3) 지상에 있는 2초 동안 밀어도·때려도 밀리지 않고 닿으면 하트 1칸 피해를 받는지, 맞고 쓰러지는지, 가라앉으면 다시 맞지
  않는지, (4) 스킬 자동 조준이 매복 중인 적을 노리지 않는지 본다. 같은 섹션의
  `Ambushers alive N, buried B, warning W, up U` 표시로 상태를 본다. 실제 방에서 보려면 `— Seed —`의 `Find ambusher F3`로 3층
  pressure에 잠복형이 있는 seed를 찾아 `Restart Run with this seed` 뒤 3층으로 간다.

- Variant-0 엘리트(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Variant-0 Elite Enemies`가 `Assets/Items/Drops/elite-kill-drop-table.asset`
  (엘리트 처치 픽업 1개 확정 표), Game Scene `RoomGraphAssembler`의 엘리트 표 연결과 Encounter 콘텐츠 버전 21을 멱등 구성한다. 런타임
  규칙은 `EnemyVariant`(효과)·`EnemyVariantRules`(층별 확률·제외 역할)·`EliteKillReward`(처치 보상)에 있다. 사양은
  [28번 §8.5](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는 `-executeMethod TrickalFanGame.Editor.Week27Variant0Verification.SetupAndVerifyBatch`
  (Setup 2회 GUID 보존 포함), 단독 검증 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Enemy-10~13, Curve-0·1, Hitbox-2, Enemy-7~9,
  Spawn-1·2, Difficulty-1, Encounter-4, Floor-1, 개발 패널). 검사: 층별 확률 0/0/20/30/40%, 쥬비·보스 제외, 512 seed에서 방당 최대 1마리·
  1·2층 없음·3층 약 20%·재생성 결정성, 저장 점수 불변과 엘리트 추가 위협, 런타임 웨이브의 변형·보상 연결, 모든 일반 Encounter 적의
  체력·크기·넉백 무게·발 크기와 위치·공격 단계 크기 유지·이동 1.2배·피해 한 단계 위, 직선·곡사 탄 1.5배, 보스 거부, 도망친 뒤 다시
  싸워 처치하면 쓰러진 자리에 픽업 1개와 재지급 없음.
  개발 패널(`F1`): `— Seed —`의 `Find elite F3`로 3층에 엘리트 방이 있는 seed를 찾고 `Restart Run with this seed`. `— Room —`의
  `Make nearest enemy elite`는 지금 방에서 플레이어와 가장 가까운 일반 적을 엘리트로 바꾸고(처치 보상도 연결), 아래 줄에 계획된 엘리트
  수·살아 있는 엘리트 수·보상 상태를, `Encounter:` 줄에 `+elite N` 추가 위협을 보인다(Variant-1부터 `+variants N`, 챔피언 포함).

- Variant-1 챔피언(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Variant-1 Champion Enemies`가 Encounter 콘텐츠 버전 22를 멱등
  구성한다(외곽선 셰이더는 `Assets/Resources/CombatEffects/ChampionOutline.shader`에서 런타임에 읽는다). 런타임 규칙은
  `EnemyVariant`(종류·색)·`EnemyVariantRules`(층별 확률·성질 배정)·`EnemyChampionDeath`·`EnemyChampionPuddle`·`EnemyChampionVolley`·
  `EnemyChampionOutline`에 있다. 사양은 [28번 §8.6](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는
  `-executeMethod TrickalFanGame.Editor.Week27Variant1Verification.SetupAndVerifyBatch`(Setup 2회 GUID 보존 포함), 단독 검증 `Verify`,
  회귀 `VerifyWithRegressionsBatch`(Variant-0과 그 회귀 목록). 검사: 층별 확률 0/10/15/20/25%, 성질 목록과 자폭형 자폭 제외, 512 seed에서
  자리별 굴림 일치·엘리트 불변·1층 없음·2층 약 10%·3층 약 15%·성질 고른 분포·재생성 결정성, 저장 점수 불변과 챔피언 +1 위협, 런타임
  웨이브의 변형 연결, 모든 일반 적의 성질 적용·색·스탯 불변·중첩 거부, 보스 거부, 외곽선의 스프라이트·메시 추적과 16개 복사본 위치·
  순서·색, 사망 시 숨김, 장판 무해 구간·발 판정·1초 간격·종료, 탄 예고 뒤 4/8방향·경 등급·보라색, 자폭은 1초 예고 뒤 3x3 자리 폭탄 9개 동시 폭발(`EnemyChampionBlast`, 칸 표시 없음·둥근 범위, Effect-0), 방 이동 정리, 실제
  방에서 챔피언 스폰과 즉시 클리어.
  개발 패널(`F1`): `— Seed —`의 `Find champion F2`로 2층에 챔피언이 있는 seed를 찾고 `Restart Run with this seed`. `— Room —`의
  `Make nearest champion` 줄 `Puddle`·`Shots`·`Blast`는 지금 방에서 플레이어와 가장 가까운 일반 적을 그 성질 챔피언으로 바꾸고, 아래 줄에
  계획된 챔피언 수·살아 있는 챔피언 수·남은 장판 수·쏘기 전 탄 수·터지기 전 자폭 수(`blasts pending`)를 보인다.

- Variant-2 불사 챔피언(Unity): 메뉴 `Trickal Fan Game > Week 27 > Setup Variant-2 Undying Champions`가 Encounter 콘텐츠 버전 23을
  멱등 구성한다. 런타임 규칙은 `EnemyVariant`(`ChampionUndying`·흰색·이동/공격 간격 배율)·`EnemyChampionUndying`(불사 생명·흐름·회색
  반투명)·`Health`의 치명타 유예(`SetLethalDeferral`)와 생명 소모(`DrainHealth`)에 있다. 사양은
  [28번 §8.7](../plans/done/28-difficulty-enemies-drops-plan.md). 배치는
  `-executeMethod TrickalFanGame.Editor.Week27Variant2Verification.SetupAndVerifyBatch`(Setup 2회 GUID 보존 포함), 단독 검증 `Verify`,
  회귀 `VerifyWithRegressionsBatch`(Variant-1과 그 회귀 목록, 18개). 검사: 종류 값 5·성질 4종·모든 역할 허용·흰색·수치, 512 seed 성질
  분포(불사 약 1/4), 모든 일반 적의 불사 진입(85%)·이동 1.3배·공격 간격 1/1.3·최종 사망, 치명타 아닌 피격 무시, 3초 균등 소모·피격 시
  더 빨리·두 번째 치명타 즉시 사망·사망 1회, 몸 색 한 번만 곱하기, 외곽선 유지, 자폭형 자기 폭발 즉시 사망, 누루링 최종 사망 때 분열,
  처치 판정은 최종 사망 때 플레이어 마지막 타격으로(환경으로 쓰러뜨리면 없음), 실제 방에서 불사 동안 클리어 대기.
  개발 패널(`F1`): `— Room —`의 `Make nearest champion` 줄 `Undying`이 가장 가까운 일반 적을 불사 챔피언으로 바꾸고, 아래 줄
  `undying now N (생명/최대 남은초)`에 불사 중인 적을 보인다. 불사 챔피언이 있는 seed는 `Find champion F2`로 찾는다(성질은 무작위).

- Density-0 방 크기별 적 수(Unity): 메뉴 `Trickal Fan Game > Beta > Setup Density-0 Enemies by Room Size`가 Encounter 콘텐츠 버전
  24를 멱등 구성한다. 사양은 [28번 §10.2](../plans/done/28-difficulty-enemies-drops-plan.md). `Density0Setup`이 6종 Encounter의 크기별 웨이브
  (`Layout`)와 선언 위협을 맡고(Spawn-2·Enemy-13 재실행도 이 값을 쓴다), 난이도 표에 크기별 방·웨이브·후열 상한, 층 범위, 난이도
  구간(`RoomSizeDifficulty`)을 넣는다. 크기별 값은 small을 평균 적 수 비율로 늘린 것이다. 임포터 이전 템플릿 16개에 SpawnPoint를
  생성하고 Layout 방을 다시 가져온다(거부된 방이 있으면 예외). 배치는
  `-executeMethod TrickalFanGame.Editor.Density0Verification.SetupAndVerifyBatch`(Setup 2회 GUID·SpawnPoint·웨이브 불변 포함),
  단독 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Layout 임포터, Variant-0~2, Enemy-7~13, Curve-1, Spawn-1·2, Difficulty-1,
  Encounter-4, Room-8, Floor-1, 개발 패널, 19개). 검사: 크기별 표 값·small이 전역 값과 같음, 30개 Encounter의 웨이브·후보·선언 위협,
  small 값 유지·large 3웨이브 20마리 이하, 웨이브 상한·후열·방 범위 초과 거부, 모든 전투 템플릿의 SpawnPoint 수·생성 위치(간격·문 거리)·모든 문
  조합 배치, 256 seed 생성의 크기별 상한·층 범위·난이도 분류·결정성, large 방 런타임 결합. 개발 패널 변경은 없다.

- Density-1 small 방 추적형 가중치(Unity): 메뉴 `Trickal Fan Game > Beta > Setup Density-1 Small Room Chaser Weight`가 Encounter
  콘텐츠 버전 25를 멱등 구성한다. 사양은 [28번 §10.2.2](../plans/done/28-difficulty-enemies-drops-plan.md). small Encounter의 불효자손 가중치만
  절반으로 낮춘다. 배치는 `-executeMethod TrickalFanGame.Editor.Density1Verification.SetupAndVerifyBatch`(Setup 2회 GUID·웨이브 불변
  포함), 단독 `Verify`, 회귀 `VerifyWithRegressionsBatch`(Density-0 회귀 19개 포함, 10분 넘게 걸릴 수 있다).

- Artifact-2 확정 아티팩트 14종: 메뉴 `Trickal Fan Game > Week 23 > Setup Artifact-2 Confirmed Artifacts`가 `Assets/Items/`에
  14종(`artifact-ner-eldr-flag`, `artifact-emergency-protection-belt`, `artifact-pork-cutlet-hairpin`, `artifact-rim-scythe`,
  `artifact-explosive-muffin`, `artifact-blazing-bow`, `artifact-attatta-gun`, `artifact-atta-sword`, `artifact-burning-branch`,
  `artifact-amelia-epad-classic`, `artifact-greed-ring`, `artifact-sylla-wind-arrow`, `artifact-levi-dagger`,
  `artifact-shushushushuk-glove`)을 GUID를 보존하며 멱등 구성하고, Game Scene의 선택 보상 풀에 넣고(이미 있으면 Scene을
  저장하지 않음) 글리프를 추가한다. 등급·스택·효과 타입(47~60)은 [21번 Artifact-2](../plans/done/21-sixth-month-plan.md) 표에 있다.
  Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시 실행한다. 자동 검증 메뉴는
  `Trickal Fan Game > Week 23 > Setup and Verify Artifact-2 Confirmed Artifacts`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week23Artifact2Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 효과 타입 47~60과 피해 원천 `PlayerItemExplosion` 추가, 14종의 에셋·설명·풀 소속, 스탯 아티팩트의 스택,
  화상(3초·0.5초 틱·갱신만)·감전(최대 4스택 -40%, 보스 절반)과 틱 피해 증가, 화상·감전 대상 보너스의 적용 범위, 림의 낫
  처형(20%, 보스·폭탄 제외, 처치 귀속 1회), 머핀의 8타 폭발, 깃발의 3회(2회) 시전 회복, 벨트의 15칸 상한, 단도의 사망 무효
  1회와 무적, 글러브의 3중첩·동시 소멸·쿨타임을 검사한다. 회귀는 `VerifyWithRegressionsBatch`(Passive-1 회귀 묶음·Passive-2·
  Obstacle-7·`PhaseGCombatFoundationVerification`·`PhaseGConditionalEffectsVerification`·`Week7PlayerCombatEventsVerification`·
  HP-4·Artifact-1·Jjangsem-0·Spell-5·개발 패널)다. 2026-10-07 두 배치가 종료 코드 0으로 통과했고 Backend
  `pnpm jest src/contracts src/domain`도 통과했다. PowerShell에서 `Start-Process -Wait`는 Unity가 끝난 뒤에도 라이선스 보조
  프로세스를 기다리며 멈추므로 `-PassThru`로 받은 프로세스에 `WaitForExit()`를 쓴다.
  수동 확인: Game Scene Play → `F1` 패널 `— Artifact —`의 `Show artifact drops`를 켜고 각 `Drop <이름>`으로 떨어뜨려 줍는다.
  같은 섹션 위쪽에 HP·방어막·무적, 글러브 중첩과 남은 시간, 단도 사용 여부, 머핀 타수, 깃발 시전 수, 가장 가까운 상태이상
  적의 화상/중독/감전 스택이 표시된다.
  - 활활 불타활·불타는 가지: 맞은 적이 주황빛이 되고 0.5초마다 체력이 주는지, 나무가 2타째에 불타는지(개발 패널 토글 없이).
  - 앗땃따건: 맞은 적이 노랗게 되고 스택이 쌓일수록 느려지는지(최대 4스택), 돌진·보스 패턴 속도는 그대로인지.
  - 앗따검·탐욕의 반지: 얻은 뒤 새로 건 화상·중독의 틱 피해 숫자가 커지는지. 반지는 치명타 피해 숫자도 커지는지.
  - 림의 낫: 일반 적이 체력 20% 이하에서 바로 죽고 보스는 죽지 않는지.
  - 폭발 머핀: 8번째 적중마다 폭발이 나고 주변 적도 피해를 받는지(패널의 `Muffin hits`).
  - 네르의 엘드르 깃발: 저학년 스킬(Space) 3회마다 반 칸 회복되는지(패널의 `Flag casts`).
  - 긴급 보호 벨트: 새 전투방·보스방에 들어갈 때마다 방어막이 반 칸씩 쌓이고 시작방·보물방·클리어한 방에서는 안 쌓이는지.
  - 아멜리아의 E-Pad 클래식: 앗땃따건으로 감전시킨 적에게 스킬 피해와 치명타가 눈에 띄게 늘어나는지.
  - 레비의 단도: 죽을 피해를 한 번 버티고(패널 `Dagger ward spent`, `INVULNERABLE`) 5초 뒤 다시 피해를 받는지.
  - 슈슈슈슉 글러브: 처치마다 `Glove stacks`가 3까지 오르고 5초 뒤 0이 되며 10초 쿨타임이 표시되는지.
  - 14종 모두 획득 알림·선택 보상 카드·일시정지 목록에 이름과 설명이 깨지지 않고 나오는지.

- Artifact-3·Passive-3·Passive-4(지갑·팽이·항아리): Setup 메뉴는 `Trickal Fan Game > Week 23 >` 아래 `Setup Artifact-3 Aisia
  Wallet`(`artifact-aisia-wallet`을 만들고 `chest-content-table`의 황금 전용 풀을 `GoldenChestExclusivePool` 목록의 모든 에셋으로
  구성), `Setup Passive-3 Kanta Top`(`artifact-kanta-top`, 선택 보상 풀), `Setup Passive-4 Shasha Jar`(`artifact-shasha-jar`, 선택
  보상 풀)다. 모두 GUID를 보존하는 멱등 구성이며 공통 단계는 `ArtifactSetupUtility`에 있다. Backend `ITEM_CATALOG`에도 추가했으므로
  로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시 실행한다. 자동 검증 메뉴는 각 `Setup and Verify ...`이고, 세 조각을 한 번에
  돌리는 배치는 `-executeMethod TrickalFanGame.Editor.Week23Passive4Verification.SetupAndVerifyWalletTopAndJarBatch`, 회귀는
  `...Week23Passive4Verification.VerifyWalletTopAndJarWithRegressionsBatch`(세 검증·Artifact-2 회귀 묶음·Flight-0·Chest-2·
  Jjangsem-1·HP-1 회귀 묶음)다. 2026-10-07 첫 배치는 종료 코드 0으로 통과했다. 회귀 배치는 HP-1 회귀 묶음 앞까지 모두
  통과했고, HP-1 묶음 안에서 `Week15Enemy3`(돌진 적 Prefab의 추적 시간 설정), `Week15Boss1~3`·`Week13Hud1`·`Week13Hud3B`(HUD
  그래픽 raycast), `Week16Reward2`(보상 카드 이름 폭)가 실패했다. 모두 이 조각이 건드리지 않은 Prefab·HUD·카드 레이아웃 검사다.
  `Week16Reward2`는 아트워크가 있는 카드의 이름 폭(264)에서 `아멜리아의 E-Pad 클래식`과 기존 `다야의 다이아몬드 커터`가 세 줄이
  되어 실패한다(`ArtifactVerificationFixtures.LogRewardCardOverflowsBatch`로 전체 목록 확인, 효과 설명은 모두 들어감).
  수동 확인(Game Scene Play → `F1`):
  - 지갑: `— Chest —`의 `Drop 아이시아의 지갑`으로 주워 골드가 99에서 멈추는지, `Chest Golden`을 여러 번 열면 특별 보상으로
    가짜 날개와 지갑이 나오는지, 상점·선택 보상에는 안 나오는지.
  - 15칸 상한: `Drop 갑옷축제 초대장`을 여러 번 써서 HP+방어막이 15칸에서 멈추는지(패널 `— Artifact —`의 HP·shield 줄),
    그 상태에서 하트 픽업이 주워지지 않고 밀리기만 하는지, 방어막이 깎이면 다시 주워지는지.
  - 팽이: `— Artifact —`의 `Drop 칸타의 팽이`. 적 2명이면 탄이 번갈아 맞히고, 1명이면 잠깐 멈췄다 다시 맞히며 피해 숫자가
    절반씩 줄어드는지, 벽·장애물에 닿으면 사라지는지.
  - 항아리: `Drop 샤샤의 항아리`. 방향키를 누르는 동안 파란 줄기가 벽까지 나가고 줄 위의 적이 모두 맞는지, 장애물·나무를
    넘어가며 부수는지, 문에서 끊기는지. `Drop 칸나의 대포`(굵어짐), `Drop 다야의 다이아몬드 커터`(맞은 적에서 4방향 짧은 줄기),
    `Drop 칸타의 팽이`(가까운 적으로 튕김), `Drop 실라의 바람살`·`장난감 망원경`(길이·넉백 변화 없음)을 차례로 확인한다.

- Passive-5 다이아몬드 커터 4방향 분열·물줄기 발사 주기: 메뉴 `Trickal Fan Game > Week 23 > Setup and Verify Passive-5 Cutter
  Four-Way Split`(배치 `-executeMethod TrickalFanGame.Editor.Week23Passive4Verification.SetupAndVerifyCutterAndStreamBatch`)이
  `PhaseGArtifactContractSetup`으로 `item-11`을 효과 64 `SplitOnHit` 하나로 다시 구성하고(GUID 보존) Passive-1 회귀 묶음
  (`PhaseGProjectileEffectsVerification`의 커터 검사 포함)·Passive-3·Passive-4·Content-0을 돌린다. 2026-10-07 배치에서 이 검증은
  모두 통과했다. 그 실행은 끝에 붙였던 `UserArtworkVerification`의 미리보기 렌더링이 `-nographics`에서 Unity를 종료시켜 종료
  코드가 0이 아니었고, 그 호출을 뺀 뒤로는 다시 돌리지 않았다. `UserArtworkVerification`은 Editor 메뉴나 `-nographics` 없는
  배치로 실행한다. Backend `pnpm jest src/contracts src/domain` 통과.
  수동 확인(Game Scene Play → `F1` → `— Artifact —`): `Drop 다야의 다이아몬드 커터`를 줍고 적을 맞히면 그 적에서 상하좌우로 작은
  탄 4개가 나가는지, 본탄이 더는 관통하지 않는지, 분열탄이 맞은 적을 다시 맞히지 않는지. `Drop 샤샤의 항아리`를 줍고 방향키를
  누르고 있으면 줄기가 공격 속도에 맞춰 끊어서 나가는지, `Drop 낡은 화살`로 공격속도를 올리면 더 자주 나가는지.
  아트워크: 바닥에 떨어진 아티팩트·스펠 그림이 0.75칸, 하트·SP 캡슐이 0.5칸으로 같은 크기로 보이고 흰 테두리가 뚜렷한지(크기는 `UserArtwork.PickupWorldSize`·`ResourcePickupWorldSize`, 실제 그려지는 크기 검사는 배치 `ArtifactVerificationFixtures.VerifyPickupArtworkSizesBatch`,
  테두리 두께는 `Resources/UserArtwork/ItemArtwork.shader`의 0.03·0.04 값).

- Passive-2 거대화 물약: 메뉴 `Trickal Fan Game > Week 23 > Setup Passive-2 Giant Potion`이 `Assets/Items/`에
  `artifact-giant-potion`(Epic, 최대 2스택, 효과 45 `PlayerSizePercent` `magnitude` 0.3·효과 46 `BasicAttackDamagePercent` 0.2·
  효과 11 `MaxHealthFlat` 6·효과 20 `MoveSpeedPenaltyPercent` 0.2)을 GUID를 보존하며 멱등 구성하고, Game Scene의 선택 보상
  풀에 넣고(이미 있으면 Scene을 저장하지 않음) 글리프를 추가한다. Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는
  `backend/`에서 `pnpm prisma:seed`를 다시 실행한다. 자동 검증 메뉴는 `Trickal Fan Game > Week 23 > Setup and Verify Passive-2
  Giant Potion`, 배치는 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod
  TrickalFanGame.Editor.Week23Passive2Verification.SetupAndVerifyBatch -logFile <로그 경로>`다. Setup 2회 GUID, 효과 타입 45·46
  추가, 에셋·설명(`몸 크기 +30% · 기본 공격 피해 +20% · 최대 HP +3칸 · 이동속도 -20%`)·풀 소속, 1·2스택의 크기 1.3·1.6배와
  피격 반지름 0.65·0.8, 발밑 고정, 기본 공격 배율 ×1.2·×1.4와 공격력 스탯·스킬 배율 불변, 최대 HP +6·+12단위와 채움,
  이동 속도 ×0.8·×0.6, 3번째 획득 거부를 검사한다. 회귀는 `VerifyWithRegressionsBatch`(Hitbox-1·
  `PhaseGArtifactContractVerification`·`Week16Artifact1Verification`·Passive-1·Reward-3·개발 패널)다. 2026-10-06 두 배치가
  종료 코드 0으로 통과했고 Backend `pnpm jest src/contracts`도 통과했다.
  수동 확인: Game Scene Play → `F1` 패널 `— Artifact —`의 `Show artifact drops`를 켜고 `Drop 거대화 물약`으로 떨어뜨려 줍는다.
  몸이 발에서 위로 1.3배(두 번째는 1.6배) 커지고 느려지며 하트가 3칸 늘어 채워지는지, 기본 공격의 피해 숫자만 늘고 스킬
  피해는 그대로인지, 세 번째는 주워지지 않는지, 커진 채로 1칸 통로와 문을 지나는지, 획득 알림과 일시정지 목록에 이름과
  설명이 깨지지 않고 나오는지 본다.

- Spell-5 소형 스펠 4종: 메뉴 `Trickal Fan Game > Week 22 > Setup Spell-5 Small Spells`가 `Assets/Items/`에
  `single-spell-armor-festival-invitation`(Rare, 효과 37 `GainShield` `magnitude` 4), `single-spell-amelia-love-letter`
  (Uncommon, 효과 38 `SpawnHealthPickups` `integerAmount` 2), `single-spell-random-coin`(Common, 효과 39 `GainRandomGold`
  `integerAmount` 2·`magnitude` 10), `single-spell-decisive-strike`(Uncommon, 효과 40 `CurrentRoomCriticalBonus`
  `magnitude` 0.5 = 치명타 피해·`secondaryMagnitude` 0.15 = 치명타 확률)를 GUID를 보존하며 멱등 구성한다. Game Scene 플레이어의 `PlayerSingleUseEffects.heartPickupPrefab`에
  `HealthPickup.prefab`을 연결하고(이미 연결돼 있으면 Scene을 저장하지 않음), 글리프를 추가한 뒤 Chest-1의 표 구성을 다시
  실행해 상자 스펠 풀에 넣는다. Backend `ITEM_CATALOG`에도 추가했으므로 로컬 DB는 `backend/`에서 `pnpm prisma:seed`를 다시
  실행한다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 22 > Verify Spell-5 Small Spells`, 배치는 Unity `-batchmode -quit -projectPath
  <game 경로> -executeMethod TrickalFanGame.Editor.Week22Spell5Verification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  Setup 2회 GUID, 효과 37~40 번호와 필드 검증, 4종의 계약·설명·글리프, Scene 플레이어의 하트 Prefab, 상자 스펠 목록 편입과
  선택 보상 풀 제외, 방어막 2칸 획득·기존 방어막 합산·일시정지 미사용, 하트 Prefab 미설정 시 미소비·가득 찬 HP에서 사용·
  1.1 거리의 서로 다른 빈 지점 2곳·막힌 지점 회피·HP 부족 시 1칸 회복, 골드 2~10 범위와 변동·범위 밖 추첨 보정·지갑 상한
  잘림·가득 찬 지갑에서 미소비, 치명타 확률 +15%p·피해 +50%p의 시작방·클리어방 거부·같은 방 합산·이탈/재방문/사망 해제·치명타 확률과
  기본 공격 피해 불변을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Slot-0·Spell-0~3·Jjangsem-0·Chest-2·Chest-1·개발
  패널 포함)다. 2026-10-05 두 배치 통과·종료 코드 0, Backend Jest 133개 통과.
  수동 확인: Game Scene Play → `F1` → `— Spell slot —`의 `Drop ...` 버튼으로 각 스펠을 떨어뜨려 줍고 Left Shift로 사용한다.
  갑옷축제 초대장은 방어막이 2칸 늘어야 한다. 아멜리아의 러브레터는 캐릭터 옆에 하트 2개가 생기고, HP가 가득하면 주워지지
  않고 밀려야 한다. 랜덤코인은 골드가 2~10 늘어야 한다. 회심의 일격은 시작방에서는 사용되지 않고 슬롯에 남아야 하며,
  전투 중인 방에서 사용하면 패널에 `Room CRIT +15% DMG +50%`가 보이고 방을 나가면 사라져야 한다.
  2026-10-05 사용자 화면 확인 완료.

- Trap-1 함정 Layout 3종: 별도 Setup 메뉴는 없고 T7 방 Layout 임포터(아래 항목)가 방 파일의 함정 글자를 Trap-0 Prefab의
  복사본으로 놓는다. 방은 `basic-spike-field`(바닥 가시·주기 가시 A/B), `wide-fire-lane`(불·가시 돌),
  `large-web-garden`(거미줄·독버섯·장판)이고 가중치는 기본 100, Layout 난이도 보정은 +1이다. Room 콘텐츠 버전은 12 → 13이다.
  함정 ID는 칸 위치로 만든다(`trap-c03-r05`). 불·가시 돌·독버섯은 같은 ID의 종류 고정 장애물이라 방당 특수 장애물 1개
  추첨의 후보가 아니다. 바닥형 배치 규칙은 `RoomObstacleLayout.TryValidateFloorTraps`에 있고 임포터와
  `RoomTemplateDefinition.TryValidateLayout`(층 생성 전 카탈로그 검사)이 함께 쓴다. 상자 위치 탐색
  (`ChestPlacement.TryFindSafeLocalPosition`)은 상자 몸체가 바닥 함정 칸에 걸치는 자리를 건너뛴다. 함정이 없는 방의
  상자 위치는 그대로다.
  자동 검증 메뉴는 `Trickal Fan Game > Week 25 > Verify Trap-1 Layouts`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Week25Trap1Verification.Verify -logFile <로그 경로>`다
  (방 파일을 고쳐 다시 들여와야 하면 `ImportAndVerifyBatch`. 글이 바뀐 방만 다시 만들고 에셋·Game Scene을 저장한다).
  바닥 함정 배치 거부 11가지와 사유(중복 ID·같은 칸·장애물·구덩이·SpawnPoint 겹침·격자 밖·1×1 아님·바닥 밖·문 안전
  진입점 반경 1.5·문 사이 경로 차단), 세 방의 프로필·난이도 +1·함정 종류와 위상·칸 위치 ID, 만들어진 Prefab 기준의
  장애물·함정 배치 규칙, 함정 열을 하나 더 놓으면 경로 검사가 실패하는지, 함정 칸·문 진입점을 선호 위치로 줘도 상자가
  함정 칸을 피하는지, 방 조립과 같은 순서의 바인딩에서 ID 중복 없음·주기 가시 A 내려감/B 올라옴 시작, 재구성 뒤 폭탄으로
  없앤 거미줄과 꺼진 불만 없는지, 400 seed 생성에서 세 방이 모두 쓰이고 32 seed의 방·콘텐츠 seed가 재생성과 같은지를
  검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(T7 임포터 검증과 그 회귀 묶음, Trap-0 단독 `Verify`)다.
  2026-10-12 `ImportAndVerifyBatch`는 종료 코드 0으로 통과했다. 회귀 묶음은 Obstacle-6 회귀 안의 Chest-0("The chest Prefab
  must show its own normal-chest sprite.", Trap-1 이전부터 있던 실패)에서 종료 코드 1로 멈췄고, 그 앞의 Trap-1·Room
  Layout·Encounter-4·Spawn-2·Difficulty-1·Terrain-0·Chest-1·Jjangsem-1·Obstacle-6·5·4·2·1·Special-2·3·Flight-0은 통과했다.
  도달하지 못한 Trap-0·Obstacle-7은 단독 `Verify`로 통과를 확인했다. 아래 수동 확인은 2026-10-12 사용자가 마쳤다
  (이상 없음).
  수동 확인: Game Scene Play → `F1` 패널 `— Layout —`의 `Show layouts`에서 `Force basic-spike-field`(또는
  `wide-fire-lane`·`large-web-garden`)를 누르면 같은 seed로 Run이 다시 시작되고 그 프로필의 전투방이 그 방으로 바뀐다
  (보조 Run). 방 안에서 `— Trap —` 첫 줄로 가장 가까운 함정의 종류·ID(`trap-c03-r05` 형태)·주기 가시 위상을 본다.
  확인할 것: (1) 어느 문으로 들어와도 서 있는 자리에 함정이 없다. (2) 가시밭에서 함정을 밟지 않고 네 문을 오갈 수 있고,
  주기 가시가 A·B 두 묶음으로 번갈아 올라온다. (3) 불 통로에서 불에 닿으면 반 칸이고 3타에 꺼지며, 꺼진 자리로 지나갈
  수 있다. 가시 돌은 4타에 부서진다. (4) 거미줄 정원에서 거미줄 위는 느려지고, 독버섯을 부수면 가스가 옆 거미줄까지
  덮는다. 장판 위에서는 1초마다 반 칸이다. (5) 방을 클리어해 상자가 나올 때 함정 위에 놓이지 않는다. (6) 방을 나갔다
  돌아오면 꺼진 불·부서진 가시 돌·독버섯·폭탄으로 없앤 거미줄은 없고 나머지 함정은 그대로다. (7) 적이 함정 사이에
  끼이지 않고 방이 클리어된다. 끝나면 `Clear forced layout and restart`를 누른다.
- Trap-2 진흙케이크: 메뉴 `Trickal Fan Game > Traps > Setup Trap-2 Mud Cake`가 케이크 원화를 요정왕국 원화 카탈로그(49종)와
  표시 Prefab에 넣고, Trap-0의 같은 경로로 `Assets/Prefabs/Traps/trap-mud-cake.prefab` 하나만 만든다. 다른 함정 Prefab·Scene·방은
  건드리지 않는다. 터짐 시트는 `Resources/EnvironmentHazards/mud-cake-burst-sheet.png`·`.json`이다. 방 파일 글자는 `m`이고
  다른 바닥 함정과 같은 배치 규칙을 따른다. 이 글자를 쓰는 방은 아직 없다.
  자동 검증 메뉴는 `Trickal Fan Game > Traps > Verify Trap-2 Mud Cake`, 배치는 Unity `-batchmode -nographics -quit
  -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.Trap2MudCakeVerification.SetupAndVerifyBatch -logFile <로그 경로>`다.
  회귀는 `VerifyWithRegressionsBatch`(Trap-0·Trap-1·환경 위험 원화·요정왕국 원화·지면 그림자·개발 패널)다.
  수동 확인: Game Scene Play → `F1` 패널 `— Trap —`의 `Place MudCake`로 플레이어 오른쪽 칸에 놓는다. 첫 줄에 가장 가까운
  함정이 `MudCake ... intact`로 보이고, 밟으면 반 칸 피해와 함께 터짐 4칸이 재생되며 `burst 0.0s`부터 시간이 오른다.
  웅덩이 위에서 `Web/mud slow x0.7`이 보이고, 4초 뒤 웅덩이가 투명해지며 사라진다. 적을 유인해 밟게 하면 적도 터뜨린다.
- Honey-0 벌집: 메뉴 `Trickal Fan Game > Items > Setup Honey-0 Beehive`가 벌집 원화를 요정왕국 원화 카탈로그(50종)와 표시
  Prefab에 넣고, 고정 장애물 종류 `Assets/Rooms/ObstacleVariants/beehive.asset`과 드롭 표
  `Assets/Items/Drops/obstacle-beehive-drop-table.asset`(체력·SP 50:50, 100%)을 만든다. 무작위 특수 장애물 표에는 넣지 않는다
  (35번 D7). 방 파일 글자는 `H`이고, 이 글자를 쓰는 방은 아직 없다. 베니의 꿀단지(`artifact-beni-honey-pot`)가 생기면
  같은 Setup을 다시 돌려 15% 드롭에 연결한다(Honey-1). Scene·쥬비 Prefab·방은 건드리지 않는다.
  자동 검증 메뉴는 `Trickal Fan Game > Items > Verify Honey-0 Beehive`, 배치는 `-executeMethod
  TrickalFanGame.Editor.Honey0BeehiveVerification.SetupAndVerifyBatch`다. 회귀는 `VerifyWithRegressionsBatch`(Obstacle-6·
  Luck-0·요정왕국 원화·지면 그림자·방 레이아웃 임포터·개발 패널)다.
  수동 확인: Game Scene Play → `F1` 패널 `— Obstacle —`의 `Place beehive`로 플레이어 오른쪽 칸에 벌집을 놓는다. 벌집
  원화가 다른 상자와 비슷한 높이로 서고 지면 그림자가 붙는지 본다. 때릴 때마다 쥬비 1마리가 벌집 앞에서 나오고 패널
  `Nearest beehive ... n/5 hits, n released`가 함께 오른다. 5번째 타격에 부서지며 쥬비 5번째와 함께 하트나 SP 하나가 떨어진다.
  폭탄으로 부수면 쥬비 없이 하트나 SP만 나온다. `Next broken beehive drops its artifact`는 꿀단지가 연결된 뒤(Honey-1) 확인한다.
- Honey-1 베니의 꿀단지: 메뉴 `Trickal Fan Game > Items > Setup Honey-1 Honey Pot`이 `Assets/Items/artifact-beni-honey-pot.asset`
  (고급, 스택 제한 없음)과 원화(`Resources/UserArtwork`)·꿀 디버프 아이콘(`Resources/StatusIcons/honey.png`) 가져오기 설정을
  맞추고, Honey-0 Setup을 다시 돌려 벌집의 15% 드롭에 연결한다. 보상 풀에는 넣지 않는다. Scene은 바꾸지 않는다.
  자동 검증 메뉴는 `Trickal Fan Game > Items > Verify Honey-1 Honey Pot`, 배치는 `-executeMethod
  TrickalFanGame.Editor.Honey1HoneyPotVerification.SetupAndVerifyBatch`다. 회귀는 `VerifyWithRegressionsBatch`(Honey-0·
  Artifact-2·Passive-1·Debuff-0·Pool-0·Stack-0·Reward-3·Flight-0·개발 패널)다. Flight-0은 도감(Codex-0)이 FrontendScene에서
  가짜 날개를 참조하게 된 뒤로 이 변경과 무관하게 실패한다.
  수동 확인: Game Scene Play → `F1` 패널 `— Artifact —`의 `Drop`에서 베니의 꿀단지를 얻는다. 기본 탄이 눈에 띄게 느려지고
  사거리가 줄며, 맞은 적의 체력바 옆에 꿀 아이콘이 2초간 보이고, 몸에 꿀 방울이 흘러내리며 적이 느려진다. 계속 맞히면 아이콘이 유지되고 ×N이
  붙지 않는다. 관통 아이템과 함께 큰 적을 쏘면 지나가는 동안 피해 숫자가 한 번 더 뜰 수 있다. `— Obstacle —`의
  `Place beehive`와 `Next broken beehive drops its artifact`를 켠 뒤 벌집을 부수면 하트나 SP와 함께 꿀단지가 나온다.

- T7 방 Layout 임포터(1단계): 방 하나를 `game/RoomLayouts/<방 ID>.room.txt` 텍스트 파일 하나로 적고, 메뉴
  `Trickal Fan Game > Tools > Import Room Layouts`가 파일마다 방 Prefab(`Assets/Rooms/Prefabs/Layouts/room-<ID>.prefab`)과
  템플릿(`Assets/Rooms/Templates/Layouts/<ID>.asset`)을 만들어 Game Scene 생성기 목록에 등록한다. Room 콘텐츠 버전은
  17이다(Trap-1에서 함정 방 3개를 더하며 13, Layout-0에서 방 8개를 더하며 16, 크기별 6개씩 방 30개를 더하며 17로 올렸다). 임포터 이전에 만든 템플릿 19개는
  건드리지 않는다. `ImportAndVerifyBatch`의 강제 재임포트는 기존 방 Prefab의 내부 fileID만 바꾸므로(내용 같음), 고치지 않은
  방의 Prefab diff는 커밋 전에 되돌린다.
  - **파일 형식·글자·배치 규칙·작성 순서**: `31-room-layout-guide.md`가 기준이다.
  - **메뉴**(`Trickal Fan Game > Tools`): `Validate Room Layouts`는 에셋을 쓰지 않고 검사만 한다. `Import Room Layouts`는
    글이 바뀐 방만 다시 만들고(바뀌지 않은 방의 Prefab은 그대로다), 거부된 방은 이전에 통과한 버전을 그대로 둔다.
    파일을 지운 방은 목록에서 빠지고 그 방의 Prefab·템플릿이 삭제된다. `Reimport All Room Layouts`는 전부 다시
    만든다. 결과는 Console과 `game/Logs/room-layout-import-report.txt`에 방별 가중치·장애물 수·밀도, 서로 대칭인 방
    경고, 거부 사유로 남는다. 거부된 방이 하나라도 있으면 예외로 끝난다(배치에서는 종료 코드 1).
  - **배치 실행**(Unity 에디터를 닫은 상태): `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod
    TrickalFanGame.Editor.RoomLayoutImporter.Import -logFile <로그 경로>`. 검사만 하려면 `RoomLayoutImporter.Validate`.
  - **이미 Run에 쓰인 방을 고칠 때**: 방 ID와 칸 위치로 만든 장애물 ID(`obstacle-c03-r05`)는 seed 재현에 쓰이는 안정
    키다. 방을 추가·삭제하거나 배치를 바꾼 묶음을 내보낼 때 `RoomLayoutImporter.RoomContentVersion`을 한 번 올린다.
    Prefab 구성 방식을 바꾸면 `BuildRevision`도 올려 모든 방을 다시 만들게 한다.
  - **글자 추가**: `31-room-layout-guide.md` §8.
  - 자동 검증 메뉴는 `Trickal Fan Game > Tools > Verify Room Layouts`, 배치는 Unity `-batchmode -nographics -quit
    -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.RoomLayoutImporterVerification.ImportAndVerifyBatch
    -logFile <로그 경로>`다. 형식·배치 거부 25가지와 사유(함정 3가지 포함), 함정 글자 8개의 종류·위상, 임포트 2회의 GUID·Prefab 내용 불변, 강제 재임포트의 GUID,
    임시 방의 추가·잘못된 수정 거부 시 이전 버전 보존·파일 삭제 시 그 방 에셋만 제거, 파일과 Prefab·템플릿의 일치
    (짱돌 슬롯·종류 고정·나무·합쳐진 구덩이·함정·SpawnPoint 역할·상자·가중치·난이도), 모든 문 조합의 Encounter 배치,
    seed 변형 추첨 뒤에도 유지되는 고정 종류, Layout 상자의 1회 배치·재구성 복원·층 이탈 뒤 미복원, 가중치 추첨 분포,
    400 seed 생성과 결정성, 강제 Layout을 검사한다. 관련 회귀는 `VerifyWithRegressionsBatch`(Encounter-4, Spawn-2,
    Difficulty-1, Terrain-0, Chest-1, Jjangsem-1, Obstacle-6과 그 회귀, Obstacle-7)다.
  - 수동 확인: Game Scene Play → `F1` 패널 `— Layout —`의 `Show layouts`에서 `Force <방 ID>`를 누르면 같은 seed로 Run이
    다시 시작되고 그 방이 들어갈 수 있는 전투방이 모두 그 방으로 바뀐다(보조 Run). `This room`에 현재 방의 ID와
    가중치가 보인다. 끝나면 `Clear forced layout and restart`를 누른다. 확인할 것: 격자대로 놓인 장애물·구덩이·나무,
    종류 고정 장애물의 색과 드롭, 처음부터 놓여 있는 상자(일반은 닿으면, 황금은 열쇠, 다이아몬드는 폭탄·폭발 상자로
    열림), 방을 나갔다 돌아와도 상자가 한 번만 있는지, 적이 끼이지 않고 방이 클리어되는지.
  - **Density-0 생성 SpawnPoint**(2026-11-23): 임포터는 파일의 `1`~`N` SpawnPoint 뒤에 방 크기별 목표 수(small 4·basic 7·
    wide/tall 9·large 11, `Density0Setup.Sizes`)까지 SpawnPoint를 자동으로 덧붙인다(`RoomSpawnPointDensity`). 벽에서
    0.75, 장애물·구덩이·상자에서 0.75, 바닥 함정에서 0.5, 모든 문의 진입점에서 2.0·문 위치에서 2.5 떨어지고 도달할 수
    있으며 방을 충분히 보는 0.5 격자 칸 중에서, 이미 있는 점과 가장 먼 칸을 차례로 고른다(seed 없음, 서로 1.5 이상).
    역할은 근접·후열이다. 생성 규칙을 바꾸면 `RoomSpawnPointDensity.Revision`을 올려 모든 방을 다시 만든다. 손으로 찍은
    점이 목표 수 이상이면 생성하지 않는다. 자리가 모자라면 "has room for only N SpawnPoints"로 거부된다.

- 아직 구현되지 않은 도구의 명령과 경로는 이 문서에 확정된 사용법으로 기록하지 않는다.
- 도구가 구현되고 검증되면 실행 위치, 명령 또는 Unity 메뉴, 입력, 기대 결과와 대표 오류 해결 방법을 이 섹션에 추가한다.
- 개발 도구의 실행 실패가 게임 진행을 멈추는지 여부와 실패 종료 코드를 명확히 기록한다.

---

요정마을 타일·벽 적용: `Trickal Fan Game > Artwork > Apply Fairy Village Tiles and Walls`를 실행하고
새 Run을 시작한다. `Verify Fairy Village Tiles and Walls`는 모든 방 템플릿의 그림 참조와 문 상태·포탈
장벽을 검사한다. 반복 적용과 Collider·GUID 보존은 배치 진입점
`TrickalFanGame.Editor.FairyVillageArtworkVerification.SetupAndVerifyBatch`로 검사한다.
메뉴의 세부 범위·이전 배경과의 관계·Play 확인 항목은 [요정마을 Artwork 안내](./22-fairy-village-artwork.md)를 따른다.
2026-10-02 연결형 v3 에셋으로 교체했다. `ApplyVerifyAndRenderBatch`는 반복 적용과 기존 방 이동 검증 뒤
기본·작은·넓은·세로·큰 방 및 문 상태별 Unity 렌더를 `output/`에 저장한다. 그래픽 장치가 필요하므로
이 렌더 진입점에서는 `-nographics`를 사용하지 않는다.

### 일반 적 이동 모션

기존 4종 프리팹에 이동 모션이 연결되어 있다. 새 Run에서 불효자손은 통통 튀고,
산사모·저혈당 요정·고혈당 요정은 걷는다. 새 에셋을 적용할 때는 다음 메뉴를 사용한다.

- 적용: `Trickal Fan Game > Artwork > Setup Enemy Movement Animations`
- 자동 검증: `Trickal Fan Game > Artwork > Verify Enemy Movement Animations`
- 렌더 미리보기: `Trickal Fan Game > Artwork > Export Enemy Movement Preview`

배치 진입점은 `TrickalFanGame.Editor.EnemyMovementAnimationVerification.SetupAndVerifyBatch`이며,
반복 적용, 걷기 4프레임의 순서·루프·크기·기준점, 원본 Idle 복원, 물리 판정 보존,
벽·공격·넉백 억제와 재활성화를 검사한다. 걷기는 메시 변형 없이 기존 SpriteRenderer로 재생하며,
프레임 에셋은 `game/Assets/Art/Enemies/FairyKingdom/Walking/`에 있다.
`ExportPreview` 진입점은 같은 검증 후 `game/Logs/EnemyMovementPreviewV2/`에 16개 PNG를 저장한다.
렌더 미리보기에는 그래픽 장치가 필요하므로 `-nographics`를 사용하지 않는다.

Play Mode 수동 확인: 새 Run에서 각 적이 실제로 이동할 때만 모션을 재생하고, 정지·피격·공격 예고
중에는 원래 자세로 돌아오는지 확인한다. 방을 재방문해 그림이 사라지거나 두 번 표시되지 않는지도
확인한다. 움직임 크기와 보폭은 각 프리팹의 `EnemyMovementAnimator`에서 조정할 수 있다.

### 일반 적 공격 모션

불효자손은 엎어지며 공격하고, 산사모는 꽃줄기를 뒤로 감았다가 앞으로 휘두른다.
저혈당 요정은 웅크린 준비 후 프라이팬을 앞으로 내밀며 돌진하고, 고혈당 요정은 파를 들어
던진다. 기존 전투의 Telegraph·Active·Recovery에 실제 포즈 PNG를 연결했다. 공격 단계는 이동
모션보다 우선하며 목표/잠긴 돌진·발사 방향에 따라 좌우 반전한다. 루트 배율과 Collider는 고정이다.
고혈당 요정의 실제 발사는 별도 파 PNG를 사용하고, 파 색상을 유지하며 발사 방향으로 회전한다.
파는 160 PPU로 등록한다. 그림이 있는 적 투사체(파·화살·마법탄)는 `ProjectileSizing.DrawnEnemyScale`
0.4를 써서 원형 판정의 월드 반지름이 0.2다(2026-10-14 가독성 확대, 이전 배율 0.3·반지름 0.15).
그림이 없는 적 투사체는 배율 0.3을 유지한다. 피해량·발사 속도·수명은 기존 값을 유지한다. 졸개에는 이 그림/파가 상속되지 않는다.

- 적용: `Trickal Fan Game > Artwork > Setup Enemy Attack Animations` (이동 모션 적용 이후)
- 검증: `Trickal Fan Game > Artwork > Verify Enemy Attack Animations`
- 미리보기: `Trickal Fan Game > Artwork > Export Enemy Attack Preview`
- 배치: `TrickalFanGame.Editor.EnemyAttackAnimationVerification.SetupAndVerifyBatch`
- 에셋: `Assets/Art/Enemies/FairyKingdom/Attacking/`; [프롬프트 기록](../art-prompts/enemy-attack.md)

Play Mode에서 새 Run의 네 적을 만나 준비→공격→회복→이동 연결과 좌우 방향을 확인한다.
특히 산사모의 꽃 끝과 실제 근접 판정 범위, 저혈당 요정의 긴 돌진 자세, 고혈당 요정의 손에서
파가 사라지는 시점과 실제 투사체 가독성을 확인한다. 프리팹 반영 전 이미 소환된 개체는 새 Run에서 확인한다.

### 보스 이동 모션

기존 부스러기·새마음금고는 띠용띠용 이동, 크레용사용은 망토·다리·칼·방패가 움직이는 8포즈 걷기를 사용한다.
새마음금고의 바닥 보물은 본체의 작은 도약과 공격 점프 중 바닥에 남고 착지 때 압축·반동한다.

- 적용: `Trickal Fan Game > Artwork > Setup Boss Movement Animations`
- 자동 검증: `Trickal Fan Game > Artwork > Verify Boss Movement Animations`
- 렌더 미리보기: `Trickal Fan Game > Artwork > Export Boss Movement Preview`

배치 진입점은 `TrickalFanGame.Editor.BossMovementAnimationVerification.SetupAndVerifyBatch`다.
반복 Setup과 GUID 보존, 표시·물리 분리, 정지·패턴 억제, 재활성화, 실제 새마음금고 점프와 착지 반동,
소환 적 외형 보존, 일반 적 및 Boss-0~3·HUD-5 회귀를 확인한다. 회귀 전에 Game Scene을 열되 저장하지 않는다.
`ExportPreview`는 같은 검증 후 `game/Logs/BossMovementPreview/`에 이동 32장과 공격 점프 36장을 저장한다.
그래픽 장치가 필요하므로 렌더 진입점에는 `-nographics`를 사용하지 않는다.
에셋은 `game/Assets/Art/Bosses/FairyKingdom/Movement/`에 있다.

Play Mode 수동 확인: 새 Run의 보스방 또는 BossTestScene에서 본체가 이동할 때만 주기가 진행하고,
새마음금고의 보석은 체공 중 바닥에 남으며 착지 때 들썩여야 한다. 크레용사용의 대시·내려베기·황금 변신
예고와 소환 적 외형이 정상인지, 방 재방문 때 그림이 중복되지 않는지 확인한다.
움직임 크기와 보폭은 보스 프리팹의 `BossMovementAnimator`에서 조정한다.

금고 공격 점프는 바닥 준비 → 체공 → 바닥 착지 압축 → 복원/다음 준비 순서다. 체공 중에는 눌리지 않고,
스케일 변화에도 바닥 기준점을 유지한다. 착지 피해와 보석 반동은 표시상 바닥에 닿는 순간에 발생한다.
부스러기·금고의 작은 도약도 경계 속도를 부드럽게 연결하고 표시를 보간한다. 보스 이동 자동 검증은
곡선 경계의 연속성·준비와 착지 바닥 고정·체공 자세를 포함한다.

비교용 임시 상태(2026-10-03): 사용자 요청으로 `BossMovementAnimator`의 본체 가로·세로 변형식과
금고 패턴의 `ApplyScale` 배율 적용을 주석 처리했다. 본체는 원본 비율을 유지하며 점프 높이·이동·
방향 반전·금고 보석 반동은 그대로다. 따라서 위의 준비/착지 압축은 현재 표시되지 않는다.
주석 처리한 기존 식은 복원용으로 코드에 남아 있고 검증기는 현재 원본 비율 유지 상태를 확인한다.

2026-10-04 현재 상태: 부스러기·금고는 실제 생성한 4개 도약 포즈 에셋을 재생한다. 본체 런타임 스케일
변형은 계속 비활성화하며, 그림 안의 크림/팔/뚜껑/슬라임 변화가 준비·체공·착지를 표현한다.
`Setup Boss Movement Animations`가 `Buseureogi_Hop_0..3.png`·`Vault_Hop_0..3.png`를 등록한다.
금고 공격은 준비·체공·착지 상태에 맞는 프레임을 직접 선택하고, 실제 높이와 이동은 런타임이 처리한다.
`Export Boss Movement Preview`는 `game/Logs/BossDrawnHopPreview/`에 이동 120장(0.025초 간격,
부스러기·금고는 프리팹의 1페이즈 이동 속도)과 금고 공격 36장을 출력한다. 정규화된 카메라로 포즈를
비교하는 미리보기이며 실제 게임 카메라 화면은 아니다. 자동 검증에 고유 4포즈와 실제 공격 포즈 선택을
포함한다. 새 Run에서 띠용 이동·공격 착지·보석 반동·좌우 반전·히트박스 보존을 확인한다.

일반 적과 보스 모두 실제 좌우 이동 방향에 따라 그림을 반전한다. 정지·수직 이동·방 배치 이동은
마지막 방향을 유지하고, 일반 적의 넉백은 방향을 바꾸지 않는다. 새마음금고는 본체와 바닥 보물 레이어가
같은 방향으로 반전한다. Collider와 루트 Transform은 반전하지 않는다.

플레이어는 기본 공격 방향키를 누르는 동안 이동보다 공격 방향을 우선해 바라본다. 발사 간격 중에도
유지하며 제자리 공격에는 해당 방향의 첫 포즈를 사용한다. 공격 키를 놓으면 이동 방향을 다시 따른다.
궁극기 대시와 공격이 차단된 상태에서는 기존 행동 방향을 유지한다. 원거리·근접 기본 공격의 입력은
같은 방향 판독을 사용한다. `Tools > Trickal > Verify Erpin Walk Animation`에서 좌우 반대 이동·공격,
위쪽 공격 포즈, 제자리 공격, 공격 해제·비활성화, 근접 공격과 궁극기 대시를 자동 확인한다.
2026-10-03 배치 `TrickalFanGame.Editor.ErpinWalkAnimationVerification.Verify` 통과·종료 코드 0
(`game/Logs/player-attack-facing-verification.log`). 실제 Play Mode에서는 D+←, A+→를 누르고 이동과
탄 방향을 유지하면서 몸만 공격 방향으로 향하는지 확인한다.

### 크레용사용 소환 졸개 걷기

궁병·마법사·도끼병·방패병은 각자 4개의 실제 걷기 포즈를 사용한다. 에셋은
`game/Assets/Art/Bosses/FairyKingdom/Movement/Minions/`의 640×640 PNG, 400 PPU다.

- 적용: `Trickal Fan Game > Artwork > Setup Crayon Minion Movement Animations`
- 검증: `Trickal Fan Game > Artwork > Verify Enemy Movement Animations` (일반 적과 졸개 8종)
- 미리보기: `Trickal Fan Game > Artwork > Export Crayon Minion Movement Preview`

일반 적 Setup도 네 졸개의 전용 프레임 연결을 함께 적용한다. 각 졸개의 원본 Sprite와 Collider·AI·소환
구성은 보존한다. `EnemyMovementAnimationVerification.ExportMinionPreview` 배치는 일반 적·보스 Setup,
모션 검증과 Boss-0~3·HUD-5 회귀 후 `game/Logs/CrayonMinionMovementPreview/`에 16개의 포즈 PNG를
출력한다. 그래픽 장치가 필요하므로 `-nographics`를 넣지 않는다. 2026-10-04 배치 통과·종료 코드 0.
포즈 확인용 미리보기이며 실제 게임 카메라·이동 속도 영상은 아니다. Play Mode에서는 새 Run 또는
BossTestScene의 크레용사용 소환 후 네 졸개가 이동할 때만 걷고, 좌우로 반전하며 공격 예고·정지·넉백
중 원본 그림으로 돌아오는지 확인한다. 방 재활성화 때 그림이 중복되지 않아야 한다.

## 18. 참고 자료

- Node.js Releases: https://nodejs.org/en/about/previous-releases
- pnpm Installation: https://pnpm.io/installation
- Unity 6 Support: https://unity.com/releases/unity-6/support
- NestJS Modules: https://docs.nestjs.com/modules
- Prisma ORM: https://www.prisma.io/docs/orm
- Next.js App Router: https://nextjs.org/docs/app
- Supabase CLI: https://supabase.com/docs/reference/cli/getting-started

### 크레용사용 소환 졸개 공격

궁병은 몸을 굽히며 시위·화살을 당기고 발사, 마법사는 지팡이를 들어 시전, 도끼병은 높이 들고
앞으로 휘두르기, 방패병은 양손으로 방패를 올리고 내린 뒤 복귀한다. 기존 준비·공격·회복 단계에
전용 그림을 선택하며 원거리 두 졸개는 전용 화살·마법탄을 발사한다. 이동 프레임보다 공격 포즈가
우선한다. 본체 배율·공격 시간·피해·Collider는 유지한다. 화살은 195 PPU, 마법탄은 200 PPU로 등록하며
투사체 원형 판정 반경은 0.2다(2026-10-14 가독성 확대, 이전 400 PPU·반경 0.15).

- 적용: `Trickal Fan Game > Artwork > Setup Crayon Minion Attack Animations`
- 검증: `Trickal Fan Game > Artwork > Verify Enemy Attack Animations` (일반 적과 졸개 8종)
- 미리보기: `Trickal Fan Game > Artwork > Export Crayon Minion Attack Preview`
- 배치: `-executeMethod TrickalFanGame.Editor.EnemyAttackAnimationVerification.ExportMinionPreview`
- 에셋·프롬프트: [졸개 공격 기록](../art-prompts/crayon-minion-attack.md)

2026-10-05 배치 종료 코드 0 (`game/Logs/crayon-minion-attack-retry.log`). 반복 구성, 포즈 선택,
방향·이동 우선순위·넉백 복원, 실제 화살/마법탄 발사와 속도·판정 보존, 기존 전투 및 Boss-0~3·HUD-5
회귀를 통과했다. Unity 렌더는 `game/Logs/CrayonMinionAttackPreview/phase-0..3.png`에 저장한다.
GIF는 포즈 비교용이며 실제 게임의 공격 시간과 다르다. Play Mode에서 새 Run 또는 BossTestScene의
크레용사용 소환 뒤 준비→공격→회복→걷기 연결, 양손 방패 움직임과 좌우 발사 방향을 확인한다.
궁병 공격은 사용자 참고 영상에 맞춰 몸체 자체가 활처럼 휘는 방식으로 정정한다.
준비 때 몸이 C자로 휘고 몸 뒤의 시위·화살이 당겨진 뒤, 발사 때 몸·시위가 복원된다.
팔로 별도 활을 당기는 포즈는 사용하지 않는다.
### 에르핀 기본공격·저학년 구체

두 투사체에 노란색 원형 에너지 구체를 적용한다. 기본공격은 표시·루트 배율을 0.5→0.4,
히트박스 반경을 0.25→0.20으로 20% 줄였다. 저학년 그림은 기본공격보다 40% 크게 보이지만
접촉 반경 0.14와 폭발 반경 1.25는 유지한다. 저학년 초기 Setup도 새 그림을 유지한다.

- 적용: `Trickal Fan Game > Artwork > Setup Erpin Projectile Artwork`
- 검증: `Trickal Fan Game > Artwork > Verify Erpin Projectile Artwork`
- 배치: `-executeMethod TrickalFanGame.Editor.ErpinProjectileArtworkSetup.SetupAndVerifyBatch`
- [에셋·프롬프트·크기 기록](../art-prompts/erpin-projectiles.md)

2026-10-05 배치 종료 코드 0 (`game/Logs/erpin-projectile-artwork.log`): 반복 구성, 표시·판정 크기,
공통 투사체 판정·저학년·아이템 투사체 효과·사거리 회귀 통과. Play Mode에서 새 Run의 방향키
기본공격과 Space 저학년을 발사해 노란 구체의 크기 차이와 좁은 틈 통과를 확인한다.
### 에르핀 고학년 돌격·넘어짐 모션

Q 고학년 돌격에서 한 손으로 지팡이를 든 준비·달리기 그림을 재생한다. 적/보스와 충돌하면
기존 충돌 회복 시간 안에 뒤로 반동→넘어짐→누움→일어나기를 재생한다. Q 취소·시간 종료와
벽 충돌은 기존 전투 규칙을 따르며 충돌 넘어짐 포즈를 재생하지 않는다. 고학년이 걷기·저학년
그림보다 우선한다. 본체/Collider·넉백·피해·무적·속도·회복 시간은 변경하지 않는다.

시스트의 가짜 날개를 얻으면 `Assets/Resources/Characters/Erpin_HighGrade_Wings`의 사용자 원화를 사용한다.
돌진은 비행 4장을 초당 10장으로 반복하고, 적에게 부딪히면 반동·구르기·누움·일어나기 4장을 기존 회복 시간에 맞춰 재생한 뒤 다시 떠 있는 그림으로 돌아온다.
Play 확인은 `F1` → `— Chest —` → `Golden exclusive` → `Drop 시스트의 가짜 날개`로 날개를 주운 뒤,
`Q`로 돌진해 좌우 전환, 적과의 충돌 및 회복, `Q` 재입력 취소를 확인한다.
2026-12-01 사용자 Play에서 날개 적용을 확인했다.

- 적용: `Trickal Fan Game > Artwork > Setup Erpin High Grade Artwork` (Resources 가져오기, Scene 재구성 없음)
- 검증: `Trickal Fan Game > Artwork > Verify Erpin High Grade Artwork`
- 배치: `-executeMethod TrickalFanGame.Editor.ErpinHighGradeArtworkSetup.SetupAndVerifyBatch`
- [에셋·프롬프트·단계 기록](../art-prompts/erpin-one-hand-high-grade.md)

2026-10-05 고학년 그림 및 걷기·고학년·저학년 회귀 통과 (`game/Logs/erpin-one-hand-high-grade.log`, 종료 코드 0).
Play Mode에서 새 Run의 Q 돌격·WASD 방향 전환·적/보스 충돌과 회복, Q 취소·시간 종료를 확인한다.
`game/Logs/ErpinHighGradePreview/erpin-one-hand-complete.gif`는 포즈 비교용이다.

### 새마음금고 보석 회복 모션

회복 예고에서 보석을 들고 뒤돌고, 회복 중에는 등 보이는 두 씹기 포즈를 번갈아 재생한다.
회복 종료 후 정면 복귀 포즈를 짧게 보여주고 기존 정면으로 돌아온다. 회복량·지급 타이밍은 유지한다.

- 적용 프리팹: `Assets/Prefabs/SaemaeumVaultBoss.prefab` (회복 프레임 연결 완료)
- 재구성: `Trickal Fan Game > Artwork > Setup Boss Movement Animations`
- 검증: `Trickal Fan Game > Artwork > Verify Vault Healing Animation`
- 배치: `-executeMethod TrickalFanGame.Editor.VaultHealingAnimationVerification.Verify`
- [에셋·프롬프트·수동 확인](../art-prompts/vault-healing.md)

2026-10-06 배치는 프로젝트 잠금과 열린 Editor가 있는 상태에서 검증 진입 전에 종료 코드 1로 끝났다
(`game/Logs/VaultHealingVerification.log`). 자동 통과·Play 확인은 미완료다. 열린 Editor에서 검증 메뉴와
`Trickal Fan Game > Debug > Open Boss-2 Test Room`의 1페이즈 회복을 확인한다.

### 크레용사용 일반 공격·대시·내려찍기 모션

2026-10-06 후속 수정: 시트에 최소 112px 셀 여백을 확보하고 해당 포즈의 픽셀만 분리하여
이웃 조각을 제거했다. 최종 16장 모두 1024px 캔버스·8px 투명 테두리·단일 연결 영역 검사를 통과했다.
차징은 작은 노란 아우라 → 높은 주황 아우라 → 큰 붉은 아우라로 누적되고, 마지막 단계가 타격 직전까지
남는다. 프리팹은 14개 Sprite를 사용한다. 이번 Unity 배치는 열린 프로젝트 잠금으로 검증 진입 전에
종료했다 (`game/Logs/CrayonHeroAuraVerification.log`). 아래 초기 발광 버전의 성공 기록은 새 아우라
버전의 검증 결과가 아니므로 열린 Editor에서 위 검증 메뉴를 다시 실행한다.

일반 공격은 머리 위에서 내려 베고, 연속 대시는 위→아래·아래→위 대각선을 번갈아 사용한다.
내려찍기는 예고 시작부터 실제 타격 시각까지 아우라를 세 단계로 누적하고, 기존 피해 판정 틱에
내려찍는 그림으로 바뀐다. 황금 2페이즈의 짧은 예고 시간에도 차징 세 단계를 유지한다.

- 적용: `Assets/Prefabs/CrayonHeroBoss.prefab` (공격·아우라 14개 Sprite 연결 완료)
- 재구성: `Trickal Fan Game > Artwork > Setup Boss Movement Animations`
- 검증: `Trickal Fan Game > Artwork > Verify Crayon Hero Attack Animations`
- 배치: `-executeMethod TrickalFanGame.Editor.CrayonHeroAttackAnimationVerification.Verify`
- [에셋·프롬프트·타이밍·검증 기록](../art-prompts/crayon-hero-attacks.md)

2026-10-06 최종 프레임 대상 검증과 기존 보스 이동 검증 통과, 배치 종료 코드 0
(`game/Logs/CrayonHeroAttackFocusedVerification.log`). 더 넓은 Boss-3 회귀는 대상 검증 이후
기존 Boss-2 Game Scene 조립기·프리팹 참조 검사에서 실패했다. Play 확인은
`Trickal Fan Game > Debug > Open Boss Test Room` → `Boss 3 - Crayon Hero` 선택 후 진행한다.
### 크레용사용 각성 본체와 2페이즈 진입 표시

제공된 흰금색 보석·노란 망토·빛 날개 원본을 각성 본체로 연결했다. 기존 금색 곱하기는 제거했다.
1.25초 전환에서 칼을 머리 위로 쭉 뻗고, 빛 날개를 펼치며 각성 모습으로 바뀐 뒤 원본 자세로 정착한다.
본체/전환 파일과 재현 방법은 [각성 에셋 기록](../art-prompts/crayon-hero-awakening.md)을 참조한다.

정적 검사는 `./scripts/verify-crayon-awakening.ps1`로 실행한다. Unity 검증 메뉴는
`Trickal Fan Game > Artwork > Verify Crayon Hero Awakening`이다. 칼을 위로 뻗고 날개를 펼치는
수정 후 Unity 배치 검증은 종료 코드 0과 성공 로그를 확인했으며, 실제 Play Mode 화면 확인은 별도다.
BossTestScene 또는 새 Run에서 HP를 50% 이하로 낮춰 순간 변신과 각성 본체 유지를 확인한다.

각성 후 이동하면 전용 8프레임 걷기, 정지하면 각성 본체를 표시한다. 공격과 변신 표시는 걷기보다 우선한다.
프레임은 `scripts/split-crayon-golden-walk.ps1`로 승인 시트에서 분리하며, 아래 줄 5~8번의 19px 높이 보정을 반영한다.
원화 비율을 유지하는 동일 배율로 1024×1024 캔버스에 배치하고 400 PPU를 사용한다.
재구성은 `Trickal Fan Game > Artwork > Setup Boss Movement Animations`, 단독 검증은 위 각성 검증 메뉴를 사용한다.
수동 확인은 `Trickal Fan Game > Debug > Open Boss Test Room` → Play → `Boss 3 - Crayon Hero` 소환 → HP 50% 이하에서
이동·정지를 반복하여 4→5 및 8→1 연결, 망토·빛 날개와 공격 전환을 확인한다.

### 크레용사용 각성 공격과 금빛 차징

각성 원본을 기준으로 일반 하향 베기·교차 대시·내려찍기와 3단계 금빛 검 아우라를 연결했다.
공격 프레임은 2페이즈의 실제 공격 포즈 인덱스를 사용하며, 완료 후 원본 각성 자세로 돌아온다.
아우라는 실제 내려찍기 시각까지 세 단계로 커지고 마지막 단계가 피해 직전까지 유지된다.
프롬프트·에셋·재현 방법은 [각성 공격 기록](../art-prompts/crayon-hero-golden-attacks.md)을 참조한다.

정적 검사: `./scripts/verify-crayon-awakening.ps1 -GoldenAttacks`.
Unity 메뉴: `Trickal Fan Game > Artwork > Verify Crayon Hero Golden Attacks`.
전체 `Verify Crayon Hero Attack Animations` 배치는 종료 코드 0과 성공 로그를 확인했다.
일반/각성 피해 시점·대시 교대·3단계 충전·변신과 대기 복원·보스 이동 회귀를 검증했으며,
실제 Play Mode에서 공격 이펙트와 날개, 3회 금빛 충전의 가독성은 별도로 확인한다.

2026-10-06 내려찍기 차징 시간을 조정했다. Prefab과 Week15Boss3Setup의 예고를 1.05 → 1.30초로 맞추었고 방향 고정 후 0.2초는 유지했다. 총 차징은 일반 1.50초, 각성 1.214초이며 아우라 3단계는 실제 피해 시각까지 자동으로 분배된다. 검증기는 Prefab의 실제 패턴 시간을 읽어 검사한다. Unity 6000.3.22f1의 CrayonHeroAttackAnimationVerification.Verify 배치가 종료 코드 0으로 통과했다(로그: game/Logs/CrayonHeroChargeDurationVerification.log). 실제 화면 확인은 별도다.

2026-10-06 추가 조정: 내려찍기 전체 차징에 일반·각성 모두 1.35초씩 추가했다. 일반은 1.50 → 2.85초, 각성은 1.214 → 2.564초이다. BossPatternDefinition.additionalTelegraphDuration은 페이즈 배속을 적용한 예고에 고정 시간으로 더하며, 해당 Prefab과 Setup의 내려찍기만 1.35로 설정했다. 방향 고정 0.2초와 아우라 3단계/피해 동기화는 유지한다. Unity CrayonHeroAttackAnimationVerification.Verify가 종료 코드 0으로 통과했다(로그: game/Logs/CrayonHeroChargeExtensionVerification.log). 실제 화면 확인은 별도다.

### 검수한 공통 전투 이펙트

앞으로의 제작·검수 기준은 [전투 이펙트 제작 가이드](./25-combat-effects-guide.md)를 따른다.

2026-10-08 v21: 웹 검수한 분리 검광 3개·뾰족한 지면 충격파·흙과 돌 입자 시트를 Unity에 연결했다.
현재 내려찍기는 `SlamLightEffect.PlayPath` → `LayeredSlamEffect`로 표시한다.
Resources 원화를 런타임에 불러오므로 Scene/Prefab Setup 재실행 없이 다음 Play부터 적용된다.
검광은 0.14초 내려온 뒤 최대 형태를 0.7초 유지하고 0.28초 소멸한다.
피해 시점·범위는 기존 공격 로직을 유지한다. 지면 충격파는 접지 후 0.58초 이내, 파편은 접지 후 0.90초 이내 제거한다.
기존 0.8유닛의 넓은 경계 감쇠 대신 0.035유닛의 좁은 경계 처리로 변경했다.
극히 짧은 경로는 원화 전체를 압축하지 않고 오른쪽 원화 창을 표시하므로 전체 실루엣과는 차이가 있다.

2026-10-20 v22: 위에서 떨어지는 실시간 낙하 섬광 레이어를 추가했다. 빛줄기가 용사용 쪽에서 먼 끝으로 0.05초 안에 순차로
떨어져 0.14초 안에 바닥에 닿고, 바닥 섬광 뒤 위에서부터 침식되어 0.44초에 사라진다. v21 원화 레이어와 피해 판정은 그대로다.

- Edit Mode 미리보기: `Trickal Fan Game > Effects > Preview Crayon Hero Slam` → `Open / reset Scene preview`.
  방 크기·보스 위치·방향 프리셋·경고 길이·검광 높이, 낙하 섬광/원화 검광/지면 충격/파편/기준 보스/경고선 레이어,
  시간 슬라이더와 `Flash falling`·`Impact`·`Erosion`·`Peak hold` 바로가기, 재생 속도·반복·재시작을 조절한다.
  런타임 경로 계산과 메시·셰이더를 그대로 쓰며 값은 임시다. 낙하 섬광만 끄면 v21과 비교할 수 있다.
- v22 단독 검사: `Trickal Fan Game > Effects > Verify Reviewed Combat Effects`(`ReviewedCombatEffectsVerification.Verify`).
  2026-10-20 배치 종료 코드 0, `Slam falling flash v22 passed` 확인(로그 `game/Logs/SlamFallFlashV22Verification.log`).
- 2026-10-20 사용자 수동 확인 후 수용(세로 방향 포함).
- 상세 범위: [작업 기록](../art-prompts/crayon-hero-slam-v15.md)의 v22 항목.

- 자동 검사: `Trickal Fan Game > Effects > Verify Reviewed Effects With Combat Regressions`.
- 배치: `TrickalFanGame.Editor.ReviewedCombatEffectsVerification.VerifyWithRegressionsBatch`.

### 날먹보호막 방어막 버블

2026-10-20: `PlayerPowerEffects`가 날먹보호막으로 얻은 방어막 몫을 따라가며 플레이어 그림 위(정렬 +2)에 `ShieldBubble`을
그린다. 셰이더 `Resources/CombatEffects/ShieldBubble.shader` 하나로 막·가장자리·하이라이트·피격 파문·터짐을 그린다.
0.25초 동안 부풀어 나타나고, 피격 시 0.45초 파문, 남은 몫이 1칸 이하면 초당 3.5회 점멸, 0이 되면 0.35초 동안 터진다. 2026-10-20 사용자 Play 확인 후 수용.

- Edit Mode 미리보기: `Trickal Fan Game > Effects > Preview Shield Bubble` → `Open / reset Scene preview`.
  방어막 칸 수·피격 간격, 바닥 배경/막/가장자리/하이라이트/파문 레이어, 시간 슬라이더, 재생 속도를 조절한다.
- 단독 검사: `Trickal Fan Game > Effects > Verify Shield Bubble`(`ShieldBubbleVerification.Verify`).
- 회귀: `ShieldBubbleVerification.VerifyWithRegressionsBatch`(Power-1 권능 규칙, 개발 패널 포함).
- Play 확인: `F1 > — Power (R) — > Drop 날먹보호막 (4)` 획득 → `Fill gauge` → `R`. 패널의 `Freeloader shield` 줄과
  `Hit 1 heart (shield bubble)` 버튼으로 파문·점멸·터짐을 본다.

### 광기의 가면 피해 오라 표시

2026-10-20: `PlayerDamageAura`가 플레이어 아래 바닥(정렬 -55, 그림자 아래)에 `DamageAuraField`를 그린다.
셰이더 `Resources/CombatEffects/DamageAura.shader` 하나로 채움·물결·출렁이는 가장자리·틱 링을 그리며,
가장자리는 피해 반경의 0.895~0.985배 사이에서만 움직인다. 0.25초 페이드, 사망·Run 종료 시 사라진다.
틱 링은 0.8초 동안 원형 붓질로 퍼진다. 앞쪽이 가장 빨갛고 꼬리는 틱마다 다른 붓결로 옅어지며, 반경 43%까지 0.08초에
퍼진 뒤 급히 느려져 가장자리를 지나며 사라진다. 2026-10-20 사용자 Play 확인 후 수용.

- Edit Mode 미리보기: `Trickal Fan Game > Effects > Preview Damage Aura Field` → `Open / reset Scene preview`.
  반경·스택·틱 간격, 바닥 배경/채움/물결/가장자리/틱 링 레이어, 시간 슬라이더, 재생 속도를 조절한다.
- 단독 검사: `Trickal Fan Game > Effects > Verify Damage Aura Field`(`DamageAuraFieldVerification.Verify`).
- 회귀: `DamageAuraFieldVerification.VerifyWithRegressionsBatch`(Phase G-6 오라 규칙, 개발 패널 포함).
- Play 확인: `F1 > — Artifact — > Show artifact drops > Drop 광기의 가면`. 패널에 `Mask aura` 줄이 나온다.
- 로그: `game/Logs/LayeredSlamV21Verification.log`.
- 2026-10-08 위 배치 실행 종료 코드 0, `Layered slam v21 passed`·`Reviewed effects combat regressions passed.` 확인.
- 수동 미술 검수: `Trickal Fan Game > Debug > Open Boss Test Room` → Play →
  `Boss 3 - Crayon Hero` 선택. 일반·각성 내려찍기를 중앙·벽 근처와 좌우·대각선으로 확인한다.
  경고 경로보다 0.25유닛 낮은 접지선, 0.7초 최대 유지, 바닥의 앞뒤 확산, 작은 파편의 낙하·소멸을 확인한다.
  특히 벽 상단의 잘림, 극단적으로 짧은 경로의 잘린 실루엣과 각성 3중 합성 가독성은 실제 Play 검수 전이다.
  자동 검증 통과를 미술 검수 완료로 처리하지 않는다.

아래 v14 이하의 현재 적용 문구는 당시 기록이다. 최신 적용은 v21이다.

2026-10-07 v14: 전체 축소를 제거하고 검광 높이를 유지한다. 경로 길이만 벽 앞까지 맞추며,
끝부분과 실제 픽셀의 방 경계 근처 0.8유닛 구간을 서서히 투명하게 표시한다.
아래로 0.25유닛 이동과 최대 프레임 0.7초 유지는 유지한다. 현재 적용은 v14다.
Boss Test Room에서 일반·각성 내려찍기가 벽 근처에서도 높이를 유지하며 자연스럽게 사라지는지 확인한다.
최신 로그: `output/vfx-review-v1/unity-slam-independent-height.log`.

2026-10-07 v13: 검광을 0.25유닛 아래로 이동하고, 방 안에 전체 이미지가 들어가도록
비율을 보존해 최대 크기를 맞춘다. 셰이더로 맵 경계에서 잘라내던 처리를 제거했다.
Boss Test Room에서 중앙·벽 근처, 일반·각성 내려찍기의 끝과 윗부분이 잘리지 않는지 확인한다.
최신 로그: `output/vfx-review-v1/unity-slam-full-room-fit.log`. 현재 적용은 v13이다.

2026-10-07 v12: 검광의 지면 기준선을 실제 경고 LineRenderer의 시작·끝 좌표에 직접 연결했다.
본체 간격으로 별도 경로를 만드는 대신 일반·각성 각 경고의 고정된 위치·방향을 그대로 사용한다.
Boss Test Room에서 경고 선을 본 뒤 타겟을 이동해도 내려찍기가 예고된 경로에 표시되는지 확인한다.
최신 로그: `output/vfx-review-v1/unity-slam-path-alignment.log`. 현재 적용은 v12다.

2026-10-07 v11: 용사용 지면 충격을 제거하고 검광을 좌우 반전했다. 시작점을 본체 쪽으로 당겼으며
공격 포즈는 정지 중에도 조준 방향을 바라본다. 현재 적용은 v11이며 아래 v10·v9는 이전 이력이다.
`Trickal Fan Game > Debug > Open Boss Test Room`에서 일반·각성 용사용 차징 중 타겟을
좌우로 이동하여 바라보기, 내려찍기 좌우 방향과 본체에 가까워진 시작점을 확인한다.
최신 자동 검증 로그: `output/vfx-review-v1/unity-slam-facing-verification.log`.

2026-10-06 v10: v9의 검광 도형·지면 충격 반복이 검수 반려되어 두 스프라이트 시트를 새로 제작했다.
현재는 `slam-light.png`의 최대 프레임을 0.7초 고정하고 `slam-ground.png`를 몸 앞에 한 번 표시한다.
지면 파편을 방 길이에 따라 반복하거나 확대하지 않는다. 웹 검수 v10에서 두 레이어를 개별 확인한다.
새 시트·셰이더·전투 회귀 검증이 통과했다(종료 코드 0).
최신 로그: `output/vfx-review-v1/unity-painted-slam-verification.log`.
아래 v9 기록은 이전 구현 이력이며 현재 적용은 v10이다.

2026-10-06 v9: 용사용 내려찍기의 검광과 지면 충격을 별도 레이어로 합성했다.
검광은 0.1초 내려온 뒤 최대 크기를 0.7초 유지하며 0.22초 동안 사라진다.
지면 파편은 작은 조각을 이어 표시해 방 길이에 따라 커지지 않는다. 다음 Play부터 적용된다.
검수 페이지의 `07 용사용 · 검광 + 지면 충격`에서 두 표시를 각각 켜고 끌 수 있다.
자동 검증 및 회귀가 통과했다(종료 코드 0). 로그는
`output/vfx-review-v1/unity-layered-slam-verification.log`다.
`Trickal Fan Game > Debug > Open Boss Test Room`에서 크레용사용을 선택하고 Play하여
일반·각성 내려찍기의 높이, 최대 크기 유지, 파편 크기와 왼쪽·대각선 방향을 검수한다.

2026-10-06 검수본 v4를 런타임에 연결했다. 프리팹·씬 Setup을 다시 실행할 필요 없이 다음 Play부터 적용된다.
[선택 에셋·적용·검증 기록](../art-prompts/reviewed-combat-effects.md)을 참조한다.

- 자동 검사: `Trickal Fan Game > Effects > Verify Reviewed Combat Effects`.
- 관련 전투 회귀 포함: `Trickal Fan Game > Effects > Verify Reviewed Effects With Combat Regressions`.
- 배치: `-executeMethod TrickalFanGame.Editor.ReviewedCombatEffectsVerification.VerifyWithRegressionsBatch`.
  Unity 6000.3.22f1에서 종료 코드 0 및 `Reviewed effects combat regressions passed.`를 확인했다.
  로컬 로그는 `output/vfx-review-v1/unity-effects-verification.log`이다.

Play 화면 검수:

1. Game Scene(`Assets/Scenes/SampleScene.unity`)을 Play한다. 피해를 받은 뒤 `F1 > — Player — > Full HP`로
   발 위치의 초록빛·상승 하트를 확인한다. 만피에서는 효과가 나오지 않는다.
2. SP를 소비한 뒤 `F1 > — Player — > Full SP` 또는 실제 SP 획득으로 파란 입자의 몸 중심 흡수와
   가까워질수록 옅어지는 표시를 확인한다. 회복이 연속되어도 회오리가 중복되지 않는다.
3. 저학년 스킬 투사체가 적에게 닿으면 금빛 원형 폭발이 나오고, 벽·수명 종료에는 나오지 않는지 확인한다.
4. 일반 적을 공격하면 빨간 윤곽과 반투명 빨간 점멸이 보이고, 플레이어 피격의 기존 무적 점멸은 유지되는지 확인한다.
5. 돌진 적 예고에 주황 반투명 바탕과 넓은 빨간 화살표 3개가 같은 속도로 순환하는지 확인한다.
6. `Trickal Fan Game > Debug > Open Boss Test Room`에서 새마음금고 점프의 평평한 착지 그림자를 확인한다.
   크레용사용을 선택하면 근접 검격과 지면 내려찍기를 확인할 수 있다. 용사용 대시는 경로 예고를 표시하지 않는다.
7. 캐릭터를 가리는 정도, 방 이동·전투 취소 후 잔여 효과, 일시정지 시 정지를 확인한다.

자동 검사는 통과했으며, 위 Play 화면의 가독성 검수는 사용자 확인 전까지 완료로 표시하지 않는다.

2026-10-06 v5: 크레용사용 근접 검격을 약 1.43배 확대했고 내려찍기는 별도 직선 검광 시트로
분리했다. 경로 예고는 높이를 채우는 굵은 빨간 화살표이며, 보스 본체 크기에 맞춰 더 넓어진다.
동일한 관련 전투 회귀 배치가 성공했고 종료 코드 0을 확인했다.
로그: `output/vfx-review-v1/unity-effects-v5-verification.log`. 로컬 검수 페이지
`http://127.0.0.1:8765/review.html`의 앞 세 카드와 `검수 프레임`에서 수정본을 비교한다.

### 사용자 추가 아트워크 — 2026-10-08

- `Assets/Resources/UserArtwork/erpin-high-grade.png`: 사용자가 제공한 에르핀 고학년 원본. `UserArtwork.HudIcon(3)`을 통해 Game HUD의 Q 스킬 아이콘으로 사용한다. 전투 중 돌진·충돌 애니메이션은 기존 에셋을 유지한다.
- `Assets/Resources/UserArtwork/goldi.png`: 사용자가 제공한 골디 원본. Shop-1(2026-10-08)부터 골디 상점의 상점지기와 화면 초상화로 쓴다(`manifest.json`의 `connected`는 `true`). 캐릭터 정의·드롭에는 등록하지 않는다.
- 정적 확인: 두 이미지의 SHA-256이 제공된 원본과 일치하고, PNG 44개와 신규 `.meta`, JSON 매니페스트 및 HUD 참조를 확인했다. 이번 변경 파일의 `git diff --check`도 통과했다.
- 자동 검증: Unity 6000.3.22f1의 `TrickalFanGame.Editor.UserArtworkVerification.Verify` 배치를 시도했으나, 종료 코드 1 및 성공 로그 부재로 검증 완료로 처리하지 않았다.
- 수동 확인: Edit Mode에서 `Trickal Fan Game > Artwork > Verify User Artwork` 실행 시 `User artwork verification passed: 44 PNGs` 로그와 미리보기의 새 에르핀 아이콘을 확인한다. Game Scene Play에서 우하단 Q 스킬 아이콘이 제공 이미지로 표시되고, 사용 가능·쿨타임 상태 표시가 유지되는지 확인한다. 골디는 골디 상점(위 Shop-1 수동 확인)에서 확인한다.

### 골드 픽업 아트워크 — 2026-10-14

- `Assets/Resources/UserArtwork/gold-pickup.png`: 사용자가 제공한 황금 잎사귀 메달 원본(1265×1243, 투명 배경). 바닥 골드 픽업(`ElifPickup.prefab`)이 `RunResourcePickup.Awake`에서 `UserArtwork.ApplyResourcePickup`으로 이 그림을 쓴다. 표시 크기는 하트·SP 캡슐과 같은 `ResourcePickupWorldSize`(0.5)이며 충돌체와 프리팹은 바꾸지 않았다. 열쇠·폭탄 픽업은 임시 원형을 유지한다.
- 이에 따라 `Verify User Artwork`의 기대 PNG 수는 45개이고, 성공 로그는 `User artwork verification passed: 45 PNGs`로 시작한다.
- 자동 검증: `UserArtworkVerification.Verify` 배치 통과(종료 코드 0, 2026-10-14).
- 수동 확인(사용자 확인 완료, 2026-10-14): Game Scene Play에서 금광석·상자·방 클리어 보상으로 바닥에 떨어진 골드가 메달 그림으로 보이고, 밀리기·획득·99 한도 동작이 그대로인지 확인한다.

### 아티팩트·스펠 아트워크 4종 — 2026-10-19

- 사용자가 제공한 원본을 아이템 ID 이름으로 `Assets/Resources/UserArtwork/`에 넣었다: 칸타의 팽이(`artifact-kanta-top`), 칸나의 대포(`artifact-kanna-cannon`)는 투명 배경 아티팩트, 에슈르의 마도서(`single-spell-eshur-grimoire`), 앨리스의 타로카드(`single-spell-ellis-tarot-card`)는 정사각 카드 스펠 그림이다. 코드 변경 없이 `UserArtwork.Load(ItemId)`가 HUD·일시정지 목록·보상 카드·상점·스펠 슬롯·바닥 픽업에 쓴다.
- 이에 따라 `Verify User Artwork`의 기대 PNG 수는 49개, 그림이 연결된 아이템 정의는 34개다.
- 스펠 카드 모서리 반경을 한 변의 5.5%에서 12%로 키웠다(`ItemArtwork.shader`의 `radius`, 2026-10-20). 흰 테두리도 같은 곡선을 따르며 모든 스펠 카드에 적용된다. 미리보기: `game/Logs/user-artwork-preview.png`.
- 자동 검증: `UserArtworkVerification.Verify` 배치 통과(종료 코드 0, 2026-10-19).
- 수동 확인: Game Scene Play에서 `F1` 개발 패널 `— Artifact —`의 `Drop`으로 칸타의 팽이·칸나의 대포를, `— Spell slot —`의 `Drop`으로 에슈르의 마도서·앨리스의 타로카드를 떨어뜨려 바닥 그림, 획득 후 HUD·스펠 슬롯 그림과 흰 테두리를 확인한다.

## 요정왕국 신규 에셋 45장 연결 (2026-10-10)

- 나무는 새 세로형 원화를 사용하며 표시 1×2칸, 충돌은 아래 1×1칸 하나다. Layout 가져오기와 Setup 재실행에도 유지한다. [원화 프롬프트·검증 기록](../art-prompts/two-cell-tree.md). 위 검증 메뉴는 나무의 표시 크기·바닥 정렬·상단 통과도 검사한다. 이번 나무 변경의 배치 검증은 기존 Editor 실행 상태에서 종료 코드 1로 미실행되어 Edit Mode 메뉴 실행과 Play 화면 확인이 남아 있다.

- 원본 PNG: `game/Assets/Art/Drafts/FairyKingdom/`. 빌드 포함 참조 카탈로그: `Assets/Resources/FairyKingdomArtwork/Catalog.asset`.
- 구성/재적용: Edit Mode에서 `Trickal Fan Game/Artwork/Apply Fairy Kingdom 45 Sprites`. 기존 프리팹·Game Scene의 표시 참조를 갱신하고 45개 표시용 프리팹과 미리보기 씬을 구성한다. 미저장 Untitled Scene은 먼저 저장한다. 기존 동작 Setup을 다시 실행해 임시 그림으로 돌아갔다면 이 메뉴를 마지막에 실행한다.
- 전용 검증: `Trickal Fan Game/Artwork/Verify Fairy Kingdom 45 Sprites`. 45개 스프라이트·프리팹, 동적 장애물·상자 상태·폭탄 전환과 표시 갱신 전후 충돌 영역·root scale을 검사한다.
- 실제 게임 확인: `Assets/Scenes/SampleScene.unity`를 열고 Play. 기존 F1 개발 패널의 상자·장애물 생성과 아티팩트 Drop으로 상자 열기, 파괴·불타는 나무, 물줄기·번개·독·화상·감전을 확인한다. 해당 기능의 피해 규칙과 충돌 크기는 이번 에셋 연결에서 바꾸지 않았다.
- 전체 미술 보기: `Assets/Scenes/FairyKingdomArtworkPreview.unity`. 45장을 한 화면에서 확인하는 별도 씬이며 실제 플레이 씬이나 빌드 시작 씬이 아니다.
- 표시용 프리팹: `Assets/Prefabs/FairyKingdomArtwork/`. 누루링은 대응 게임 로직이 아직 없어 이 폴더의 표시용 프리팹으로만 제공된다. 함정 7종과 독가스는 Trap-0부터 `Assets/Prefabs/Traps/`의 게임 Prefab이 같은 원화를 쓴다. 임의의 공격·피해·생성 규칙은 추가하지 않았다.
- 현재 단일 프레임 연결이다. 부스러기 쫄따구는 3가지 그림을 소환 순서에 따라 사용하고 사망 시 그림 효과만 표시한다. 사망 폭발 피해 규칙은 새로 구현하지 않았다. 새 프레임 추가 전까지 해당 적의 기존 다른 그림용 이동·공격 프레임 컴포넌트는 보존하되 비활성화한다.
- 돌진형(`ChargingEnemy`)과 원거리·저격형(`RangedEnemy`, `HighBloodSugarFairy`)은 초안 그림을 연결하지 않고 기존 Idle·걷기·공격 에셋을 유지한다. `RangedEnemy`에 표시 컴포넌트를 붙이면 variant인 저격형까지 덮어쓰므로 베이스에도 붙이지 않으며, 전용 검증이 이를 검사한다.
- 산사모-순수(`QuickRangedFairy`)는 2026-10-13부터 초안 원화 `sansamo-pure`를 단일 프레임으로 쓴다. 표시 컴포넌트는 variant 자신에만 붙이고 임시 파란 색조는 뺐다. 표시 폭은 Prefab의 `FairyKingdomArtworkView.localWidth`(0.7, 산사모-활발과 같은 키 약 1.2)로 조절하며 충돌 영역은 그대로다. 2026-10-19에 걷기·꽃 발사 모션을 추가했다(아래 "산사모 순수 걷기·꽃 발사" 절).
- 자동 실행: `TrickalFanGame.Editor.FairyKingdomArtworkSetup.ApplyAndVerifyBatch` (`-batchmode -quit`), `TrickalFanGame.Editor.FairyKingdomArtworkVerification.VerifyWithCombatRegressionsBatch` (`-batchmode -quit`), `TrickalFanGame.Editor.FairyKingdomArtworkPlayVerification.RunBatch` (`-batchmode`, **`-quit` 제외**). Play 검증은 전용 미리보기 씬과 격리된 probe만 사용하고 종료 코드를 반환한다.
- 상세 결과와 Unity 렌더: `output/asset-integration/`. 자동 검증은 사용자 Play 미술 승인을 대신하지 않는다.

### 플레이어·적·보스 공통 상태이상 애니메이션 (2026-10-10)

- 독·화상·감전의 색상 오버레이를 `FairyKingdomStatusArtwork`의 개별 조각 프레임으로 교체했다. `Resources/StatusEffects/`의 투명 시트 3장과 `animation.json`이 빌드에 포함된다. `EnemyStatusEffects`는 Health 대상에 공통 부착되며 플레이어도 동일하게 표시한다. 기존 피해·중첩·감속 규칙은 유지한다.
- 각 캐릭터 SpriteRenderer의 월드 높이·폭·발 위치로 효과 크기와 위치를 계산하고 부모 배율을 보정한다. 큰 보스와 크기가 변하는 플레이어도 같은 비율을 유지한다. 세 상태는 위치를 엇갈리게 하고 독은 기포 상승, 감전은 점멸 후 완전한 휴지기를 둔다.
- Edit Mode 검증: `Trickal Fan Game/Artwork/Verify Shared Status Animations`. 기대 로그 `Shared status animation verification passed`. 24프레임의 72개 조각, 아홉 위치, 독 상승·감전 휴지기, 캐릭터 배율·자식 표시·상태 해제·원본 색상 보존을 검사한다.
- 배치 진입점: `TrickalFanGame.Editor.StatusEffectAnimationVerification.VerifyWithRegressionsBatch` (`-batchmode -quit`). 새 검증과 기존 Passive-1·Artifact-2 검증을 실행한다. 이번 실행은 기존 Unity 인스턴스의 프로젝트 잠금으로 미실행했다. 런타임과 Editor 전체 정적 컴파일은 각각 종료 코드 0으로 통과했다. Play 미술 검수는 남아 있다.
- Play 수동 확인: SampleScene에서 플레이어·일반 적·보스의 Hierarchy 오브젝트를 선택한 뒤 `Trickal Fan Game/Artwork/Apply Status Preview To Selected Characters (Play)`. 선택 대상에 10초간 실제 세 상태를 적용한다(검수용 독/화상 피해 비율 0.0001, 감전 감속 10%). 크기 비례와 동시에 표시되는 위치, 기포 상승, 감전이 완전히 사라졌다 다시 나타나는지, 만료 후 사라지는지 확인한다.
- 상세 기록과 실행 로그: `output/status-effects/2026-10-10/README.md`.
- 공격 모션 확대 수정: 이펙트 크기는 현재 공격 그림 대신 평상시 몸체를 기준으로 하고 공격 연출 배율을 제외한다. 실제 캐릭터 크기 변경은 반영한다. 후속 `StatusEffectAnimationVerification.Verify` 배치에서 공격 중 첫 적용·공격 종료·실제 2배 성장 회귀를 포함해 통과했다(`output/status-effects/2026-10-10/attack-size-verification.log`, 성공 종료 로그 0). 실제 Play 미술 확인은 별도다.

### 공용 바닥 그림자 (2026-10-10)

- 다음 Play부터 `GroundShadow`가 플레이어·적·보스·파괴/고정 장애물·상자·자원/HP/SP/아이템 픽업·설치 폭탄·상점 NPC에 자동으로 붙는다. 신규 생성과 방 재활성화에도 적용되며 별도 Setup 실행은 필요 없다. 구덩이·바닥 효과·발사체·UI에는 자동 부착하지 않는다.
- 64×64 부드러운 타원 마스크 하나를 공유한다. 기본 진하기 0.28, 두께/너비 비율 0.28. `GroundShadow` Inspector의 `Width Multiplier`, `Thickness`, `Opacity`, `Offset`으로 조절한다. 개별 설정을 저장하려면 해당 프리팹 root에 컴포넌트를 추가해 값을 지정한다. 자동 부착은 이미 있는 설정을 보존한다.
- 그림자는 원화 자식과 분리하여 바닥(-100) 위·몸체 아래(-50)에 표시한다. 나무는 높이 2칸과 별개로 하단 충돌 칸을 기준으로 맞춘다. 이동·크기 변화와 획득·파괴·비활성화를 따라가며, 피격 색상과 몸체 애니메이션에 영향받지 않는다. 비행 플레이어는 기존 비행 그림자만 표시하고 같은 마스크를 공유한다.
- Edit Mode 메뉴: `Trickal Fan Game/Artwork/Verify Common Ground Shadows`. 배치: `TrickalFanGame.Editor.GroundShadowVerification.Verify` (`-batchmode -quit`). 공유 마스크·중복 방지·나무 하단 정렬·정렬 순서·충돌 보존·이동/배율·사망·비행 중 중복 방지를 검사한다.
- Play 배치: `TrickalFanGame.Editor.GroundShadowPlayVerification.RunBatch` (`-batchmode`, **`-quit` 제외**). 실제 게임 프리팹 15종의 자동 연결·재활성화와 구덩이 2종 제외를 검사하고 종료한다. 사용자 씬을 저장하지 않는 배치 전용 진입점이다.
- Unity 6000.3.22f1에서 새 Edit/Play 검증 및 `TrickalFanGame.Editor.Week22Flight0Verification.Verify` 회귀가 모두 통과했다. Play와 비행 배치의 실제 종료 코드 0, Edit 배치 로그의 성공 메시지와 return code 0을 확인했다. 로그: `output/ground-shadow-verification.log`, `output/ground-shadow-play-verification.log`, `output/ground-shadow-flight-regression.log`. 관련 소스의 `git diff --check`, UTF-8 및 새 스크립트 `.meta` 검사도 통과했다.
- 실제 미술 검수는 남아 있다. `Assets/Scenes/SampleScene.unity` Play에서 플레이어 발밑, 나무/돌/상자, 떨어진 픽업, 상점 NPC를 확인한다. F1 개발 패널에서 상자·장애물 생성 및 `— Artifact —`의 `Drop`으로 `시스트의 가짜 날개`를 얻어 그림자가 겹치지 않는지 확인한다. 방 이동 후 그림자 중복 여부, 나무 위 칸 통과, 파괴/획득 뒤 사라짐, 큰 보스·플레이어 크기 변화 시 접지 위치와 진하기를 확인한다.

### 연결형 구덩이 타일 확인

- 적용 에셋: `Assets/Resources/PitTiles/Atlas.png`. `RoomPit`는 Collider 범위와 이웃 구덩이를 기준으로 `PitTileArtwork`가 타일을 표시한다. SecretPit는 별도다.
- 미리보기: Edit Mode에서 `Trickal Fan Game/Artwork/Open Connected Pit Tile Preview`. `Assets/Scenes/PitTileArtworkPreview.unity`를 생성·열고 1칸·ㄱ·ㄷ·ㅁ·ㄹ·ㅡ·ㅣ·ㅏ 모양을 Game 뷰에서 확인한다. 열기 전에 변경된 Scene 저장 여부를 묻는다.
- 자동 검증: `Trickal Fan Game/Artwork/Verify Connected Pit Tiles`, 배치 메서드 `TrickalFanGame.Editor.PitTileArtworkVerification.ApplyAndVerifyBatch`. 배치는 검증·미리보기 Scene 저장·Unity PNG 렌더를 수행한다.
- 기대 로그: `Connected pit tile verification passed`. 8가지 연결, 안쪽 모서리·대각선 접촉, 큰 Collider의 내부, 재생성 중복과 충돌 범위 보존을 검사한다.
- 실게임 수동 확인: SampleScene Play → F1 → `— Layout —` → `Show layouts` → `Force wide-pit-bridges`. 연결부에 테두리가 생기지 않고 보행은 막히며 투사체는 통과해야 한다. 실제 Play 미술 검수는 별도로 진행한다.
- 원화·실제 렌더·재현 방법: [구덩이 타일 기록](../art-prompts/pit-tiles-v1/README.md).

### 구덩이 v2 — ㄹ·3×3 이음새 검수

현재 RoomPit 표시는 v1 사분면 Atlas 대신 연결된 Collider 윤곽 전체를 단일 Sprite로 합성한다. 경계 원화는 `Resources/PitTiles/BoundaryRibbon.png`, 내부 원화는 `CavernDepth.png`다. `scripts/export-pit-tiles.cjs`는 v1 기록용이며 현재 원화를 덮어쓸 필요가 없다.

- 전체 10개 모양: `Trickal Fan Game/Artwork/Open Connected Pit Tile Preview`.
- ㄹ·꽉 찬 3×3 확대: `Trickal Fan Game/Artwork/Open Pit Lieul and 3x3 Review` → `Assets/Scenes/PitContourFocusPreview.unity`의 Game 뷰.
- 검증: 기존 `Trickal Fan Game/Artwork/Verify Connected Pit Tiles`. 배치 메서드는 `TrickalFanGame.Editor.PitTileArtworkVerification.ApplyAndVerifyBatch`, 기대 로그는 `Continuous pit contour verification passed`.
- 기준: 여러 Collider로 나누거나 합쳐도 같은 모양의 픽셀이 같아야 한다. 테두리는 칸마다 끊기지 않고 안쪽·바깥 모서리를 돌아야 하며, 3×3 내부에 암벽 질감이 남아야 한다. ㅁ 중앙은 투명한 걸을 수 있는 땅이다.
- 실제 렌더·원화·설정·검수 기록: [구덩이 v2](../art-prompts/pit-tiles-v2/README.md).

### 에셋별 그림자 검수 페이지 (2026-10-10)

- `output/ground-shadow-review/index.html`은 현재 게임 프리팹·상태·아이템 76종의 정지 모습을 보여준다. Unity에서 실제 바닥, 몸체, `GroundShadow`를 함께 렌더링한 기본 이미지와 분리 레이어를 사용한다. 이동·공격 애니메이션 및 실제 방 배치는 별도 Play 검수 대상이다. 프리팹에 남아 있는 임시 표시도 그대로 나온다.
- 에셋을 선택해 너비 배율·두께·위치 X/Y·진하기를 개별 조절한다. +X는 오른쪽, +Y는 위쪽이며 위치 1은 Unity 1단위다. 조절 시 분리 레이어로 합성하고, 기본값/초기화 상태는 Unity 원본 렌더를 표시한다. 변경값은 브라우저에만 보관되며 `조절값 복사` 또는 `조절값 JSON 저장`으로 전달한다. 게임 설정에는 자동 반영되지 않는다.
- 실제 게임 설정은 Edit Mode에서 대상 프리팹 root에 `GroundShadow`를 추가하고 Inspector 값을 저장한다. Play 중 자동으로 붙은 컴포넌트의 값은 Play 종료 후 사라진다. 사용자 검수한 67종은 `Assets/Resources/GroundShadowProfiles.json`에서 ID별 수치를 읽는다. 부스러기 색상·장애물 종류·상자 개폐·아이템/NPC 변화도 자동으로 선택한다. 공용 설정 대상의 개별 Inspector 값을 영구 지정하려면 `Use Shared Profile`을 끄고 프리팹에 저장한다.
- 다시 만들기: Unity 배치 전용 `TrickalFanGame.Editor.GroundShadowPreviewExporter.ExportBatch` (`-batchmode -quit`, 그래픽 렌더가 필요하므로 `-nographics` 제외) 실행 후 `python scripts/build-ground-shadow-review.py`. Python에는 Pillow가 필요하다. 생성기는 HTML, 대표 모음 `overview.png`, 전체 모음 7장을 만든다. 원본 씬·프리팹은 저장하지 않는다.
- 확인 근거: Unity 6000.3.22f1 배치 종료 코드 0 (`output/ground-shadow-review-export.log`), 76종 × 4개 레이어 생성, 브라우저 검색·진하기/위치 조절·초기화 확인. 최종 미술 판단 및 개별 값의 게임 반영은 사용자 검수 후 진행한다.

### 확정한 에셋별 그림자 수치 반영 (2026-10-10)

- 사용자가 전달한 67종의 너비 배율·두께·위치·진하기를 `Assets/Resources/GroundShadowProfiles.json`에 저장했다. 76종 중 목록에 없는 9종은 기존 설정을 유지했다. 변경된 기본값으로 실제 Unity 렌더 및 검수 페이지를 갱신했다.
- 고정 적/보스 및 반죽·크림 14개 프리팹 root의 `GroundShadow.Profile Id`로 이름 변경에도 유지되는 참조를 구성한다. 동적 표시 대상은 실제 컴포넌트의 ID/상태로 선택한다. 수치 적용은 상태 ID가 바뀔 때만 수행하며, 수동 Inspector 조절은 같은 상태 동안 유지된다. `Use Shared Profile`을 끄면 상태가 바뀌어도 수동 설정을 보존한다.
- 연결 재실행 메뉴: `Trickal Fan Game/Artwork/Apply Reviewed Ground Shadow Profiles`. 배치: `TrickalFanGame.Editor.GroundShadowProfileSetup.ApplyAndVerifyBatch` (`-batchmode -quit`, 렌더 필요). 14개 프리팹만 저장하며 런타임 그림자 자식은 저장하지 않는다. 씬은 저장하지 않는다.
- 상태 전환 검증 메뉴: `Trickal Fan Game/Artwork/Verify Reviewed Ground Shadow Profiles`, 배치: `TrickalFanGame.Editor.GroundShadowProfileSetup.Verify` (`-batchmode -quit`). 같은 오브젝트의 부스러기 3색, 상자 6상태, 이름 변경 후 참조, 수동 설정 보존과 프리팹 자식 중복 방지를 확인한다. `output/ground-shadow-profile-transitions.log` 성공 종료 코드 0.
- `output/ground-shadow-profile-apply.log`에서 기존 공용 그림자 검증 및 76종 렌더 성공/종료 코드 0을 확인했고, 출력 manifest와 사용자 수치의 67종 × 5필드 일치 및 나머지 9종 불변도 검사했다. 실제 방에서 움직임·파괴·획득을 포함한 최종 Play 미술 검수는 별도다.

- 후속 `GroundShadowPlayVerification.RunBatch`에서도 15종 생성·재활성화 및 구덩이 2종 제외 검증 성공 로그를 확인했다 (`output/ground-shadow-profile-play.log`).

### 그림자·2칸 나무의 공용 원화 연결

그림자 미리보기와 상태별 선택에 필요한 요정왕국 원화 45장, Resources 카탈로그, 공용 표시 코드와 기존 게임 프리팹 연결을 포함한다. 표시용 프리팹은 `Assets/Prefabs/FairyKingdomArtwork/`, 별도 미리보기 씬은 `Assets/Scenes/FairyKingdomArtworkPreview.unity`다. `Trickal Fan Game/Artwork/Verify Fairy Kingdom 45 Sprites`로 원화 참조와 나무 1×2 표시·하단 1×1 충돌을 확인한다. 재구성 메뉴 `Trickal Fan Game/Artwork/Apply Fairy Kingdom 45 Sprites`는 씬·프리팹을 저장하므로 기존 변경을 확인한 뒤 사용한다. 구덩이는 기존 연결 윤곽 렌더를 우선하며 원화 표시로 덮어쓰지 않는다. 방 Layout·상태이상 프레임 구현은 이 커밋에 포함하지 않는다.

### 그림자 재조정·스펠 공통 설정 (2026-10-11)

- 사용자 수정 수치 14종을 반영했다. 에르핀 너비 배율은 1.71, 진하기는 0.58이며 나머지 지정 대상도 전달한 값으로 갱신했다.
- 모든 스펠 픽업(기존 스펠·일회용·짱셈스펠)은 `single-spell-afterimage`의 그림자 설정을 공유한다. 너비 배율 1.00, 두께 0.28, 위치 (0.00, -0.25), 진하기 0.79다. 아티팩트의 개별 설정은 유지하며 아이템 ID·종류·게임 규칙은 변경하지 않는다. 공용 값을 바꾸면 새 스펠에도 동일하게 적용된다.
- 배치 `TrickalFanGame.Editor.GroundShadowProfileSetup.VerifyAndExportBatch` (`-batchmode -quit`, 그래픽 필요)에서 스펠 정의 15개·재사용 픽업 재설정·아티팩트 ID 보존·기존 색상/개폐 전환 검증과 76종 실제 렌더를 통과했다. 로그 `output/ground-shadow-spell-tune.log` 종료 코드 0. 미리보기 7개 스펠의 모든 수치가 잔상 설정과 같고, 공용 JSON 변경 대상이 정확히 14종인지 비교했다.


### 샤샤 실시간 물줄기 비교 프로토타입 (2026-10-12)

`F1 > — Artifact — > Show artifact drops > Drop 샤샤의 항아리`로 얻은 뒤 같은 섹션의 `Shasha: realtime water (off = original)`로 새 메시·셰이더·월드 물방울과 기존 이미지를 비교한다. 기본값은 새 효과다. 피해 규칙과 발사 주기는 유지한다. 단독 검증 메뉴는 `Trickal Fan Game > Effects > Verify Shasha Realtime Water Prototype`, 정지 비교 렌더는 `Export Shasha Water Comparison`이다. C# 컴파일과 커밋 전 `ShashaWaterPrototypeVerification.VerifyWithRegressionsBatch`를 확인했다(2026-10-13, 종료 코드 0, `output/shasha-water-precommit.log`). 2026-10-13 사용자 실제 Play 비교에서 개선을 확인했고, 메시·셰이더·독립 파티클 합성을 새 효과·어색한 효과 개선의 우선 제작 방향으로 채택했다. 물다운 표현 보강과 미확인 Play 조건의 개별 검수는 남아 있다. 현재 무난한 효과는 일괄 교체하지 않는다. 구성·정확한 확인 절차·검증 기록은 [샤샤 비교 기록](../art-prompts/shasha-realtime-v1/README.md)을 따른다.

### 샤샤 물결·접촉 포말 미리보기 (2026-10-13)

Edit Mode에서 `Trickal Fan Game > Effects > Preview Shasha Water`를 열고 `Open / reset Scene preview`를 누른다. 별도 Scene 뷰에 임시 Preview Scene을 표시한다. `Length`, `Width`, `Direction`, `Wall contact`로 경로와 접촉을 바꾸고 `Body`, `Droplets`, `Contact foam`으로 레이어를 확인한다. `Burst time (seconds)`는 0~0.4초 탐색, `Playback speed`는 0.05~1배, `Loop playback`은 반복, `Restart`는 시간 초기화다. 본체·접촉 포말의 표시 시간은 게임과 같은 0.12초이고 이후에는 잔여 물방울만 남는다. 정지·시간 역행 때 같은 시드로 입자를 다시 시뮬레이션한다.

창 닫기·Play 전환·리로드 때 임시 리소스를 정리한다. Unity 6000.3 내부 SceneView 연결을 확인하는 어댑터를 사용하므로 Editor 업그레이드 시 미지원 오류가 없는지 확인한다. 현재 실제 배경·캐릭터 및 원본과의 비교는 SampleScene Play의 F1 토글을 사용한다. 시작점 이동 조작·실제 배경 합성은 미리보기 후속 범위다. Scene 뷰 조작과 최종 Play 미술 검수는 아직 확인 대기다.

단독 자동 검사와 정지 렌더: `TrickalFanGame.Editor.ShashaWaterPrototypeVerification.VerifyAndExportBatch`. 렌더는 씬을 교체하는 게임플레이 검사보다 먼저 수행한다. 결과 PNG: `output/art-review/shasha-water/unity-comparison.png`(위: 원본, 아래: 물결 본체·접촉 포말). 입자·이동 검수는 이 PNG로 대체하지 않는다.
### 날씨는 맑음 카드 번개 미리보기 (2026-10-13)

- Edit Mode: `Trickal Fan Game/Effects/Preview Clear Weather Lightning` → `Open / reset Scene preview`.
- 길이·굵기·타격점, 시간 슬라이더·재생 속도·반복·재시작을 조절한다. 선택한 SpriteRenderer 그림만 임시 Scene에 복사해 크기를 비교할 수 있다. 값은 임시이며 에셋을 저장하지 않는다.
- 검사: `Trickal Fan Game/Effects/Verify Clear Weather Lightning` (`TrickalFanGame.Editor.ClearWeatherLightningVerification.Verify`).
- 실제 Play: `F1 → — Artifact — → Show artifact drops → Drop 날씨는 맑음 카드` 획득 후 기본 공격 10회 적중. 화면 상단부터 해당 적까지 가는 번개를 확인한다.
- 상세 범위와 미확인 항목: [작업 기록](../art-prompts/clear-weather-lightning.md).

### 바위 균열 프레임 (2026-10-14)

Edit Mode: `Trickal Fan Game/Artwork/Verify Rock Damage Frames`. 일반·황금·가시 바위의 9개 손상 프레임, 흰색 표시, 지면 기준점·충돌 크기, 네 번째 타격 파괴를 검사한다. Play에서는 일반 바위를 때리고, `F1 → — Obstacle — → gold-rock`, `F1 → — Trap — → Place SpikedRock`으로 나머지 종류를 확인한다. [에셋·프롬프트·검증 기록](../art-prompts/rock-damage-frames.md).

### 착탄 스파크 · 치명타 히트스톱 (2026-10-14)

- Edit Mode: `Trickal Fan Game/Effects/Preview Hit Spark` → `Open / reset Scene preview`. 반경·탄 방향·타격점, 시간 슬라이더·재생 속도·반복·재시작을 조절한다. 값은 임시이며 에셋을 저장하지 않는다.
- 검사: `Trickal Fan Game/Effects/Verify Hit Feedback` (`TrickalFanGame.Editor.HitFeedbackVerification.Verify`).
- 실제 Play: 적을 기본 공격으로 맞혀 스파크를 확인한다. `F1 → — Player — → CRIT 100%`로 이번 Run의 직접 타격을 모두 치명타로 만들면 히트스톱과 약한 카메라 흔들림을 매번 볼 수 있다.
- 상세 범위와 미확인 항목: [작업 기록](../art-prompts/hit-spark.md).

### 폭발 머핀 실시간 폭발 (2026-10-16)

- Edit Mode: `Trickal Fan Game/Effects/Preview Muffin Explosion` → `Open / reset Scene preview`. 피해 반경, 섬광·불덩이·충격파 링·불꽃 조각·연기 레이어, 기준 적 표시, 기존 `circular-explosion` 시트와의 A/B 전환, 0~0.4초 시간 슬라이더·재생 속도·반복·재시작을 조절한다. 값은 임시이며 에셋을 저장하지 않는다.
- 검사: `Trickal Fan Game/Effects/Verify Muffin Explosion` (`TrickalFanGame.Editor.MuffinExplosionVerification.Verify`). 커밋 전 회귀는 `Verify Muffin Explosion With Regressions`(`VerifyWithRegressionsBatch`, 2026-10-16 통과).
- 정지 프레임 렌더: `Export Muffin Explosion Frames` → `output/art-review/muffin-explosion/unity-frames.png`(위: 새 효과, 아래: 기존 시트). 배치는 `VerifyAndExportBatch`이며 그래픽이 필요해 `-nographics` 없이 실행한다.
- 실제 Play: `F1 → — Artifact — → Show artifact drops → Drop 폭발 머핀` 획득 후 기본 공격 8회 적중.
- 상세 범위와 미확인 항목: [작업 기록](../art-prompts/muffin-explosion-realtime-v1.md).

### 폭탄 점멸·폭발 불씨·충격파·그을음 (2026-10-16, v2 2026-10-19)

- Edit Mode: `Trickal Fan Game/Effects/Preview Bomb Burst` → `Open / reset Scene preview`. 음수 시간은 도화선(도화선 길이 슬라이더, 기본 0.75초)이고 0이 폭발이다. 도화선 점멸·폭발 원화(게임과 같은 0.15초 표시)·충격파 링·불씨·그을음 표시, 피해 반경, 도화선~2.6초 시간 슬라이더·재생 속도·반복·재시작(도화선부터/폭발부터)을 조절한다. 값은 임시이며 에셋을 저장하지 않는다.
- 검사: `Trickal Fan Game/Effects/Verify Bomb Burst` (`TrickalFanGame.Editor.BombBurstVerification.Verify`). 커밋 전 회귀는 `Verify Bomb Burst With Regressions`(`VerifyWithRegressionsBatch`, 2026-10-16 통과).
- 정지 프레임 렌더: `Export Bomb Burst Frames` → `output/art-review/bomb-burst/unity-frames.png`(위: 원화 포함, 가운데: 보조 레이어만, 아래: 0.75초 도화선을 12등분한 점멸, 게임보다 크게). 배치는 `VerifyAndExportBatch`이며 `-nographics` 없이 실행한다.
- 실제 Play: 폭탄을 얻어 `F`로 설치하고 0.75초 동안 빨라지는 점멸, 폭발, 바닥 그을음을 본다. 폭발 장애물(도화선 0.5초)도 같은 폭발을 쓰므로 함께 확인한다.
- 상세 범위와 미확인 항목: [작업 기록](../art-prompts/bomb-burst-v1.md).

### 쫄따구 사망 폭발 분홍 폭발 (2026-10-18)

- Edit Mode: `Trickal Fan Game/Effects/Preview Crumb Death Blast` → `Open / reset Scene preview`. 분홍 원화(게임과 같은 0.24초 표시·페이드)·섬광·분홍 구름·충격파 링·젤리 방울·부스러기·연기 표시, 피해 반경, 원화 폭, 0~0.6초 시간 슬라이더·재생 속도·반복·재시작을 조절한다. 값은 임시이며 에셋을 저장하지 않는다.
- 검사: `Trickal Fan Game/Effects/Verify Crumb Death Blast` (`TrickalFanGame.Editor.CrumbDeathBlastVerification.Verify`). 커밋 전 회귀는 `Verify Crumb Death Blast With Regressions`(`VerifyWithRegressionsBatch`, 2026-10-18 통과).
- 정지 프레임 렌더: `Export Crumb Death Blast Frames` → `output/art-review/crumb-death-blast/unity-frames.png`(위: 원화 포함, 아래: 새 레이어만). 배치는 `VerifyAndExportBatch`이며 `-nographics` 없이 실행한다.
- 실제 Play: `F1 → — Room — → Spawn crumb minion (explodes on death)`으로 쫄따구를 소환해 처치하고 0.6초 예고 뒤 폭발을 본다.
- 상세 범위와 미확인 항목: [작업 기록](../art-prompts/crumb-death-blast-v1.md).

## 환경 함정 애니메이션 검증 (2026-10-17)

- Unity 메뉴: `Trickal Fan Game/Artwork/Verify Environment Hazard Frames`.
- 배치 진입점: `TrickalFanGame.Editor.EnvironmentHazardArtworkVerification.Verify` (순수 검사, Setup 재실행 없음).
- Game Scene Play → F1 → `— Trap —`에서 `Place PeriodicSpikes`, `Place Fire`, `Place PoisonMushroom`으로 확인한다.
  버섯 첫 타격은 팽창, 두 번째 타격은 독가스 생성이다. 나무는 `— Obstacle —`의
  `Hold a burn artifact (trees catch fire)`를 켜고 두 번 때리면 발화한다.
- 원화·프레임 좌표 재생성 및 세부 확인: [환경 함정 에셋 기록](../art-prompts/environment-hazards-v1/README.md).
- 불 함정: `Place Fire` 후 세 번 때리면 중간 불→잔불→소멸→식은 돌이 된다. 소멸 시작부터 안전하게 통과하며 재방문해도 식은 돌이 남는다. 물줄기·폭탄도 확인한다.
  새 잔해 자동 검증은 위 메뉴에 포함되어 있다. [불 함정 v2 적용 기록](../art-prompts/environment-hazards-v2/README.md).

## 산사모 순수 걷기·꽃 발사 (2026-10-19)

- 프리팹 연결은 적용되어 있다. 재구성: `Trickal Fan Game/Artwork/Setup Sansamo Pure Motion`.
- Edit Mode 미리보기: `Trickal Fan Game/Artwork/Preview Sansamo Pure Motion` → `Open / reset Scene preview`.
  걷기·꽃 반동을 각각 켜고 끄며 시간·속도·발사 방향·좌우 반전을 조절한다. 원본 Scene은 저장하지 않는다.
- 단독 검사: `Trickal Fan Game/Artwork/Verify Sansamo Pure Motion`.
- 배치: `TrickalFanGame.Editor.SansamoPureMotionVerification.Verify` (Setup 없이 검사). 최종 종료 코드 0.
- Play: F1 → `— Room —` → `Spawn pure Sansamo (walk + flower shots)`. 이동 중 꽃 반동·꽃 출발 탄·연사 후 정지를 확인한다.
- 에셋·프롬프트·검수 대기 항목: [산사모 순수 기록](../art-prompts/sansamo-pure-motion.md).
## 전투 효과음 Sound-0 (2026-10-19)

에르핀 기본 공격·타격·피격과 저학년·고학년 스킬 효과음 8종. 음원은 외부에서 받지 않고 프로젝트에서 합성한다.

- Unity 연결은 적용되어 있다. 재구성: `Trickal Fan Game/Audio/Setup Combat SFX`.
- 단독 검사: `Trickal Fan Game/Audio/Verify Combat SFX`.
- 배치(Setup 포함): `TrickalFanGame.Editor.CombatSfxVerification.SetupAndVerifyBatch`.
- 배치(커밋 전 회귀): `TrickalFanGame.Editor.CombatSfxVerification.VerifyWithRegressionsBatch`.
  고학년 돌진(Phase D)·저학년 스킬(Phase C)·사거리(Range-0)를 함께 돌린다. 기본 공격·돌진·유도탄에 이벤트를
  추가했기 때문이다.
- Play 확인: 기본 공격을 연타해 명중 폭발이 뭉개지지 않는지, Space로 시전 → 4발 → 폭발이 충분히 크게
  들리는지, Q 돌진 중 발소리가 끝까지 유지되고 충돌에서 멈추는지, 피격음이 명중음과 구분되는지 듣는다.
  틱 데미지음은 독이나 피해 오라를 얻어 적에게 지속 피해를 넣으면서 명중 폭발과 구분되는지 확인한다.
  음량은 설정의 SFX 볼륨을 따른다.

### 외부 음원 반입

받은 음원 파일을 게임 경로로 넣을 때는 직접 복사하지 않고 임포터를 쓴다. 리샘플링·무음 잘라내기·레벨 정리·
겹치기를 한 번에 처리하며, 어떤 원본이 어떤 역할에 들어갔는지가 `MANIFEST`에 남는다.

```bash
python tools/sfx-synth/import_sources.py "<원본 폴더>" game/Assets/Audio
```

- 역할별 원본 지정은 `tools/sfx-synth/import_sources.py`의 `MANIFEST`에 있다. 음원을 바꿀 때는 이 표를 고치고
  다시 실행한 뒤 `Setup Combat SFX`를 돌린다.
- `soundfile`(libsndfile 1.2 이상)과 `scipy`가 필요하다. mp3 디코딩과 ogg 인코딩을 libsndfile이 담당하므로
  ffmpeg는 필요 없다.
- 라이선스는 임포터가 확인하지 못한다. 새 음원을 넣으면 `docs/reference/audio-sources.md`의 라이선스 표를 직접 채운다.

### 음원 다시 만들기

`tools/sfx-synth`는 파라미터로 WAV를 합성한다. numpy와 scipy가 필요하다.

```bash
python tools/sfx-synth/render_sfx.py output/sfx --burst=5
```

- 후보 전체와 5연타 버전, 실제 배치대로 겹친 합성 장면이 `output/sfx/<묶음>/`에 나온다.
- 청취 페이지: `python tools/sfx-synth/audition_page.py output/sfx output/sfx/audition.html`.
  WAV를 data URI로 넣은 단일 HTML이라 브라우저로 바로 열어 비교할 수 있다.
- 채택본을 게임에 설치: `python tools/sfx-synth/render_sfx.py x --install=game/Assets/Audio/SFX`.
  `render_sfx.py`의 `CHOSEN` 표가 역할 이름 ↔ 후보 대응을 가진다. 설치 후 `Setup Combat SFX`를 다시 실행한다.
- 소리를 고칠 때는 음원을 다시 구하지 않고 해당 프리셋의 수치(`freq`, `slide`, `decay`, `lpf`, 레이어 `mix`)를
  조절한다. 파라미터 설명은 `tools/sfx-synth/sfx_synth.py`의 docstring에 있다.

## 크레딧 화면 Credits-0 (2026-10-20)

전투 효과음에 CC BY 4.0 음원이 들어오면서 크레딧 표기가 의무가 됐다. 음원 출처와 라이선스를 게임 안에서
보여주는 화면이며, 표기해야 할 내용은 코드가 아니라 `game/Assets/Resources/Credits.json`이 가진다.

- 들어가는 길은 두 개다. 타이틀 화면 `크레딧` 버튼(프로필 등록 전에도 보인다)과 홈 메뉴 `나가기` 아래의
  `크레딧` 버튼이다. 두 버튼 모두 같은 화면으로 가고, 화면의 `뒤로`는 들어온 쪽으로 돌아간다.
- Unity 연결은 적용되어 있다. 재구성: `Trickal Fan Game/Credits/Setup Credits Screen`. Edit Mode에서 실행하며
  `FrontendScene`을 열어 `CreditsPanel`과 두 버튼을 중복 없이 갱신하고, 데이터에 있는 글자를 Frontend TMP
  글꼴에 미리 담는다. 새 글꼴 에셋은 만들지 않는다.
- 단독 검사: `Trickal Fan Game/Credits/Verify Credits Screen`.
- 배치(Setup 포함): `TrickalFanGame.Editor.CreditsScreenVerification.SetupAndVerifyBatch`.
  Setup을 두 번 실행해 중복 오브젝트와 Scene GUID를 확인한 뒤 검사한다.
- 배치(커밋 전 회귀): `TrickalFanGame.Editor.CreditsScreenVerification.VerifyWithRegressionsBatch`.
  Frontend Flow와 Setting-1A를 함께 돌린다. Credits-0이 타이틀·홈 뷰에 필드를 더하고 Frontend 참조 프레임에
  패널을 더하기 때문이다. 화면을 실제로 렌더링하므로 `-nographics`를 쓰지 않는다.
- 검증기가 지키는 핵심 불변조건: CC BY 4.0 음원의 제작자·원본 링크·라이선스 이름·라이선스 링크·`modified`
  고지가 데이터에 있고, 실제로 만들어진 화면 줄에도 모두 들어 있으며, 그 줄이 상자 폭을 넘지 않는다. 하나라도
  빠지면 예외로 실패한다. 성공 로그는 `Credits-0 verification passed`다.
- Play 확인: Frontend Scene Play → 타이틀 `크레딧` → 맨 위 `효과음 - 표기 의무 (CC BY 4.0)` 묶음의 두 줄에
  제작자·freesound 링크·`Attribution 4.0 (modified)`·라이선스 링크가 모두 보이는지, 목록을 스크롤해 CC0·Pixabay·
  자체 제작 묶음이 나오는지, `뒤로`로 타이틀에 돌아오는지 본다. 홈에서 들어갔을 때는 홈으로 돌아와야 한다.

### 크레딧 항목 바꾸기

음원을 바꿀 때 화면 코드는 건드리지 않는다.

1. `tools/sfx-synth/import_sources.py`의 `MANIFEST`를 고쳐 음원을 바꾼다.
2. `game/Assets/Resources/Credits.json`의 해당 항목을 고친다(UTF-8). 한 항목은 `title`, `author`, `source`,
   `licenseName`, `licenseUrl`, `modified`, `usage`, `attributionRequired`를 가진다. 표기 의무가 있는 음원은
   `attributionRequired`를 `true`로 두고 빈 칸을 남기지 않는다.
3. `docs/reference/audio-sources.md`의 라이선스 표를 같이 고친다.
4. 글꼴에 없는 글자가 생길 수 있으므로 `Setup Credits Screen`을 다시 실행한 뒤 검증을 돌린다. CC BY 음원을
   더하거나 뺐다면 `CreditsScreenVerification.RequiredAttribution` 표도 같이 고친다. 그 표가 "이 음원은 반드시
   화면에 있어야 한다"를 뜻하므로, 데이터에서 지우기만 하면 검증이 실패한다.

## 도감 화면 Codex-0 (2026-12-07)

계획과 결정은 `docs/plans/done/39-codex-plan.md`, 배치 시안은 `docs/ui-mockups/codex-v1/`.

- 들어가는 길: 홈 메뉴 `스킬 강화` 아래 `도감`. 화면 왼쪽 위 화살표가 홈으로 돌아간다.
- 재구성: `Trickal Fan Game/Codex/Setup Codex Screen`. Edit Mode에서 `FrontendScene`을 열어 `CodexPanel`과
  홈 `도감` 버튼을 중복 없이 갱신하고, `Assets/Items`의 활성 아티팩트·일회용 스펠·짱셈스펠·권능을 목록에 담고,
  보일 수 있는 글자를 Frontend TMP 글꼴에 미리 담는다. 아이템을 더하거나 이름·설명을 바꾸면 다시 실행한다.
- 단독 검사: `Trickal Fan Game/Codex/Verify Codex Screen`. 캡처: `Trickal Fan Game/Codex/Capture Codex Screen`
  (`output/menu-review/codex-*.png`, 아이템 절반을 얻은 상태).
- 배치(Setup 포함): `TrickalFanGame.Editor.CodexScreenVerification.SetupAndVerifyBatch`. Setup을 두 번 실행해
  중복 오브젝트와 Scene GUID를 확인하고 검사한 뒤 캡처한다. 렌더링하므로 `-nographics`를 쓰지 않는다.
- 배치(커밋 전 회귀): `TrickalFanGame.Editor.CodexScreenVerification.VerifyWithRegressionsBatch`. Menu-2 홈,
  Frontend Flow, Credits-0, Stack-0을 함께 돌린다. 홈 버튼 배치와 `PlayerInventory` 획득 기록이 바뀌기 때문이다.
- 성공 로그는 `Codex-0 verification passed`다.
- 획득 기록은 PlayerPrefs `TrickalFanGame.Codex.Discovered.<ClientProfileId>`에 있다. Play 중 얻은 아이템만
  기록하며 Edit Mode 검증기는 기록을 읽거나 쓰지 않는다.
- Play 확인: Frontend Scene Play → 홈 `도감` → 화면 오른쪽 위 `DEV: CODEX ALL`로 전부 얻은 상태를 만든다.
  `아티팩트`·`스펠`·`권능` 탭을 바꿔 보고, 스펠 탭의 `짱셈스펠` 경계선, 긴 이름(`아멜리아의 E-Pad 클래식`)이
  한 줄인지, 설명이 긴 아티팩트에서 설명 칸을 휠과 끌기로 스크롤할 수 있는지, 격자를 끌어서 스크롤해도 칸이
  선택되지 않는지 본다. `DEV: CODEX CLEAR` 후에는 실루엣과 `???`만 보여야 한다. 게임에서 아이템을 하나 얻고
  메뉴로 돌아오면 그 아이템만 밝혀져 있어야 한다.

## 도움말 화면 Help-0 (2026-12-14)

계획은 `docs/plans/active/42-beta-feedback-patch-plan.md` Help-0.

- 들어가는 길: 홈 메뉴 `도감` 아래 `도움말`. 왼쪽 탭을 누르면 오른쪽에 스크린샷과 설명이 나온다. 마우스를 올리기만
  해서는 바뀌지 않는다.
- 탭 목록과 문구: `Assets/Help/help-catalog.asset`(`HelpCatalog`). 탭 추가·문구 수정은 이 에셋에서 한다. Setup은
  빠진 기본 탭만 더하고 에셋에 있는 문구는 덮어쓰지 않는다. 설명에 `{controls}`를 넣으면 `GameControls`의 키 표가
  그 자리에 들어간다.
- 그림: `Assets/Art/UI/Help/<이름>.png`. 이름은 `Help0Setup.ScreenshotFiles`가 정하고 없으면 탭 ID다. 지금은
  `hud-status`(권능·체력, 사용자 캡처), `skill-slots`(스킬·스펠, 사용자 캡처), `resources`·`obstacles`(원화를 한 줄로
  붙인 그림), 그리고 Play 캡처인 `attack`(기본 공격), `bomb`(놓은 폭탄과 폭발 두 장), `artifact`(바닥 설명과 일시정지
  목록 두 장), `rooms`(첫 방과 지도)다. 넣고 Setup을 다시 실행하면 통짜 Sprite로 가져와 연결한다. 그림이 없는 탭은
  `스크린샷 준비 중`, `조작` 탭은 그림 없이 설명만 보인다.
- Play 캡처 방법(MCP): Game Scene Play → 캐릭터 선택 → `EditorApplication.isPaused = true` 뒤 `EditorApplication.Step()`으로
  프레임을 넘긴다(에디터가 뒤에 있으면 Play 프레임이 멈춰 있어서). 화면은 `Camera.main`을 RenderTexture에 그리고, HUD까지
  담을 때는 Overlay 캔버스를 잠시 `ScreenSpaceCamera`로 바꿔 함께 그린 뒤 되돌린다. 0.15초 폭발처럼 짧은 장면도 이렇게 찍는다.
- 주석(콜아웃): 탭마다 그림 위 주황 상자와 선, 이름표. `HelpTopic`의 `pictureArea`(틀 안 그림 자리)와
  `callouts`(그림 기준 표시 영역·틀 기준 이름표 위치, 모두 왼쪽 위 기준 비율)로 정한다. 그림을 바꾸면 좌표도 맞춘다.
  Setup은 주석이 없는 탭에만 기본 주석을 넣는다.
- 일시정지 화면: 창 아래 한 줄 키 표(`Pause Panel/Controls Strip`). 키 목록은 `GameControls` 하나에서 나온다.
  키를 바꾸면 `GameControls`를 고치고 Setup을 다시 실행한다.
- 재구성: `Trickal Fan Game/Help/Setup Help-0 Help Screen`. `FrontendScene`의 `HelpPanel`·홈 버튼, Game Scene의 키 표,
  카탈로그 에셋을 중복 없이 갱신하고 보일 글자를 Frontend TMP 글꼴에 담는다. Codex-0 Setup 다음에 실행한다.
- 단독 검사: `Trickal Fan Game/Help/Verify Help-0 Help Screen`. 그림 비율, 이름표가 틀 안에 있고 서로 겹치지 않는지,
  표시 영역이 그림 안인지도 본다. 캡처: `Trickal Fan Game/Help/Capture Help-0 Help Screen`
  (`output/menu-review/help-*.png`, `ingame-pause-*.png`).
- 배치(Setup 포함): `TrickalFanGame.Editor.Help0Verification.SetupAndVerifyBatch`. Setup을 두 번 실행해 중복 오브젝트·
  탭과 Scene GUID를 확인하고 검사한 뒤 캡처한다. 렌더링하므로 `-nographics`를 쓰지 않는다.
- 배치(홈 화면만 Setup, QoL-2): `TrickalFanGame.Editor.Help0Verification.SetupHomeAndVerifyBatch`. FrontendScene의
  도움말 화면만 두 번 다시 만들고(Game Scene 일시정지 키 표는 저장하지 않음) 검사한다. 캡처하지 않는다.
- 배치(커밋 전 회귀): `TrickalFanGame.Editor.Help0Verification.VerifyWithRegressionsBatch`. Menu-2 홈, Codex-0,
  Frontend Flow, Credits-0, 일시정지 화면을 함께 돌린다. 홈 버튼이 여섯 개가 되고 일시정지 창 아래에 키 표가 생기기
  때문이다.
- 성공 로그는 `Help-0 verification passed`다.
- Play 확인: Frontend Scene Play → 홈 `도움말` → 탭을 차례로 눌러 제목·설명이 바뀌는지, 탭 위에 마우스만 올렸을 때는
  바뀌지 않는지, 화살표로 홈에 돌아오면 `도움말` 버튼에 초점이 있는지 본다. 게임 중 Esc로 일시정지 창 아래 키 표가
  오른쪽 아래 스킬 슬롯과 겹치지 않는지 본다.

## 저혈당 요정 활발 걷기·공격 모션

Edit Mode에서 `Trickal Fan Game > Artwork > Setup Lively Fairy Motion`으로 모션을 재구성한다. `Verify Lively Fairy Motion`은 단독 검증이다. Game Scene Play → F1 → `— Room —` → `Spawn lively fairy (4-way shots)`로 걷기·웅크린 예고·빵을 들어 올리는 발사·회복을 확인한다. 구성과 미술 검수 기준은 [작업 기록](../art-prompts/lively-fairy-motion.md)을 따른다.

### 저혈당 요정 - 활발 그림자 미세 조정 (2026-10-20)

`GroundShadowPreviewExporter.ExportBatch`에 `LivelyLowBloodSugarFairy.prefab`의 현재 정지 모습과 실제 그림자 레이어를 추가했다. 현재 목록은 새 아이템을 포함한 81종이며 활발 버전은 81번이다. `output/ground-shadow-review/index.html?asset=LivelyLowBloodSugarFairy` 또는 로컬 서버의 같은 query로 바로 선택한다. 너비·두께·위치·진하기를 조절해 값 요약을 전달할 수 있다. 현재 프리팹의 공유 프로필 `HighBloodSugarFairy` 설정(1.05 / 0.28 / (0.07, -0.15) / 0.60)을 그대로 렌더했으며 게임 값은 변경하지 않았다. Unity 6000.3.22f1 렌더 종료 코드 0 (`output/ground-shadow-lively-preview.log`), 81번의 합성/몸체/그림자/바닥 4개 PNG와 로컬 페이지 HTTP 200을 확인했다. 미술 수치 확정은 사용자 검수 후 진행한다.

- 후속 사용자 확정값: 활발 요정을 전용 `LivelyLowBloodSugarFairy` 프로필로 분리하고 너비 1.05, 두께 0.28, 위치 (-0.02, -0.15), 진하기 0.60을 적용했다. 프리팹 및 두 Setup 재실행 경로의 연결을 보존한다. `GroundShadowProfileSetup.VerifyAndExportBatch` 성공 종료 코드 0 (`output/ground-shadow-lively-adjust.log`), 실제 렌더의 다섯 값 일치와 기존 모든 프로필 불변을 확인했다.


### 함정 7종 공용 그림자·미세 조정 (2026-10-20)

- `RoomTrap.OnEnable`에서 공용 그림자를 연결한다. 기존 장애물 경로와 중복 생성되지 않으며 바닥형 4종에도 적용된다. `GroundShadowProfiles.json`의 `trap-*` ID로 7종을 개별 조절하며 초기값은 너비 배율 1.00, 두께 0.28, 위치 (0, 0), 진하기 0.28이다.
- 바닥형 함정은 기존 `HitSize`를 표시용 기준으로 읽어 주기 가시의 내려감·올라옴에도 그림자가 움직이지 않는다. Collider나 피해/감속 영역은 추가·변경하지 않는다. 제거된 함정·비활성 오브젝트에서는 그림자도 숨긴다.
- 검수 페이지의 종류 `함정`, 번호 82~88: 바닥 가시·주기 가시·불·피해 장판·거미줄·가시 돌·독버섯. `http://127.0.0.1:8769/?asset=trap-floor-spikes`로 함정 목록을 바로 선택한다. 주기 가시 기본 이미지는 내려간 상태다. `traps-overview.png`는 일곱 종류 모음이다. 조절값은 검수용이며 전달 후 실제 설정에 반영한다.
- 단독 검증: `Trickal Fan Game/Artwork/Verify Common Ground Shadows`. 렌더 포함 배치: `TrickalFanGame.Editor.GroundShadowPreviewExporter.VerifyShadowsAndExportBatch` (`-batchmode -quit`, 그래픽 필요). 함정별 연결·주기 가시 기준점·피해 영역과 Collider 보존·중복 방지·비활성화를 검사한다. Unity 6000.3.22f1 종료 코드 0 및 88종 렌더 성공, 함정 7종의 28개 PNG 레이어와 비어 있지 않은 그림자를 확인했다 (`output/ground-shadow-traps.log`). 실제 Play 미술 검수와 사용자별 수치 확정은 남아 있다.

- 함정 후속 사용자 검수: 82~88번의 너비·두께·X/Y 위치·진하기를 전달값으로 확정해 `GroundShadowProfiles.json`에 반영했다. 기존 다른 프로필은 유지했다. `GroundShadowPreviewExporter.VerifyShadowsAndExportBatch` 성공 종료 코드 0 (`output/ground-shadow-traps-reviewed.log`), 주기 가시 기준점·충돌 보존과 88종 재렌더를 확인했고 함정 7종의 실제 출력 35필드 일치를 비교했다. 페이지 기본값과 `traps-overview.png`도 갱신했다. 실제 Play 미술 검수는 사용자가 수동 확인을 마쳤다(2026-10-20).
- 적 7종 추가(2026-11-04): 미리보기 116~122번(불효자손, 곡사형, 자폭형, 잠복형 나온 모습·흙더미, 누루링-요정전사, 누루링 분열체)을 끝에 붙였다. 페이지는 파일로 직접 열면 크롬이 그림 픽셀 읽기를 막으므로 `output/ground-shadow-review`에서 `python -m http.server 8765 --bind 127.0.0.1`로 띄워 `http://127.0.0.1:8765/index.html`로 연다. 적 프리팹 연결은 `TrickalFanGame.Editor.GroundShadowProfileSetup.ApplyAndVerifyBatch`(`-batchmode -quit`, 그래픽 필요)가 연결 두 번, 연결·프로필 검증, 공용 그림자 검증, 미리보기 렌더까지 한다. 원본 프리팹을 연결하면 그 변형이 따로 붙인 그림자는 지우고 물려받은 그림자에 프로필 이름만 덮어쓴다.
- 상점 장애물 9종(2026-11-26): 미리보기 145~153번(시스트 가판대·간판·상자 더미·물약 상자, 골디 가판대·보물 더미·받침대·통·금화 상자). 같은 그림의 모든 배치가 `shop-decor-<그림>` 프로필 하나를 쓰고, 벽까지 늘린 충돌 범위가 아니라 그림 기준으로 그림자를 놓으며 좌우 반전 배치는 위치 X도 반전한다. 사용자 확정값 9종과 잠복형 나온 모습(137번 `AmbushFairy`: 2.11 / 0.22 / (0, -0.32) / 0.65)을 `GroundShadowProfiles.json`에 반영했다. `GroundShadowPreviewExporter.VerifyShadowsAndExportBatch` 종료 코드 0, 153종 렌더와 10종 × 5필드 일치 확인 (`output/ground-shadow-shop-decor-reviewed.log`). 실제 상점 방 Play 미술 검수는 남아 있다.

### 보스 소환·점프 모션 검증 (2026-10-21)

- 교단 NPC 2종(2026-12-01, Chapel-1): 미리보기 154번 네르(`npc-nere`), 155번 스피키 네르 흉내(`npc-speaky-as-nere`). 키퍼 그림자는 대화 범위가 아니라
  초상화 기준이다. `GroundShadowPreviewExporter.VerifyShadowsAndExportBatch` 종료 코드 0, 155종 렌더(`output/ground-shadow-chapel.log`).
  바로 열기: `output/ground-shadow-review`에서 `python -m http.server 8765 --bind 127.0.0.1` → `http://127.0.0.1:8765/index.html?asset=npc-nere`.
  사용자 확정값(2026-12-01): 네르 1.03 / 0.34 / (0, -0.06) / 0.57, 스피키 1.01 / 0.36 / (0, -0.05) / 0.57을 `GroundShadowProfiles.json`에 반영,
  재렌더 종료 코드 0과 두 항목 5필드 일치 확인(`output/ground-shadow-chapel-reviewed.log`).
- Edit Mode 메뉴: `Trickal Fan Game > Artwork > Verify Boss Summon And Jump Animations`.
- 배치: `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.BossSummonJumpAnimationVerification.Verify -logFile <로그 경로>`. 구성 재실행 없이 저장된 Prefab의 일반·황금 소환 4포즈, 새마음금고 공격 점프 8포즈, 실제 패턴 이벤트와 취소 복원을 검사한다.
- 실제 화면: `Trickal Fan Game > Debug > Open Boss Test Room`에서 Play 후 보스를 선택한다. 크레용사용 일반·황금 소환의 지시·회수와 좌우 방향, 새마음금고 점프 준비·정점·착지·복귀의 발 기준선을 확인한다. 일반 이동의 4포즈는 기존 설정을 사용한다.

### 적 쓰러짐 그림 연결·검증 (Defeat-0, 2026-11-03)

- 연결 재실행 메뉴: `Trickal Fan Game > Artwork > Apply Enemy Defeat Frames`. 프레임 가져오기 설정(스프라이트, 바닥 가운데 기준)을 맞추고 일반 적 프리팹 8개에 `EnemyDefeatAnimation` 하나와 프레임 네 장을 연결한다. 다시 실행해도 컴포넌트가 늘지 않는다.
- 검증 메뉴: `Trickal Fan Game > Artwork > Verify Enemy Defeat Frames`. 배치(연결 포함): `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.EnemyDefeatArtworkSetup.ApplyAndVerifyBatch -logFile <로그 경로>`. 프리팹을 저장한다. 처음 실행은 새 텍스처를 가져오느라 10분 넘게 걸릴 수 있다.
- 새 시트를 넣을 때: 4프레임 가로 시트를 `Art/Enemies/FairyKingdom/Death/<이름>_Death_0~3.png`로 자르고(각 프레임 그림 덩어리만, 바닥 가운데 기준) 원본은 `Death/Source/<이름>_Death_Sheet.png`에 둔 뒤 `EnemyDefeatArtworkSetup.Bindings`에 프리팹을 추가한다.
- 실제 화면: Game Scene Play → `F1` → `Spawn pure Sansamo`, `Spawn lively fairy`, `Spawn lobber`, `Spawn Jyubi king`(쥬비 소환)으로 적을 불러 처치한다. 맞은 반대쪽으로 밀려나며 네 장이 재생되고 사라지는지, 벽 앞에서 멈추는지, 쓰러지는 동안 몸에 닿아도 피해가 없는지 본다. 돌격형·저격형·산사모-활발은 일반 방에서 확인한다.

### 보스·에르핀 쓰러짐과 산사모-광기·잠복형 모션 (Defeat-1, 2026-11-04)

- 연결 재실행 메뉴: `Trickal Fan Game > Artwork > Apply Enemy Defeat Frames`(보스 2종 포함 프리팹 10개)와 `Trickal Fan Game > Artwork > Apply Defeat-1 Motions`(산사모-광기 걷기, 잠복형 흙더미·튀어나옴, 에르핀 쓰러짐 프레임 크기). 프레임 크기와 발 위치는 가져오기 설정(픽셀/유닛, 기준점)으로 정지 그림에 맞춘다. 다시 실행해도 컴포넌트가 늘지 않는다.
- 검증 메뉴: `Trickal Fan Game > Artwork > Verify Defeat-1 Motions`. 배치(연결 포함): `-executeMethod TrickalFanGame.Editor.Defeat1MotionSetup.ApplyAndVerifyBatch`. 커밋 전 회귀 묶음: `-executeMethod TrickalFanGame.Editor.Defeat1MotionSetup.VerifyWithRegressionsBatch`.
- 크레용 용사 황금 걷기 프레임(`Art/Bosses/FairyKingdom/Movement/CrayonHero_Golden_Walk_0~7.png`)은 천사 기사 시트(`Art/Enemies/FairyKingdom/Walking/Source/AngelKnight_Walk_Sheet.png`)로 덮어썼다(사용자 Play 확인으로 확정, 2026-11-04). 한 자세가 두 칸씩이고 GUID·가져오기 설정은 그대로다.
- Defeat-2(2026-11-05): 불효자손 쓰러짐과 잠복형 흙더미 이동 네 장을 같은 메뉴(`Apply Enemy Defeat Frames`, `Apply Defeat-1 Motions`)가 연결한다. 시트를 다시 받으면 `python scripts/split-ambush-move-and-bulhyojason-death.py <이동 시트> <쓰러짐 시트>`로 자른 뒤 메뉴를 다시 실행한다. 실제 화면: `F1` → `Spawn Bulhyojason (hops, drawn defeat)`로 불효자손을 잡아 쓰러짐 네 장을, `Spawn ambusher (bursts from the floor)`로 흙더미가 다가오는 동안 이동 네 장이 재생되고(패널 `moving` 1) 멈추면 정지 흙더미로 돌아오는지, 그동안 그림자가 흔들리지 않는지 본다. 발밑에 멈추면 붉은 타원 없이 흙더미가 0.7초 동안 좌우로 떨리고(패널 `warning` 1, 그림자는 고정), 이어 단숨에 튀어나오는지 본다.
- Defeat-3(2026-11-06): 잠복형 쓰러짐·곡사형 걷기·부스러기 쫄따구 뜀도 같은 메뉴(`Apply Enemy Defeat Frames`, `Apply Defeat-1 Motions`)가 연결한다. 시트를 다시 받으면 `python scripts/split-lobbing-walk-and-ambush-death.py walk|crouch|death <시트>`(곡사형 걷기, 산사모-광기 웅크리기, 잠복형 쓰러짐)로 자른 뒤 메뉴를 다시 실행한다. 실제 화면: `F1` → `Spawn ambusher (bursts from the floor)`로 나온 잠복형을 잡아 그 자리에서(밀리거나 튀지 않고) 쓰러지는지, `Spawn lobber (throws over obstacles)`로 걷는 동안 네 장이 재생되고 던질 때는 던지기 자세가 나오는지, `Spawn crumb minion (explodes on death)`로 쫄따구가 움직일 때 그림만 살짝 뛰고 그림자는 바닥에 남는지 본다. 챔피언 `Blast` 변형(불효자손 등 쓰러짐 그림이 있는 적)을 잡으면 1초 예고 동안 서 있는 그림 없이 쓰러짐 그림과 붉은 영역만 보여야 한다. `Spawn self-destruct (blows up near you)`로 산사모-광기에 다가가면 1초 예고 동안 붉어지며 네 장에 걸쳐 웅크리고, 예고 중에 잡으면 남은 시간 동안 멈춘 몸이 계속 웅크리다 터져야 한다.
- Defeat-4(2026-11-11): 크레용 마법사·도끼병·궁병 쓰러짐도 같은 메뉴(`Apply Enemy Defeat Frames`, 검증 `Verify Enemy Defeat Frames`, 배치 `-executeMethod TrickalFanGame.Editor.EnemyDefeatArtworkSetup.ApplyAndVerifyBatch`)가 연결한다. 시트를 다시 받으면 `python scripts/split-crayon-minion-death.py <마법사 시트> <도끼병 시트> <궁병 시트>`로 자른 뒤 메뉴를 다시 실행한다. 실제 화면: `F1` → `Spawn crayon mage, axe, archer (drawn defeat)`로 셋을 불러 잡고, 각자 자기 쓰러짐 네 장이 맞은 반대쪽으로 튕기며 재생되고 사라지는지 본다.
- Contact-0 원거리 적 접촉 피해(Unity): 메뉴 `Trickal Fan Game > Week 28 > Setup Contact-0 Ranged Contact Damage`가 원거리 적 Prefab 7종에 반 칸·1초 쿨다운 `ContactDamage`를 멱등으로 붙인다. 자동 검증은 Unity `-batchmode -nographics -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.RangedContactDamageVerification.SetupAndVerifyBatch -logFile <로그 경로>`(Setup 2회 GUID 보존, 7종의 반 칸·쿨다운·충돌체, 1·3층 반 칸 적용, 자폭형 제외 모든 적 Prefab의 접촉 피해 보유). 단독 검사는 메뉴 `Verify Contact-0 Ranged Contact Damage`.
- 실제 화면: `F1` → `Spawn self-destruct (blows up near you)`로 산사모-광기가 걸어오는지, `Spawn ambusher (bursts from the floor)`로 흙더미가 다가와 세 단계로 튀어나오고 다시 들어가는지 본다. `— Boss room —`의 `Boss F1~F3`(층마다 보스가 다를 수 있다)으로 부스러기·새마음금고를 잡아 쓰러짐 그림을, 크레용 용사는 각성 뒤 황금 걷기를 확인한다(보스 테스트 씬에서도 볼 수 있다). 에르핀은 체력이 다 닳으면 네 장으로 쓰러진 뒤 GAME OVER로 넘어가는지, 그동안 그림자가 남는지 본다. 적·보스 쓰러짐 그림의 그림자는 튀어오를 때 바닥에 남고 그림과 함께 사라져야 한다.

## 드롭률 Drop-0 (2026-11-06)

- 값 적용 메뉴: `Trickal Fan Game > Week 28 > Setup Drop-0 Drop Rates`. 상자 테이블·엘리트/챔피언 처치 테이블·골드 픽업 양을
  고치고 Game Scene에 챔피언 테이블을 연결한다. 다시 실행해도 에셋이 늘지 않는다. 값은 `Drop0DropRateSetup`에 있다.
- 측정 메뉴: `Trickal Fan Game > Week 28 > Report Drop-0 Economy`. 512 seed로 층별 열쇠·폭탄·골드·엘리프 기대값(보정 포함)과
  잠긴 방·황금상자 수를 Console에 찍는다. 배치: `-executeMethod TrickalFanGame.Editor.Drop0EconomyReport.ReportBatch`
  (값 적용 후 측정은 `SetupAndReportBatch`).
- 검증: `-executeMethod TrickalFanGame.Editor.Drop0DropRateVerification.SetupAndVerifyBatch`(단독),
  `VerifyWithRegressionsBatch`(커밋 전 회귀 묶음).
- 실제 화면: Game Scene Play → `F1` → `— Resources —`의 `Key pity on next clear`를 누르고 전투방을 클리어하면 상자 옆에 열쇠가
  하나 더 떨어진다(`Pity key 0/5`로 돌아감). 챔피언 드롭은 `— Seed —`의 `Find champion F2`로 2층 이상 챔피언을 잡고 `— Room —`의
  `Champion drop` 줄에서 확인한다.

## 1층 열쇠 콘텐츠 Drop-1 (2026-11-06)

- 1층은 열쇠가 필요 없다. 규칙은 런타임(`FloorGenerator.KeyFreeFloor`, `ChestContentTable.ResolveKindForFloor`)에 있고, Setup
  메뉴 `Trickal Fan Game > Week 28 > Setup Drop-1 Key-Free Floor 1`은 Game Scene Room 콘텐츠 버전을 15로 올리기만 한다.
- 검증: `-executeMethod TrickalFanGame.Editor.Drop1KeyFreeFloorVerification.SetupAndVerifyBatch`(단독),
  `VerifyWithRegressionsBatch`(커밋 전 회귀 묶음). 단독 메뉴는 `Verify Drop-1 Key-Free Floor 1`.
- 실제 화면: Game Scene Play → `F1` → `— Seed —`의 `Find shop F1`로 1층 상점이 있는 Run을 열고 `— Shop —`에서 `no key
  (key-free floor)`인지, 열쇠 0개로 상점 문을 지나갈 수 있는지 본다. 1층 전투방 클리어 상자가 황금으로 나오지 않는지 본다.
  `— Chest —`의 개발용 황금 상자는 1층에서도 황금 그대로다.

## 특수 장애물 드롭 재조정·호박 Drop-1 (42번, 2026-12-16)

- 28번의 같은 이름 조각(1층 열쇠 콘텐츠)과 다르다. 클래스 이름은 `Drop1ObstacleDrops…`다.
- 메뉴 `Trickal Fan Game > Beta > Setup Drop-1 Obstacle Drops and Pumpkin`이 돌 드롭 표(`Week18Obstacle1Setup`),
  특수 장애물 종류·드롭 표(`Week23Obstacle5Setup`, 마리의 폭탄상자는 `Week20Obstacle4Setup`)를 다시 만들고, 호박 원화 10장
  (`obstacle-pumpkin`, `obstacle-pumpkin-break-01`~`09`)을 요정왕국 원화 카탈로그(60종)·표시 Prefab에 넣고, 고정 장애물
  종류 `Assets/Rooms/ObstacleVariants/pumpkin.asset`과 드롭 표 `obstacle-pumpkin-drop-table.asset`을 만든 뒤 도감
  Setup(`CodexScreenSetup`)을 돌린다. FrontendScene을 저장한다. 방은 건드리지 않는다.
- 수치는 각 Setup 스펙에 있다. 에셋만 고치면 다음 Setup에 덮인다. 주력 드롭(`ResourceDropTable.MainDropId`)이 있는 표는
  버터가 주력 확률을 두고 나머지만 1.5배 한다. 상점 장식 드롭 표는 돌 비중을 더 이상 복사하지 않고
  `ShopDecorSetup.DropWeights`(예전 값)를 쓴다.
- 호박 방 파일 글자는 `u`다. 방에 넣은 뒤 `Validate/Import Room Layouts`로 들여온다. 레이아웃 편집기(`python
  tools/room-layout-editor/build.py`)의 지형 묶음에 `호박`이 있다.
- 자동 검증: 메뉴 `Trickal Fan Game > Beta > Verify Drop-1 Obstacle Drops`, 배치
  `-executeMethod TrickalFanGame.Editor.Drop1ObstacleDropsVerification.SetupAndVerifyBatch`(Setup 포함, FrontendScene 저장).
  회귀 `VerifyWithRegressionsBatch`(Obstacle-5 회귀 묶음·Obstacle-1·Battery-1·Honey-0·Codex-1·요정왕국 원화).
- 수동 확인: Game Scene Play → `F1` → `— Obstacle —` → `Place pumpkins (3)`으로 플레이어 오른쪽에 호박 3개를 놓는다.
  한 번 치면 즉시 통과할 수 있고 균열 → 껍질과 씨앗 → 바닥 파편(9프레임, 0.5초) 뒤 0.5초 유지하고 0.35초에 걸쳐 사라지는지, 크기·지면 그림자, 패널 `Pumpkins in this room` 줄을 본다.
  특수 상자는 같은 패널의 `Make <종류>`로 만들어 부순다.
- 그림자 검수 페이지(`output/ground-shadow-review`, 위 "에셋별 그림자 검수 페이지")에 벌집 169번·호박 170번을 끝에 붙였다.
  특수 장애물 목록 중간에 끼지 않게 `GroundShadowPreviewExporter.AppendedObstacleKinds`로 따로 뽑는다. 페이지에는 미리보기 전용
  `몸 크기`·`몸 위치 Y`가 있다. 이 두 값은 `GroundShadowProfiles.json`에 들어가지 않고, 정해지면 원화 표시(예:
  `FairyKingdomArtworkView.PumpkinWidthScale`)에 따로 반영한다.

## 서버 없이 성장·스킬 강화 Offline-1 (2026-11-09)

- 규칙은 런타임 코드에 있다. Setup 없음. 경험치·레벨·스킬 포인트 계산은 `MetaProgressionRules`(Backend
  `backend/src/contracts/meta-progression.ts`·`backend/src/domain/meta-progression.ts`와 같은 값), 성장 캐시와 대기열 재계산은
  `LocalProgression`, 대기열 전송은 `PendingSync`([30번 §3.1 S4](../plans/done/30-beta-release-plan.md)).
- 성장 캐시는 서버가 확인한 값만 기기 키 기준(`TrickalFanGame.CharacterProgress.device.<clientProfileId>.<characterId>`)으로
  둔다. 예전 닉네임 기준 캐시는 등록된 프로필에서 한 번 읽어 옮긴다. 게임이 보여 주는 성장은 이 캐시에 아직 안 보낸 Run과
  스킬 강화를 순서대로 더한 값이다. Run 종료 때 계산한 경험치는 `PendingRunExperience.v1`에 두고 서버가 확인하면 지운다.
- 스킬 강화는 로컬 우선이다(2026-11-11). 화면은 이 PC의 진행을 바로 보여 주고 등록된 프로필이면 서버 조회를 뒤에서 해 조용히
  다시 그린다. 강화는 서버 응답을 기다리지 않고 바로 반영되며 항상 대기열(`PendingRunQueue.v1`)에 Run과 함께 들어가고, 등록된
  프로필이면 곧바로 뒤에서 보낸다. 타이틀도 실행마다 오래된 것부터 보내고, 서버가 규칙으로 거부한 강화(422·진행 없음)는 버리며
  스킬 화면은 `서버 기록에 맞춰 진행 정보를 고쳤어요`를 띄운다. Run은 다시 보내도 같은 답이 나오는 거부
  (`INVALID_RUN_DATA`, `RUN_IDEMPOTENCY_CONFLICT`, `ELIF_UPGRADE_LEVEL_GAP`, `PendingSync.RunRejectionCodes`)만 버리고,
  Backend 배포·등록으로 풀릴 수 있는 거부(`VALIDATION_ERROR`, `CHARACTER_NOT_FOUND`, `ITEM_NOT_FOUND`, `INVALID_ELIF_DATA`,
  `USER_NOT_FOUND`, 프로필 키 오류)와 네트워크·5xx는 남겨 두고 전송을 멈춘다.
- 서버가 느려 요청이 겹치면 오래된 조회 응답이 이미 저장된 쓰기의 응답보다 늦게 올 수 있다. 서버는 레벨·경험치·스킬 레벨을
  내리지 않으므로 `LocalProgression.StoreConfirmed`는 캐시보다 하나라도 뒤처진 응답을 무시한다. 그래서 운영 중에 서버 DB를
  과거로 되돌리면 그 PC의 진행은 서버로 내려가지 않는다(되돌리지 않는 것을 전제로 한다).
- 검증: 메뉴 `Trickal Fan Game > Beta > Verify Offline-1 Growth`, 배치
  `-batchmode -nographics -quit -executeMethod TrickalFanGame.Editor.BetaOffline1Verification.Verify`. Backend 계약 파일의 상수·
  경험치 곡선·등급 경험치를 직접 대조하고, Backend 도메인 테스트와 같은 사례, 오프라인 Run·강화 → 등록 → 순서 전송·거부 강화
  버림·네트워크 실패 중단을 검사한다. 스킬 화면은 `Week13SkillUpgradeVerification.Verify`, 결과 화면 오프라인 성장 표시는
  `Week13Flow5PlayVerification.RunBatch`(Play Mode, `-quit` 없이)가 함께 확인한다.
- 수동 확인(서버를 끄고 켜며 Frontend Play): 왼쪽 위 `DEV: RESET LOCAL PROFILE` → `NEW PLAYER`로 새 기기 키를 만든다.
  (1) 서버를 끈 채 새 닉네임 → Run 1판 → 결과 화면에 `경험치 +N`, 레벨 업, `오프라인 기록 · 서버에 연결되면 저장돼요` →
  캐릭터 선택 → 스킬 강화 화면에 같은 레벨·포인트, 강화하면 바로 `스킬 강화가 완료되었습니다.` → 다음 Run에서 강화된 스킬이 적용된다.
  (2) 서버를 켜고 재실행 → 타이틀에서 등록과 Run·강화 전송 → 스킬 강화 화면과 Web 사용자 페이지의 레벨·경험치·스킬 단계가
  같다. (3) 등록된 프로필로 서버를 끄고 Run·강화 → 서버를 켜고 재실행 → 같은 값으로 맞춰진다.

## Verify-0 전체 검증·Setup 재실행 검사 (2026-11-10)

결과 파일은 모두 `game/Logs/Verify0/`(git 제외)에 생긴다. 메뉴는 `Trickal Fan Game > Beta`에 있다.

- **전체 검증**: 메뉴 `Run Verify-0 All Verifiers`, 배치는
  `-batchmode -quit -projectPath <game 경로> -executeMethod TrickalFanGame.Editor.BetaVerify0Runner.RunAllBatch -logFile <로그 경로>`.
  `Verify()`가 있는 검증기를 이름 순서로 빈 Scene에서 하나씩 실행하고(열린 Scene이 필요한 검증기는 실행기의 `RequiredScenes`),
  `verify-all.md`에 PASS·FAIL·ERRLOG(예외는 없지만 오류 로그가 남음)를 쓴다. 일부러 남기는 오류 로그는 실행기의
  `ExpectedErrors`에 이유와 함께 적는다. 약 15분 걸린다. 모두 통과하면 종료 코드 0이다.
- **일부만**: `-verify0Filter UserArtwork,Week16Reward0`처럼 클래스 이름 일부를 쉼표로 넘긴다. 두 실행기 모두 쓴다.
- **계약 차이**: 메뉴 `Verify Verify-0 Unity Backend Contract`(전체 검증에도 포함). Unity 아이템 에셋과
  `backend/src/contracts/item-catalog.ts`, 캐릭터와 `backend/prisma/seed.ts`를 비교해 `contract-diff.md`에 쓴다. 아이템을 추가·수정하면
  Backend 카탈로그도 같이 바꿔야 통과한다.
- **Setup 재실행 검사**: 메뉴 `Run Verify-0 Setup Rerun Check`, 배치 메서드
  `TrickalFanGame.Editor.BetaVerify0SetupRunner.RunAllBatch`. `Setup()`이 있는 Setup을 하나씩 실행하고 바뀐 파일을 기록한 뒤
  되돌린다. 시작 때 미커밋이던 파일(코드 제외)은 백업해 두었다가 그 내용으로 복원한다. `setup-rerun.md`에 KEEP·RETIRED·NOISE(공백만)·
  IDONLY(내부 fileID·순서·들여쓰기만, 커밋 불필요)·CHANGED·FAIL, `setup-diffs/<Setup>.diff`에 바뀐 내용을 남긴다. 약 5~12분.
- **은퇴한 Setup**: `RetiredSetup.Stop`으로 시작하는 Setup은 실행하면 이유를 알리고 멈춘다(배치에서는 `RetiredSetupException`).
  그 Setup의 값을 바꾸려면 지금 그 값을 관리하는 쪽(이후 조각의 Setup, Layout 가져오기, 에셋 직접 수정)을 고친다. 새 Setup은
  재실행해도 다른 Setup이 정한 값을 되돌리지 않게 작성하고, 이 검사에서 KEEP인지 확인한다.

## 메뉴 디자인 Menu (2026-11-10)

계획은 [26번 §3.5](../plans/done/26-seventh-month-plan.md), 도구 상태는 [13번](../plans/active/13-development-tooling-plan.md) "메뉴 부품 가져오기·화면 캡처".

- **부품 다시 가져오기**: 저장소 루트에서 `python tools/artwork/package_menu_ui.py`. 원본은 `output/menu-components-v2/`(git 제외)이고
  결과는 `game/Assets/Art/UI/Menu/`에 덮어쓴다. 그 뒤 Unity 메뉴 `Trickal Fan Game > Menu > Setup Menu-1 Art Import`로 Import 설정과
  9-slice 경계를 맞춘다(경계 값은 `MenuArtSetup.Borders`).
- **설정 화면(Menu-5)**: 메뉴 `Trickal Fan Game > Menu > Setup Menu-5 Settings`. Frontend 설정 패널을 꾸민 뒤 UX-0 Setup을 이어 실행해
  일시정지 설정에도 같은 패널을 복사한다. 검증은 `Verify Menu-5 Settings`, 배치는
  `-executeMethod TrickalFanGame.Editor.Menu5SettingsVerification.SetupAndVerifyBatch`(Setup 두 번, 검증, 캡처).
- **타이틀·홈(Menu-2)**: 메뉴 `Trickal Fan Game > Menu > Setup Menu-2 Title and Home`, 검증 `Verify Menu-2 Title and Home`, 배치
  `Menu2HomeVerification.SetupAndVerifyBatch`(Setup 두 번, 검증, Week13 Frontend 검증, 캡처 `menu2-title`·`menu2-home`).
  Credits-0 Setup도 끝에 같은 모양을 적용한다. 타이틀 원화는 `python -I tools/artwork/package_title_ui.py <엠블럼.png> <시작 버튼.png>`로
  `Assets/Art/UI/Menu/UI_Menu_Title_*.png`를 다시 만든다(시작 버튼 글자는 지움).
- **닉네임(Menu-2)**: 메뉴 `Setup Menu-2 Nickname`, 검증 `Verify Menu-2 Nickname`, 배치
  `Menu2NicknameVerification.SetupAndVerifyBatch`(Setup 두 번, 검증, Week13 Frontend 검증, 캡처 `menu2-nickname`·
  `menu2-nickname-error`). 첫 실행은 예전 루트 `NicknamePanel`을 `ReferenceFrame/NicknameScreen`으로 옮기고, 이후에는 모양만 다시
  맞춘다. 부품은 `python -I tools/artwork/package_nickname_ui.py`로 다시 만든다(카드·버튼은 `output/menu-components-v4/`,
  카드는 글자 없는 `nickname-card-textless.png`를 1448×1086 그대로 복사; 경고 아이콘·에르핀은 v3). 배치 좌표는
  `Menu2NicknameSetup`의 카드 픽셀 사각형(`layout.json`과 같은 좌상단 기준)이다.
- **크레딧(Menu-5)**: 메뉴 `Setup Menu-5 Credits`, 검증 `Verify Menu-5 Credits`, 배치
  `Menu5CreditsVerification.SetupAndVerifyBatch`. Credits-0 Setup(`Credits > Setup Credits Screen`)도 끝에 같은 모양을 적용한다.
- **캐릭터 선택·스킬 강화(Menu-3)**: 메뉴 `Setup Menu-3 Character Select and Skill Upgrade`, 검증
  `Verify Menu-3 Character Select and Skill Upgrade`, 배치 `Menu3CharacterVerification.SetupAndVerifyBatch`. Setup은
  `erpin` 에셋의 메뉴 표시 필드가 비어 있을 때만 채운다(이미 고친 값은 유지).
- **화면 캡처**: 메뉴 `Capture Menu-5 Settings`·`Capture Menu-5 Credits`·`Capture Menu-3 Screens` 또는 각 검증기의 `CaptureBatch`.
  `-nographics` 없이 실행한다. 결과는 `output/menu-review/<화면>-1920x1080.png`, `...-1280x720.png`. Scene은 저장하지 않고 다시 연다.


### 오프라인 방 격자 편집기 (2026-11-17)

1. 저장소 루트에서 `python tools/room-layout-editor/build.py`를 실행한다.
2. 생성된 `tmp/room-layout-editor.html`을 Edge 또는 Chrome으로 연다. 서버·인터넷 연결이 필요 없다.
3. 왼쪽에서 기존 방을 고르거나 **새 방 만들기**로 5개 프로필 중 하나를 선택한다. 크기는 생성 시 정하며 다른 크기의 방은 새로 만든다.
4. 오른쪽 재료를 고르고 클릭/드래그로 배치한다. 빗금 칸은 현재 재료의 배치 금지 칸이다. 우클릭 또는 지우개는 삭제, 사각형은 넓은 영역 채우기다. 금지 칸은 건너뛴다.
5. **선택·이동**에서 요소를 드래그하거나 방향키·행/열 입력으로 한 칸 단위 이동한다. 한 칸은 1×1이고 좌상단부터 행/열을 1로 센다. 스폰 번호는 중복 생성하지 않고 기존 위치에서 이동한다. (Drag-Move, 2026-12-15) 도구를 바꾸지 않아도 **Alt+드래그**로 어떤 요소든 옮기고, 붓 도구에서는 스폰 칸을 바로 끌어 옮긴다(클릭만 하면 예전처럼 칠한다). 끄는 동안 놓일 칸이 초록(가능)·빨강(금지) 점선으로 보이고, 추가 스폰 `s`는 옮겨도 자리 성격·웨이브 자리 지정이 따라간다. 회전·자유 크기 조절은 방 텍스트 형식에서 지원하지 않아 제공하지 않는다.
6. Ctrl+Z / Ctrl+Shift+Z로 실행 취소/다시 실행. **이 방 초기화**는 포함된 원본으로 복원하며 새 방은 비운다. 초기화·삭제도 실행 취소할 수 있다.
7. **방 내보내기**로 `<id>.room.txt`를 저장하거나 텍스트를 복사한다. **전체 JSON 저장**은 전체 보관함과 선택 방을 백업한다. **가져오기**에서 JSON/room.txt 붙여넣기 또는 여러 파일 선택을 지원한다. 같은 ID는 확인 후 교체하고 그 외 방은 보존한다.
8. 자동 저장은 HTML 경로별 브라우저 저장소를 사용한다. 저장소/클립보드 접근이 제한되어도 편집·파일 저장·수동 텍스트 복사는 가능하다. HTML 파일 자체에는 변경이 기록되지 않으므로 다른 PC에는 JSON도 함께 전달한다. 다시 빌드해도 기존 브라우저 저장 내용이 우선이며, 프로젝트의 최신 방은 가져오기 또는 해당 방 초기화로 반영한다.
8-1. (Layout-Wave) 오른쪽 **웨이브 · 몬스터**에서 **웨이브 지정 시작**을 누르면 웨이브별로 `자동`(방이 뽑은 Encounter의 웨이브) 또는 `직접 지정`(몬스터·마리 수, **또는**으로 후보 추가)을 고른다. 지정하지 않으면 이전 규칙 그대로다. 스폰 자리 초과·돌진 자리 초과·층보다 늦게 나오는 몬스터는 배치 검사에 표시된다. 형식은 31번 §2.3, Unity 검증은 `Trickal Fan Game > Tools > Verify Room Layout Waves`.
   (Layout-Wave-2) 직접 지정 항목마다 **변형**(랜덤·일반·엘리트·챔피언 종류)과 **자리**(격자 스폰 번호, 예 `5/6`)를 정할 수 있다. 항목에 마우스를 올리면 격자에 지정 자리가 금색으로 표시된다. Play에서는 `F1` → `— Layout —` → `Force <id>`로 방에 들어간 뒤 `— Room —`의 `Wave n/m`·`Next wave` 줄로 구성을 보고 **Skip to last wave**로 넘긴다.
9. 채택한 방 텍스트를 `game/RoomLayouts/`에 저장하고 `Trickal Fan Game > Tools > Validate Room Layouts` → `Import Room Layouts` 순서로 적용한다. Play → F1 → `— Layout —` → `Show layouts` → `Force <id>`로 확인한다.

편집기 검사는 31번 문서의 문 금지 칸·스폰·인접 배치·상자 간격과 칸 단위 연결성 사전 검사다. 연결성은 파괴형 제거 후를 기준으로 하며, 문 사이 회피 대상은 상시 바닥 가시(`^`)뿐이다. 주기 가시·장판·거미줄·진흙케이크는 통과를 허용한다. 스폰 접근에는 바닥 함정을 장벽으로 세지 않는다. Unity의 파괴 후 시야, 전체 Encounter 및 실제 충돌 반지름 검증 통과를 보장하지 않는다. 불완전한 작업도 초안으로 내보낼 수 있다. 기존 방 ID는 안정 키이므로 이름만 바꾸고 싶으면 표시 이름을 수정한다.

(Entry-Hold) 바닥 함정은 문 앞 통로(`X` 칸)만 피하면 된다. 게임에서 문을 지나면 플레이어 이동이 0.2초 멈추고(값: Game Scene `RoomGraphController`의 `Entry Movement Hold`), 첫 웨이브 적은 0.8초 기다린다(`EnemyBehaviorContext.EntryActionDelaySeconds`). 검증: `Tools > Verify Entry Hold`. 문으로 들어와 서는 자리는 모든 방에서 바닥 끝 0.65칸 안쪽이다(`RoomLayout.EntryDepthFromFloor`). 값을 바꾸면 `Tools > Setup Entry Depth`(기존 프리팹·템플릿 이동) → `Validate/Import Room Layouts`(강제 다시 가져오기) → `Density-0` Setup 순으로 돌리고 `Tools > Verify Entry Depth`로 확인한다.

(Spike-Timing) 툴바 **가시 타이밍**: 주기 가시(a·b) 칸을 클릭하면 옆 목록의 간격(기본 0.5초)만큼 늦어지고, 여러 칸을 드래그하면 지나간 순서대로 간격씩 늦어진다(물결). 우클릭은 0초. 칸 오른쪽 아래에 `+0.5`처럼 표시되고, 게임 화면의 **▶ 가시 재생**·시간 막대로 올라오는 순서를 본다. 예고 그림은 `game/Assets/Resources/EnvironmentHazards/spikes-warning.png`(+ 같은 이름 `.json`, 1프레임)을 넣으면 쓰이고, 없으면 내려간 가시를 붉게 칠한다. 그림을 넣은 뒤 `Export Room Editor Preview Art`와 `build.py`를 다시 돌린다.

(Authored-Spawns) 스폰은 팔레트의 `1`~`9`와 **추가 스폰 `s`**(10·11…번, 최대 16개)로 찍는다. 방 속성의 **스폰 자동 채움(예전 방식)**을 끄면 찍은 스폰만 쓰고, 크기별 자동 웨이브 최대 인원(small 4·basic 5·wide/tall 6·large 8)보다 적으면 경고가 뜬다. 편집기의 **전체 JSON 저장** 파일은 `python tools/room-layout-editor/apply_json.py <json>`(`--dry-run` 가능)으로 `game/RoomLayouts/*.room.txt`에 쓰고 Unity `Validate`/`Import Room Layouts`를 돌린다. 검증: `Tools > Verify Room Layout Authored Spawns`.

(Layout-Empty) 방 속성의 **몬스터 없는 빈 방**을 켜면 `waves: none` 방이 된다(31번 §2.6). 켤 때 스폰·웨이브·자리 성격·몬스터 빼기를 지우고(실행 취소 가능), 이후 스폰을 찍으면 배치 검사가 알린다. Play에서는 `F1` → `— Layout —` → `Force <id>`로 들어가면 문이 잠기지 않고 처음부터 클리어된 상태다. 검증: `Tools > Verify Room Layout Empty Rooms`(임시 방 파일을 `game/RoomLayouts/`에 만들어 임포트한 뒤 지운다. Game Scene을 저장한다).

(Clear-Chest) 방 속성의 **클리어 상자 없음**을 켜면 `clearChest: none` 전투 방이 된다(31번 §2.7). 표시가 없는 전투 방은 Import가 플레이어가 상자 자리 하나를 차지해도 클리어 상자 자리가 남는지 확인하고, 없으면 거부한다. 편집기 배치 검사도 같은 조건을 칸 단위로 미리 본다(Unity는 반 칸 지점도 보므로 조금 더 너그러울 수 있다). 검증: `Week 22 > Verify Chest-0 Chests`, `Week 25 > Verify Trap-1 Layouts`. Play 확인: `F1` → `— Layout —` → `Force tall-pendulum-steps`로 들어가 클리어하면 상자 없이 열쇠·폭탄 확정 보상만 나오고 콘솔에 에러가 없어야 한다.

(Spawn-Colors, 2026-11-30) 스폰은 역할마다 색이 있다: 근접 빨강·원거리 파랑·돌진 주황·비행 보라. 역할이 여럿이면 대각선 띠로 나눠 칠한다. 격자 칸(위쪽 `근원` 같은 줄임 글자, 마우스를 올리면 전체 이름), 팔레트 스폰 버튼(그 번호의 지금 역할, 이 방에서 바꾼 번호는 `*`), 스폰 자리 성격의 번호, **게임 화면**의 색 고리와 꼬리표가 같은 색을 쓴다. 팔레트 아래 범례가 있다.

(Layout-Roles) 오른쪽 **스폰 자리 성격**에서 번호마다 근접·원거리·돌진을 켜고 끄고, **자동 웨이브에서 뺄 몬스터**에서 몬스터를 고른다. 자리 성격·빼기가 있는 방은 맞는 Encounter만 자동으로 뽑고, Unity Validate가 층·문 조합마다 맞는 Encounter가 있는지 확인한다(31번 §2.4, `Tools > Verify Room Layout Roles`).

(Layout-Preview) 격자 아래 **게임 화면**을 켜면 실제 게임 그림(방 배경·벽, 장애물·함정·상자, 이어진 구덩이)으로 보이고, 옆 목록에서 웨이브를 고르면 직접 지정한 몬스터가 게임 규칙대로 자리에 선다(엘리트는 1.5배, 챔피언은 속성 색 외곽선). 편집은 그대로 된다. 그림은 Unity `Trickal Fan Game > Tools > Export Room Editor Preview Art`가 Play Mode에서 렌더링해 `tools/room-layout-editor/preview-art/`에 저장한 것이므로, 장애물·적 그림이 바뀌면 이 메뉴를 다시 실행하고 `build.py`를 돌린다. 배치 실행: `Unity -batchmode -projectPath game -executeMethod TrickalFanGame.Editor.RoomEditorPreviewArtExport.ExportBatch -logFile <로그>` (`-quit`·`-nographics` 없이).

소스: `tools/room-layout-editor/editor.html` / 생성기: `build.py` / 브라우저 검증: `test.cjs`.
검증 실행: `node tools/room-layout-editor/test.cjs <playwright 모듈 경로>` (설치된 Edge 사용, 임시 프로필, headless). 제한된 환경에서 Edge IPC가 차단되면 권한이 허용된 실행을 사용한다.


#### 방 통로 정책 검수 (2026-11-17)

- Edit Mode 자동 검증: `Trickal Fan Game > Tools > Verify Room Layouts With Regressions`. 파괴형/주기 가시 장벽 허용, 상시 바닥 가시 장벽 거부 및 기존 방·Encounter 회귀를 검사한다.
- Play 수동 검수: 편집기에서 새 방에 문 바로 앞을 피해 불 장벽 또는 주기 가시 띠를 만들고 내보내기 → Validate → Import. Game Scene F1 → `— Layout —` → `Show layouts` → `Force <id>`.
- 기대 결과: 불을 공격해 길을 열고 내부 적을 처리할 수 있으며, 주기 가시가 내려간 타이밍에 필수 경로를 통과할 수 있다. 같은 필수 경로를 `^`로 완전히 막은 방은 Validate 단계에서 거부되어야 한다. 임포터 통과만으로 실제 플레이 난이도·무피해 타이밍 검수가 완료된 것은 아니다.


### 클로버 보상 선택 UI (2026-11-17)

- `SampleScene`의 기존 보상 선택 Overlay에 카드·확정 버튼 원화와 Menu 공용 장식을 연결한다. 보상 추첨·지급 계약은 변경하지 않는다.
- Edit Mode 재적용: `Trickal Fan Game > UI > Apply Clover Reward UI`. 보상 Overlay만 수정하고 Scene을 저장한다. 기존 이름의 오브젝트를 재사용한다.
- 정적 화면 캡처: `Trickal Fan Game > UI > Capture Clover Reward UI`. `output/menu-review/reward-clover-1920x1080.png`, `reward-clover-1280x720.png`에 저장한다. 예시 아이템과 임시 카메라는 저장하지 않는다.
- 배치: `TrickalFanGame.Editor.RewardUiArtworkSetup.ApplyVerifyAndCaptureBatch` (그래픽 필요, `-nographics` 제외). 적용 후 `Week16Reward2Verification.Verify`로 카드 내용·방향키 이동·확정·취소·후보 유지 재열기를 검사하고 두 해상도로 렌더한다.
- Play 수동 확인: `SampleScene`에서 보상 제단에 상호작용해 창을 연다. 마우스 또는 좌우 방향키로 후보 선택 → 하단 선택으로 포커스를 옮겨도 선택 카드의 노란 테두리와 `[선택 중]`이 유지되어야 한다. 취소 후 재열기 시 후보가 유지되고, 확정은 1회만 지급되어야 한다. 실제 Play 미술·입력 확인은 별도다.

- 보상 UI 후속 조정: 전용 `reward-title-plaque.png`를 비율 유지로 표시한다. 선택 중인 카드에만 상태 문구·클로버가 보이며, 등급은 한글만 표시한다. 카드 안 선택 버튼과 상하 안내 문구는 제거하고 하단 확정·취소만 유지한다. 카드 전체를 클릭하거나 방향키로 선택한다. 카드와 하단 버튼 사이에는 약 70px(1920×1080 기준)의 간격을 둔다.

- 2026-11-18 보상 UI: 기존 디자인의 넓은 헤더 원화와 진한 금색 테두리 선택 카드 원화를 연결했다. 선택 카드에만 보라 리본 전체가 나타난다. 권능의 보상 카드 하단은 `방 N개 클리어로 충전`만 표시한다. 아이템 그림·상태 클로버를 우측으로 조정하고 설명 위 여백을 늘렸으며 취소 버튼은 선택 버튼의 불투명 영역 크기에 맞췄다. 검증 진입점은 위와 동일하다.

### 클로버 상점 UI (2026-11-18)

- 원화: `output/art/shop-ui-v1/`(원본, gitignore)를 알파 영역으로 잘라 줄인 사본이 `game/Assets/Art/UI/Shop/`에 있다. 배치값은 UI 배치 편집기(`.agents/skills/ui-layout-editor`, `output/art/shop-ui-v1/shop-ui-layout-editor.html`, 저장 키 `shop-ui-v2`)에서 정한다.
- 배치 갱신: 편집기 `build.py`의 기본값을 바꾼 뒤 `python -I output/art/shop-ui-v1/editor/build.py`, `python -I output/art/shop-ui-v1/editor/export_unity.py`를 실행한다. 원화 사본과 생성 파일 `game/Assets/Editor/ShopUiArtworkLayout.cs`가 다시 만들어진다. 이 C# 파일은 직접 고치지 않는다.
- Edit Mode 적용: `Trickal Fan Game > UI > Apply Clover Shop UI`. 상점 Overlay를 원화로 바꾸고 구매 확인 팝업(`Purchase Popup`)을 추가한 뒤 Scene을 저장한다. Shop-0·Elif-3 Setup을 다시 실행해도 원화가 적용된 상점이면 다시 입힌다.
- 정적 화면 캡처: `Trickal Fan Game > UI > Capture Clover Shop UI`. `output/menu-review/shop-clover-*.png`(상점), `shop-clover-popup-*.png`(구매 팝업)를 1920×1080·1280×720으로 저장한다. 예시 상품은 저장하지 않는다.
- 배치: `TrickalFanGame.Editor.ShopUiArtworkSetup.SetupVerifyAndCaptureBatch`(그래픽 필요, `-nographics` 제외). 적용 후 `Week22Shop0Verification`·`Week23Shop1Verification`·`Week27Elif3Verification`의 `Verify`를 실행하고 렌더한다. 검증만은 `ShopUiArtworkSetup.Verify`.
- 동작: 마우스 호버나 방향키가 칸을 고른다. 방향키를 누르고 있으면 0.35초 뒤부터 0.09초마다 반복 이동한다. 좌우는 같은 줄, 위아래는 같은 열 안에서 순환하고, 2열 아래에는 투자, 3열 아래에는 닫기 버튼이 있어 위아래 순환에 포함된다(버튼 줄에서 좌우로 투자↔닫기, Enter로 누름). 투자 목록도 위아래로 순환한다. 클릭이나 Enter로 살 수 있는 상품이면 구매 팝업을 열고, 팝업은 구매가 선택된 채 열리고, 좌우 방향키(A/D)나 마우스 호버로 취소·구매를 고른다(보라 테두리). Enter는 고른 버튼을 누른다. Esc·취소·X는 팝업만 닫는다. 살 수 없는 상품(골드 부족 등)은 가격이 빨간색이고 팝업을 열지 않는다. 설명 말풍선은 팝업의 아이템 그림에 마우스를 올리면 보인다. Enter로 연 팝업은 바로 보이고, 마우스를 움직이면 그때부터 호버를 따른다. 말풍선은 설명 길이에 맞춰 아래 여백(`ShopView.TooltipBottomPadding`)을 남기고 아래로 늘어난다. 소모품 설명은 `ShopView.DescribeConsumable`의 효과 문구다. 투자 줄도 같은 팝업으로 확인한 뒤 투자한다.
- Play 수동 확인(2026-11-18 사용자 확인 완료. 버튼 선택 테두리의 마지막 모양·색 수정은 정적 렌더로만 확인): `SampleScene`에서 상점에 들어가 E로 연다. 호버·방향키 선택, 골드 부족 칸의 빨간 가격과 클릭 무반응, 구매 팝업 열기·구매·취소, 설명이 긴 아이템에서 말풍선이 아래로 늘어나는지, 투자 화면, 골디 상점(그림·제목·대사)을 확인한다.

### 보스룸 포탈 v2 미리보기 (2026-11-19)
- 메뉴: `Trickal Fan Game/Effects/Preview Boss Room Portal`.
- 별도 Preview Scene에서 실제 런타임 스프라이트·재질을 사용한다. 재생/정지, 시간 슬라이더, 속도, 카메라 크기, Restart 제공.
- 검사: `Trickal Fan Game/Effects/Verify Boss Room Portal` (`FloorPortalArtworkVerification.Verify`).
- 실제 배경과 캐릭터 가림은 Game Scene → F1 → Boss F1/F2에서 별도 Play 확인.

### 보스 발 판정 조정 도구 (2026-11-19, Boss-Pattern-0)

- 렌더: Unity 배치 `TrickalFanGame.Editor.BossFeetLayoutExporter.ExportBatch` (`-batchmode -quit`, 그래픽 렌더가 필요하므로
  `-nographics` 제외). 층별 보스방(`room-boss-floor-1/2/3`)의 바닥과 앞쪽 생울타리, 보스의 서 있기·걷기·바닥에 붙은 뛰기 프레임,
  `GroundShadow`, 플레이어를 `output/boss-feet-review/`에 PNG로 내보내고 몸 원·발 원·설 수 있는 영역 수치를 `manifest.json`에
  담는다. 씬·Prefab은 저장하지 않는다. 같은 프로젝트를 연 Unity 에디터가 있으면 실행되지 않는다.
- HTML: `python scripts/boss-feet-tuner/build.py` → `output/boss-feet-review/boss-feet-tuner.html`(이미지 내장, 오프라인).
  보스·벽 위치·자세를 고르고 발 폭·발 높이·발 내림을 슬라이더나 키(←→ 폭, ↑↓ 높이, PageUp/PageDown 내림,
  Shift 0.05)로 바꾸면 멈추는 자리가 바로 바뀐다. 폭과 높이가 같으면 원, 다르면 캡슐이다. 발 좌우 위치(그림을
  뒤집지 않았을 때 기준, 뒤집으면 함께 뒤집힘)와 발 내림(음수는 위로)은 슬라이더나 캔버스의 초록 발 끌기로 바꾼다. 값은 브라우저에 자동 저장되고 "공유할 값"을 복사해 전달한다.
- 확인 근거: 2026-11-19 Unity 6000.3.22f1 배치 종료 코드 0, 3개 보스 렌더, 헤드리스 Edge로 첫 화면 렌더 확인.
- 후면 오로라 추가: 미리보기의 `Portal layer` / `Aurora layer`로 개별 표시, 12초 시간 슬라이더로 반복·정지 확인. 실제 Game Scene에서 `PortalAurora`의 크기·밝기·속도를 조절할 수 있다. 후광 색은 포탈 원화 고리에서 자동으로 가져온다.
- 렌더 포함 단독 배치: `TrickalFanGame.Editor.FloorPortalArtworkVerification.VerifyAndCaptureBatch`. 이미지 출력 `game/Logs/portal-aurora-preview.png`.

### 새마음금고 황금 기둥 원화 검증 (2026-11-20)

- Edit Mode 메뉴: `Trickal Fan Game/Effects/Verify Saemaeum Gold Pillar Artwork`.
- 배치: `TrickalFanGame.Editor.SaemaeumGoldPillarArtworkVerification.Verify`. 별도 Setup이나 Scene 저장 없이 전용 원화·경미한 파손·큰 균열·파괴 셀·3타 제거를 검사한다.
- 성공 로그: `Saemaeum gold pillar artwork verification passed: six cells, two damage states, four breakup cells, hold and fade, three-hit removal.`
- Play 수동 확인: Game Scene에서 `F1 → — Boss room — → Boss F2`로 이동해 새마음금고 기둥 소환을 기다린다. 사각 금 기둥과 뾰족한 흙이 표시되고 첫 타격 후 경미한 파손, 두 번째 타격 후 큰 균열 유지, 세 번째 타격 후 충돌 즉시 제거, 파괴 4셀(0.48초) 뒤 마지막 셀 0.35초 유지와 0.45초 페이드 아웃(그림자도 함께)을 확인한다. 보스가 밟거나 착지해 부술 때도 같은 연출이 나오는지, 방 이동 뒤 파편이 남지 않는지 확인한다.
- 규격·실행 결과: `docs/art-prompts/saemaeum-gold-pillar-v1/runtime-integration.md`.

### 새마음금고 메테오 원화 연결 검증 (2026-11-20)

- 메뉴: Trickal Fan Game/Effects/Verify Saemaeum Gold Meteor Artwork
- 배치 메서드: TrickalFanGame.Editor.SaemaeumGoldMeteorArtworkVerification.Verify
- 일체형 낙하 4프레임, 35° 대각 낙하(왼쪽 위 → 오른쪽 아래)·0.6초 낙하, 착지 4프레임·마지막 셀 0.1초 유지 후 0.25초 페이드(기둥 잔해보다 빨리 사라짐)를 검사한다.
- 실제 Play 검수: docs/art-prompts/saemaeum-gold-meteor-v1/unity-integration.md 참고. 미술 수용 대기.

### 보스 연출 조정 (2026-11-20, 베타 5번)

- 새마음금고 2페이즈 예고: 사용자 원화 4프레임(놀람·짜증·포효·씩씩댐)을 `Assets/Resources/CombatEffects/saemaeum-vault-phase-two.png`(2×2, 셀 1024, PPU 400, 중앙 피벗, `Vault_Hop_0`의 상자 위치·크기에 맞춤)로 넣었다. 페이즈 전환 1.6초 동안 재생하고(포효 프레임에 떨림), 이 동안 무적이며 맞으면 "0"이 뜬다(`Health.AnyDamageBlocked`).
- 새마음금고 착지 충격파: `SaemaeumLandingShockwave`. 착지할 때 보스 그림자 위치에서 얇은 밝은 고리와 넓은 금빛 고리가 바닥 타원으로 퍼져 착지 반경의 1.1배에서 사라진다(0.5초, 피해 없음, 보스 소유로 방 이동 시 정리).
- 황금 기둥 그림자: 방 금바위(`obstacle-gold-rock`) 프로필을 쓰던 것을 전용 `saemaeum-gold-pillar` 프로필로 분리했다. 그림자 검수 페이지 144번 "새마음금고 황금 기둥"(143번은 함께 빠져 있던 머드케이크 함정)에서 사용자가 정한 값(너비 1.97, 두께 0.36, 위치 (0, 0.21), 진하기 0.67, 2026-11-20)을 `GroundShadowProfiles.json`에 반영했다. 페이지 재생성: `GroundShadowPreviewExporter.ExportBatch` → `python scripts/build-ground-shadow-review.py`.
- 크레용사용 검 공격 중 이동(2026-11-20): 검을 들어 올림·내려침·마무리(0.2초) 동안 이동 속도 0.6배(`swingMoveSpeedMultiplier`). 휘두르기 전 다가가는 동안은 원래 속도.
- 크레용사용: 걷기 보폭 1.6 → 2.6(같은 이동 속도에서 다리 움직임 약 60%), 변신 전환 1.25초 → 2.9초(크레용사용 동작 조정 도구 사용자 값: 프레임 0.30/0.70/1.00/0.25초 + 각성 모습 경직 0.65초·떨림 0.02, 전체 무적, 맞으면 "0").
- 보스 걷기 프레임 깜빡임(2026-11-20): 물리는 50Hz인데 보스 이동은 화면 프레임마다 한 번 예약되므로, 50fps 아래(에디터 큰 방 등)에서는 물리 틱 일부가 "이동 없음"으로 보여 걷기 주기가 매번 0번 프레임으로 돌아갔다. `BossMovementAnimator`는 이제 이동 없는 물리 틱이 5번(0.1초) 이어져야 멈춤으로 보고, 빈 틱에는 현재 자세를 유지한다(크레용사용·새마음금고·부스러기 공통). 빌드(60fps 이상)에서는 원래 정상.
- 검증: `SaemaeumGoldPillarArtworkVerification.Verify`, `SaemaeumGoldMeteorArtworkVerification.Verify`, `CrayonHeroAttackAnimationVerification.Verify`, `Week15Boss2Verification.Verify`.
- Play 수동 확인: Game Scene → `F1` → `— Boss room —` → `Boss F2`(새마음금고: 체력 절반에서 분노 4프레임·무적 0 표시, 착지 고리, 메테오 대각 낙하·속도·잔해 페이드, 기둥 파괴 후 유지·페이드) / `Boss F3`(크레용사용: 넓은 방 걷기 다리 속도, 변신 길이·경직, 변신 중 0 표시).

### 크레용사용 동작 조정 도구 (2026-11-20)

- 생성: `python -I scripts/crayon-motion-tuner/build.py` → `output/crayon-motion-tuner/crayon-motion-tuner.html`(프레임 내장, 파일로 바로 열림). Pillow 필요.
- 걷기: `CrayonHero_Walk_*`·`CrayonHero_Golden_Walk_*`를 PPU 400 × 보스 배율 3.6 크기로 1단위 눈금 바닥 위에서 실제 이동 속도로 걷게 한다. 보폭(8프레임 한 주기 이동 거리)·이동 속도·1/2페이즈를 바꾸고 초당 프레임을 표시한다. 게임 규칙은 `BossMovementAnimator`의 `cycle += 이동거리 / strideLength`.
- 변신: `CrayonHero_Awaken_0~3` 각 프레임 길이, 경직 길이, 3번 프레임 번쩍임, 경직 떨림 세기를 조절하고 타임라인·재생 위치로 확인한다.
- 값은 브라우저에 자동 저장되며 "공유할 값"을 복사해 전달한다. 게임에는 자동 반영되지 않는다.

## 사운드 믹서

효과음이 BGM에 묻히는지 게임 기본 볼륨에서 듣고 조절하는 오프라인 페이지다.

1. 저장소 루트에서 `python tools/sound-mixer/build.py`를 실행한다. 큐를 추가·변경한 뒤에도 다시 실행한다.
2. 생성된 `tmp/sound-mixer.html`을 Edge 또는 Chrome으로 연다. 파일을 다른 폴더로 옮기면 음원 상대 경로가 깨진다.
3. 전투 BGM을 재생한 상태에서 효과음의 `재생`(겹쳐 재생 가능)과 `반복`(게임 주기 간격)을 눌러 듣고 슬라이더로 조절한다.
4. `변경값 복사`로 나온 `CombatSfxSetup.Cues` 줄을 반영하고 `TrickalFanGame.Editor.CombatSfxVerification.SetupAndVerifyBatch`를
   실행한다. BGM 믹스 게인은 현재 게임에 대응 값이 없어 주석으로만 나오며, 반영하려면 코드 변경이 필요하다.
5. 새 음원을 들어 볼 때는 파일을 `tmp/sound-candidates/`에 넣고 `tools/sound-mixer/build.py`의 `CANDIDATES`에 한 줄을
   추가한 뒤 다시 빌드한다. "새 후보 비교"에서 `후보`·`현재`를 번갈아 듣고, 고른 값은 `// 후보 …` 줄로 내보내진다.
   겹쳐 울리는 소리는 `CANDIDATE_SCENES`에 장면으로 적고 `editable=True`면 겹마다 시작 시점을 조절할 수 있다.

## 황금 용사 트럭 쓰러짐 소리 타이밍 에디터

트럭 연출(대기 → 달려옴 → 충돌 프레임 → 빠져나감)을 보면서 엔진·경적·브레이크·충돌·떠나는 엔진 소리의 시점과 쓸 구간을 맞추는
오프라인 페이지다. 그림·음원을 모두 내장하므로 파일을 바로 열면 된다.

1. 저장소 루트에서 `python tools/truck-defeat-editor/build.py`를 실행한다. 그림 자료
   `output/crayon-hero-truck-defeat/assets.json`이 필요하다(`scripts/split-truck-defeat-and-erpin-victory.py`가 만든다).
   기본값은 `CrayonHeroTruckDefeatSetup`(타이밍·`Sounds`)과 `CombatSfxSetup`(트럭 큐 볼륨)에서 읽으므로 값을 반영한 뒤 다시 빌드한다.
2. `tmp/truck-defeat-editor.html`을 Edge 또는 Chrome으로 연다. 처음 열 때 이전 트럭 에디터에서 맞춘 그림 배치를 이어받는다.
3. 소리 트랙에서 블록을 끌어 시점을(구간 경계에 붙음, Alt는 안 붙음), 왼쪽 끝으로 녹음 앞부분을, 오른쪽 끝으로 길이를
   조절한다. 각 소리는 기준 시점(죽음·달려오기·충돌·빠져나가기) + 오프셋으로 저장되어, 트럭 타이밍을 바꿔도 충돌음은 충돌에 붙어 있다.
4. `수정 요청문`으로 나온 `CrayonHeroTruckDefeatSetup.Sounds` 줄과 볼륨을 반영하고
   `TrickalFanGame.Editor.CombatSfxVerification.SetupAndVerifyBatch`(볼륨) →
   `TrickalFanGame.Editor.CrayonHeroTruckDefeatSetup.ApplyAndVerifyBatch`(시점)를 실행한다.
5. Play 확인: Game Scene에서 `F1 > — Boss room — > Boss F3`로 크레용사 보스방에 가서 황금 용사(2페이즈)를 처치한다.

## 권능 타이밍 에디터

1. Unity Edit Mode에서 `Trickal Fan Game > Audio > Power Timing Editor`를 열고 상단에서 권능을 선택한다. 선택한 권능의 런타임 이펙트가 미리보기 방에 표시된다.
2. `재생`으로 효과음과 함께 확인한다. 타임라인 맨 위를 누르거나 1프레임 버튼으로 이동한다. 주황색 표시와 기준점 버튼은 선택한 권능의 발동·첫 타격·낙뢰·착탄 시점에 대응한다.
3. 파형을 좌우로 끌어 시작점을 옮긴다. 팝핀스타 낙하음은 시전 상대, 폭발음은 착탄 상대다. 착탄까지 걸리는 시간을 바꿔도 폭발음의 상대 오프셋은 유지된다.
   숫자 필드로 원본에서 시작할 위치, 길이, 페이드 인·아웃, 볼륨을 조절한다. 드래그 중 `Alt`를 누르면 기준점 자동 맞추기가 해제된다.
4. `게임에 저장`을 누르면 `Assets/Resources/PoppinStarTiming.asset`과 `Assets/Resources/PowerSoundTiming.asset`에 변경값을 반영한다. 다음 시전부터 저장값을 사용한다.
5. Play 확인은 적이 있는 방에서 `F1 > — Power (R) — > Drop`으로 확인할 권능을 얻고, `Fill gauge` 후 `R`로 시전한다.

### 권능 충전 (Charge-0, 2026-12-02)

- 33번 §3.1·§3.2: 처음 슬롯에 들어오는 권능 인스턴스(바닥 픽업·3택1·상점)는 가득 찬 게이지로 시작하고, 교체로 배출했던
  인스턴스는 배출 때 게이지로 돌아온다. 전투방 클리어 충전량은 `RoomProfile.powerClearCharge`(`large` 2, 나머지 1)이고 보스방은
  크기와 무관하게 `PlayerPowerSlot.BossClearCharge` = 2다. 상한을 넘는 몫은 버린다. 새 방 모양은 `Charge0PowerChargeSetup`에
  값만 추가한다.
- Setup: `Trickal Fan Game > Power > Setup Charge-0 Room Clear Charge`(재실행 시 변경 없음).
- 단독 검사: `Trickal Fan Game > Power > Verify Charge-0 Room Clear Charge`. 배치: `TrickalFanGame.Editor.Charge0PowerChargeVerification.SetupAndVerifyBatch`
  (Setup 2회 후 검사, `-nographics` 가능). 2026-12-02 종료 코드 0, Power-1·Power-2 `Verify`도 통과.
- Play 확인: `F1 > — Power (R) — > Drop`으로 권능을 주워 게이지가 가득 찼는지 본 뒤 `Empty gauge`로 비우고, 큰 방(`large`)
  하나·일반 전투방 하나·보스를 클리어해 각각 2·1·2칸 차는지 본다. 다른 권능과 교체를 반복해도 게이지가 다시 차지 않아야 한다.

### 마도공학배터리·과충전 (Battery-0, 2026-12-02)

- 33번 §3.4: `artifact-magitech-battery`(희귀·1스택·보물방+상점 풀, 효과 93 `PowerOvercharge`). 가진 동안
  `PlayerPowerSlot.ChargeCapacity`가 필요 칸 × 2가 되고, 획득 시 1칸 충전(기본 게이지 먼저)한다. `R`은 필요 칸만큼만 쓰고
  과충전은 다음 게이지로 남는다. HUD(`GamePowerHudView`)는 같은 칸 위에 과충전을 아래부터 빨간색으로 그려 게이지 높이가
  그대로다. 배터리를 잃는 경로(Magic-1)는 `PlayerPowerSlot.RemoveOverchargeSource`로 들고 있는 게이지를 필요 칸으로 자른다.
- Setup: `Trickal Fan Game > Power > Setup Battery-0 Magitech Battery`(에셋 GUID 유지, 선택 보상 풀에 한 번만 추가, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Power > Verify Battery-0 Magitech Battery`. 배치:
  `TrickalFanGame.Editor.Battery0MagitechBatteryVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 회귀 묶음:
  `VerifyWithRegressionsBatch`(Charge-0·Power-1·Power-2·Pool-0·Reward-3·개발 패널·Verify-0 계약). 2026-12-02 둘 다 종료 코드 0.
- Play 확인: `F1 > — Power (R) — > Drop`으로 권능을 줍고 `Empty gauge`로 비운 뒤 `F1 > — Artifact — > Drop 마도공학배터리`를
  주워 1칸 찼는지 본다. `Fill gauge`로 상한까지 채우면 모든 칸이 빨간색(`gauge n/n (overcharge n, max 2n)`)이어야 하고, `R`을
  쓰면 금색 가득 찬 게이지로 돌아와 한 번 더 쓸 수 있어야 한다. 과충전 상태로 다른 권능과 교체했다 다시 주우면 빨간 칸이
  돌아와야 한다.

### 배터리 드롭 (Battery-1, 2026-12-02)

- 33번 §3.3: `Assets/Prefabs/PowerBatteryPickup.prefab`(`PowerBatteryPickup`, 드롭·소모품 ID `battery`, 사용자 원화
  배터리팩 `Resources/UserArtwork/power-battery.png`, PPU 2000). 하트처럼 밀리는 바닥 픽업이고, 닿으면 권능 게이지 1칸(기본 → 과충전 순)을 채운다.
  권능이 없거나 게이지(과충전 포함)가 가득 차 있으면 바닥에 남고, `R`로 자리가 생기면 다시 닿을 때 주워진다.
- 출처(초기값): 일반 상자 10%(`ChestContentTable.normalBatteryChance`, 소모품 가중치와 별도로 마지막에 굴려 같은 seed의 나머지
  내용은 그대로), 기본 장애물 2.4%(`obstacle-basic-drop-table` 3% → 5.4%, `battery` 가중치 80. 다른 후보는 3% 유지, 상점
  장식 표는 배터리 제외), 엘리트 처치 후보(`elite-kill-drop-table` 가중치 10, 약 9%. 챔피언 표는 그대로), 상점 소모품
  `배터리팩` 5골드.
- Setup: `Trickal Fan Game > Power > Setup Battery-1 Power Battery Drops`(Prefab·표·카탈로그 GUID 유지, 글리프 보강). 수치는
  `Battery1PowerBatterySetup`에 있고 Obstacle-1·Drop-0·Variant-0·Special-4 Setup이 같은 값을 읽는다.
- 단독 검사: `Trickal Fan Game > Power > Verify Battery-1 Power Battery Drops`. 배치:
  `TrickalFanGame.Editor.Battery1PowerBatteryVerification.SetupAndVerifyBatch`. 회귀 묶음 `VerifyWithRegressionsBatch`
  (Battery-0·Charge-0·Obstacle-1·상점 장식·Drop-0·Variant-0·Chest-1·Chest-2·Balance-1·Drop-1·Special-4·개발 패널).
  2026-12-02: 단독 종료 코드 0. 회귀 묶음은 Drop-0의 "1·2층 열쇠 약 3개"(2.17)에서 멈췄고 배터리 유무와 무관(A/B 모두
  2.166, 진행 중인 Layout 변경 영향)했으며, 나머지 회귀는 따로 실행해 모두 통과했다.
- Play 확인: `F1 > — Power (R) — > Drop battery (+1 charge)`. 권능 없이 떨어뜨리면 밀리기만 하고, 권능을 줍고
  `Empty gauge` 뒤 닿으면 1칸 차야 한다. 마도공학배터리를 가진 채 기본 게이지가 찬 상태면 빨간 칸이 1칸 늘어야 한다.


### 리스티의 게임 컨트롤러 (Reroll-0, 2026-12-02)

- 33번 §3.5: `single-spell-listy-game-controller`(희귀 일회용 스펠, 효과 94 `RerollCurrentRoomRewards`, 사용자 원화
  `Resources/UserArtwork/single-spell-listy-game-controller.png`). 현재 방에서 아직 얻지 않은 보상을 다시 뽑는다
  (`RoomRewardReroll`): 3택1(열기 전이든 열었다 닫았든, 권능 카드는 권능으로), 상점의 팔리지 않은 칸(칸 종류 유지·새 가격),
  바닥 아티팩트(보물방 풀)와 바닥 스펠(모든 스펠, 등급 가중치). 방마다 `RoomRunState.RerollCount`를 세고 3택1 seed 키는
  `<보상 ID>:reroll-<횟수>`(0회면 보상 ID 그대로라 컨트롤러를 안 쓴 Run은 예전과 같다), 상점은 재고 seed와 다시 뽑은 순번,
  바닥 픽업은 방 콘텐츠 seed와 순번으로 굴린다. 대상이 없으면 거부되고 슬롯에 남는다.
- Setup: `Trickal Fan Game > Power > Setup Reroll-0 Game Controller`(에셋 GUID 유지, 상자 표는 스펠 목록만 갱신, 희귀 스펠
  장애물 변형 갱신, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Power > Verify Reroll-0 Game Controller`. 배치:
  `TrickalFanGame.Editor.Reroll0GameControllerVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 회귀 묶음
  `VerifyWithRegressionsBatch`(Reward-1·Reward-3·Power-2·Drop-2/Shop-2·Spell-4·Chest-1·개발 패널·원화·Verify-0 계약·
  Spell-6·Shop-1, 원화 렌더 때문에 `-nographics` 없이 실행). 2026-12-02 둘 다 종료 코드 0.
- 글리프: `DefaultFontSetup`(`Trickal Fan Game > Fonts > Setup Default Font`)이 모든 아이템 이름·설명 글자를 TMP 글꼴에
  넣는다(이름만 바꾼 경우, 예: 앨리스의 타로카드).
- Play 확인: `F1 > — Spell slot — > Drop 리스티의 게임 컨트롤러`로 얻는다. 패널의 `Reroll xN   targets: ...` 줄이 현재 방의
  다시 뽑은 횟수와 대상(3택1·상점·바닥 아티팩트·스펠)을 보여준다. 보물방 3택1을 열어 카드를 본 뒤 닫고 `Shift`로 쓰면 카드가
  바뀌고 권능 카드는 권능으로 남아야 한다. 상점에서 쓰면 팔리지 않은 칸이 같은 종류의 새 상품·가격으로 바뀌어야 한다.
  빈 시작 방에서는 써지지 않고 슬롯에 남아야 한다.
### 획득 상한 폐지·효과 상한 (Stack-0, 2026-12-02)

- 33번 §3.7: 아티팩트는 몇 개든 얻는다. 효과마다 `ItemDefinition.stackRules`(`ItemEffectStackRule`)가 한계와 2개째부터의
  증가량을 정하고, `maxStacks`는 효과 상한(그 뒤로 아무것도 안 변하면 보상 가중치 0)이다. 보상 가중치는 보유 스택마다 등급
  배율을 곱한다(`ArtifactRewardSelector.GetStackWeight`).
- Setup: `Trickal Fan Game > Stack-0 > Setup Artifact Stack Rules`(규칙 25종 기록, 규칙 없는 활성 아티팩트의 `maxStacks`를
  효과 상한 0으로 맞춤. 다시 실행하면 0개 갱신).
- 단독 검사: `Trickal Fan Game > Stack-0 > Verify Artifact Stack Rules`. 배치:
  `TrickalFanGame.Editor.Stack0ArtifactStackVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 회귀 묶음
  `VerifyWithRegressionsBatch`(Phase G 계약·효과·보상, Pool-0·1·2, Exclusive-0, Content-0, Reward-2·3, Range-0, Chest-2,
  Flight-0, Shop-0, Artifact-2·3, Passive-1~4, Dynamite-0, Battery-0, Reroll-0, 개발 패널, Verify-0 계약, `-nographics` 없이).
  2026-12-02 둘 다 종료 코드 0.
- Play 확인: `F1 > — Artifact —`의 `Drop` 줄에 `(xN cap M wP%)`가 보인다. 예: 날씨는 맑음 카드를 3번 Drop해 주우면
  번개가 9타마다(190%) 나오고, 시스트의 가짜 날개는 1개 뒤 `w0%`가 된다. ESC 획득 아티팩트 목록의 설명도
  `기본 공격 9회 적중마다 공격력의 190% 번개 피해`로 바뀌어야 한다(다른 곳은 첫 개 수치). 보상 카드·상점은 `현재 스택 N`(효과 상한이
  있으면 `/ 효과 최대 M`)을 보인다.

### 롤렛의 마술도구 (Magic-1, 2026-12-02)

- 33번 §3.6, 23번 §10: `jjangsem-rolet-magic-tool`(희귀 짱셈스펠, 효과 95 `ReplaceHeldArtifacts`, 사용자 원화
  `Resources/UserArtwork/jjangsem-rolet-magic-tool.png`). 상자 표의 짱셈스펠 목록에만 들어간다(선택 보상·상점 풀 없음).
  쓸 때마다 Run seed와 Run의 사용 순번(`RunProgress.MagicToolUseCount`)으로 50%씩 고른다(`RoletMagicTool`).
  - 전부 다시 뽑기: 가진 아티팩트 스택마다 **모든 아티팩트**(선택 보상 풀 + 황금 전용, 등급 무관)에서 보상 가중치로 뽑는다.
    새로 뽑은 스택 수만큼 가중치가 줄고, 효과 전용이 효과 상한에 닿으면 0이라 가짜 날개는 두 번 나오지 않는다.
  - 하나로 중첩: 가진 스택 중 하나(무작위, 많이 가진 아티팩트일수록 잘 나옴)로 모든 스택을 바꾼다.
- 교체(`PlayerInventory.ReplaceArtifacts`)는 아티팩트 효과를 모두 지우고(`PlayerStats.BeginArtifactRebuild`, 효과 컴포넌트의
  `ClearArtifactConfiguration`) 새 스택을 처음부터 다시 적용한다. 타로카드·권능·방 한정 버프와 레거시 스펠은 그대로다.
  최대 체력·최대 SP·권능 과충전은 차이만 반영한다(늘면 그만큼 회복, 남는 배터리는 게이지를 자르지 않음). 획득 시 효과(골드·
  엘리프·방어막·배터리 충전)는 원래 없던 스택에만 발동한다(G6). 가짜 날개를 잃으면 착지한다(`PlayerFlight.StopFlying`). 발 중심이
  구덩이 위면 0.7초 동안 작아지며 떨어지고 Run이 끝난다(`PlayerPitFall`, 레비의 단도·무적 무시, 사망 사유 "구덩이 추락").
  Run 기록(`AcquiredItems`)은 추가하지 않는다(마술도구 자체만 기록). 아티팩트가 없으면 거부되고 슬롯에 남는다.
- Setup: `Trickal Fan Game > Power > Setup Magic-1 Rolet Magic Tool`(에셋 GUID 유지, 상자 표는 짱셈스펠 목록만 갱신, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Power > Verify Magic-1 Rolet Magic Tool`. 배치:
  `TrickalFanGame.Editor.Magic1RoletMagicToolVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 교체 검사는 "X를 가진 뒤
  Y로 바뀐 플레이어"와 "Y만 주운 플레이어"의 스탯·효과 컴포넌트가 같은지 전체 아티팩트로 비교한다. 회귀 묶음
  `VerifyWithRegressionsBatch`(Stack-0·Battery-0·Jjangsem-2·Chest-2·개발 패널·원화·Verify-0 계약, `-nographics` 없이).
  2026-12-02 단독·회귀 모두 종료 코드 0.
- Play 확인: `F1 > — Artifact —`에서 아티팩트 몇 개를 Drop해 줍고, `F1 > — Spell slot — > Drop 롤렛의 마술도구`로 얻어 `Shift`로
  쓴다. 패널의 `Magic tool xN   last RerollAll|StackOne → 이름 (N stack(s))` 줄이 결과를 보여주고, HUD 아티팩트 줄과 ESC 목록이
  새 구성으로 바뀌어야 한다. 아티팩트가 없을 때는 써지지 않고 슬롯에 남아야 한다. 낙사 확인: `F1 > — Artifact — > Drop 시스트의
  가짜 날개`로 날면서 구덩이 위에 서서 마술도구를 쓰고, 결과가 날개를 없애면 캐릭터가 작아지며 게임오버가 되어야 한다.

### 앨리스의 가짜마법 (FakeMagic-0, 2026-12-03)

- 33번 §3.8: `jjangsem-ellis-fake-magic`(희귀 짱셈스펠, 효과 96 `GambleBasicStats`, 사용자 원화
  `Resources/UserArtwork/jjangsem-ellis-fake-magic.png`). 상자 표의 짱셈스펠 목록에만 들어간다. 조건 없이 어디서나 쓸 수 있다.
  쓸 때마다 Run seed와 Run의 사용 순번(`RunProgress.FakeMagicUseCount`)으로 7종 스탯을 각각 타로카드 1회분의 −10~+20배로
  굴린다(`EllisFakeMagicDraw`, 비중 `e^(−0.06k)`). 몫은 타로카드와 따로 `PlayerStats`에 쌓인다.
- 전용 상한: 다른 출처는 공격 속도 5배·이동 속도 2배·탄속 2배에서 막히고, 가짜마법 몫만 7배·2.5배·2.5배까지 넘는다.
  치명타 확률은 100%를 넘어 표시되고 판정은 100%와 같다. 바닥은 기존과 같다.
- Setup: `Trickal Fan Game > Power > Setup FakeMagic-0 Ellis Fake Magic`(에셋 GUID 유지, 상자 표는 짱셈스펠 목록만 갱신).
- 단독 검사: `Trickal Fan Game > Power > Verify FakeMagic-0 Ellis Fake Magic`. 배치:
  `TrickalFanGame.Editor.FakeMagic0EllisFakeMagicVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 추첨 분포(6000회),
  seed 재현, 스탯별 전용 상한·바닥, 치명타 확률 100% 초과, 상한 판단, 슬롯 사용, 마술도구 재구성 뒤 유지를 확인한다.
  회귀 묶음 `VerifyWithRegressionsBatch`(Spell-6 타로카드·Pool-1·Stack-0·Magic-1·Jjangsem-2·Chest-2·개발 패널·원화·
  Verify-0 계약, `-nographics` 없이). 2026-12-03 단독·회귀 모두 종료 코드 0.
- Play 확인: `F1 > — Spell slot — > Drop 앨리스의 가짜마법`으로 얻어 `Shift`로 쓴다. 패널의
  `Fake magic xN   AttackDamage +0.4 ...   CRIT N%` 줄에 가짜마법 몫(타로카드 `Tarot` 줄과 별개)이 보이고, 상세 스탯·ESC 스탯이
  그만큼 바뀌어야 한다. 여러 번 써서 치명타 확률이 100%를 넘으면 표시가 100%를 넘고 모든 기본 공격이 치명타여야 한다.

### 스펠 등급 재조정 (Rarity-0, 2026-12-03)

- 33번 §3.9: 등급·이름은 에셋과 각 Setup 상수를 함께 바꿨다(Setup을 다시 실행해도 되돌아가지 않음). 스펠 추첨은
  `SpellRaritySelector`(60/25/12/3)로 상자·희귀 장애물·상점 스펠 칸·게임 컨트롤러가 함께 쓴다. 황금 상자는
  `ChestContentTable.ResolveArtifact`가 희귀 이상 후보(`GoldenCandidates`)에서 보상 가중치로 하나를 준다.
- 단독 검사: `Trickal Fan Game > Power > Verify Rarity-0 Spell Rarity`. 회귀 묶음:
  `TrickalFanGame.Editor.Rarity0SpellRarityVerification.VerifyWithRegressionsBatch`(Chest-2·Balance-1·Flight-0·Artifact-3·
  Obstacle-5·Shop-2·Reroll-0·Magic-1·FakeMagic-0·Jjangsem-0/1/2·Spell-5/6·HUD-7C·개발 패널·원화·Verify-0, `-nographics` 없이).
  2026-12-03 종료 코드 0.
- Play 확인: 황금 상자를 열어 희귀·전설 아티팩트가 나오는지, 날개·지갑이 매번 나오지 않는지 본다. `F1 > — Spell slot —`의
  Drop 목록과 획득 카드에서 바뀐 등급 색·라벨(전설/일반/희귀)과 새 이름을 확인한다. ESC의 나가기 확인창이 "현재 모험을
  끝낼까요?"·"모험 끝내기"로 보여야 한다.

### 행운 아티팩트 (Luck-1, 2026-12-03)

- 34번: `artifact-ui-four-leaf-clover`(우이의 네잎클로버, 행운 +1)와 `artifact-faded-flower`(빛바랜 꽃, 공격력 +25%·공격속도
  +15%·이동속도 +5%·행운 −1). 둘 다 전설·스택 제한 없음(`maxStacks` 0)이라 스택마다 행운과 스탯이 다시 더해진다. 효과 97
  `Luck`(`integerAmount` = 스택당 행운)은 `PlayerInventory`가 `PlayerLuck.AddArtifactLuck`으로 더하고, 롤렛의 마술도구
  재구성(`ReplaceArtifacts`)은 아티팩트 행운을 지운 뒤 새 스택으로 다시 센다. 이동속도는 기존 전체 상한(기본의 2배)을 따른다.
- 해금 전 제외: 두 아티팩트는 선택 보상 풀·보물방 풀(Pool-0 `Build`)에 들어 있지만 `ArtifactUnlocks.IsLocked`가 참인 동안
  `ArtifactRewardSelector.IsEligible`(보물방·보스·선택 보상·상점·상자·희귀 장애물·컨트롤러 다시 뽑기)과
  `RoletMagicTool.BuildPool`이 뺀다. 계정 해금 저장은 Field-0에서 `ArtifactUnlocks.SetUnlockedProvider`로 연결한다.
- 원화: `Resources/UserArtwork/<Item ID>.png`(사용자 제공, PPU 2000, 다른 아이템 원화와 같은 가져오기 설정).
- Setup: `Trickal Fan Game > Item > Setup Luck-1 Luck Artifacts`(에셋 GUID 유지, 선택 보상 풀에 한 번만 추가, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Item > Verify Luck-1 Luck Artifacts`. 배치:
  `TrickalFanGame.Editor.Luck1LuckArtifactVerification.SetupAndVerifyBatch`(Setup 2회 후 검사). 회귀 묶음:
  `VerifyWithRegressionsBatch`(Luck-0·Pool-0·Reward-3·Magic-1·Stack-0·원화·개발 패널·Verify-0 계약). 2026-12-03 둘 다 종료 코드 0.
- Play 확인: `F1 > — Artifact — > Drop 빛바랜 꽃`(목록에 `[LOCKED]` 표시)을 주워 `— Player —`의 `LUCK -1`과 ESC `상세 스탯`의
  공격력·공격속도·이동속도·행운 `-1`을 본다. `Drop 우이의 네잎클로버`를 주우면 행운이 `0`으로 돌아와야 하고, 꽃을 더 주우면
  `-1`, `-2`로 내려가야 한다. 보물방·상점에서 두 아티팩트가 나오지 않아야 한다.

### 행복해져라~ (Luck-2, 2026-12-03)

- 34번 L15~L17: `single-spell-be-happy`(행복해져라~, 전설 1회용 스펠). 사용 시점 행운이 0 이상이면 +1, 음수면 부호 반전
  (−3 → +3). 같은 방에서 다시 쓰면 그때 행운에 다시 적용해 누적하고, 다른 방에 들어가면 해제된다. 효과 98
  `CurrentRoomLuckBoost`를 `PlayerSingleUseEffects`가 `PlayerLuck` 일시 행운 출처 `single-spell-be-happy`(`LeaveRoom`)로
  더한다. 사용 조건이 없어 클리어한 방·상점·보물방에서도 소비된다.
- 획득 경로: 상자 표 스펠 목록(상자·상점 스펠 칸)과 희귀 스펠을 떨어뜨리는 장애물 변형. 선택 보상 풀에는 없다.
- 원화: `Resources/UserArtwork/single-spell-be-happy.png`(사용자 제공).
- Setup: `Trickal Fan Game > Item > Setup Luck-2 Happy Spell`(에셋 GUID 유지, 상자 스펠 목록·장애물 변형 갱신, 원화 가져오기
  설정, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Item > Verify Luck-2 Happy Spell`. 배치:
  `TrickalFanGame.Editor.Luck2HappySpellVerification.SetupAndVerifyBatch`(Setup 2회 후 검사, 2026-12-03 종료 코드 0). 회귀 묶음:
  `VerifyWithRegressionsBatch`(Luck-0·Chest-1·Shop-2·Rarity-0·Spell-6·Reroll-0·개발 패널·원화·Verify-0 계약). 2026-12-03 둘 다
  종료 코드 0.
- Play 확인: `F1 > — Spell slot — > Drop 행복해져라~`를 주워 사용하면 `— Player —`의 `LUCK +1`과
  `single-spell-be-happy +1 until room left`가 보이고, 다시 쓰면 `+2`, 다른 방에 들어가면 `0`이다. `— Artifact — > Drop 빛바랜
  꽃`을 세 번 주워 `LUCK -3`에서 쓰면 `+3`이 돼야 한다.

### 엘레나의 강화드론 (Drone-0, 2026-12-08)

- 35번 §2.2: `artifact-elena-enhanced-drone`(전설, 스택 제한 없음, 보물방 풀). 효과 110 `EnhancedDrone`(`magnitude` 0.2 =
  공격력 대비 피해, `intervalSeconds` 2 = 공격속도 1 기준 간격(공격속도로 나눈다), `integerAmount` 3 = 최대 드론 수, `secondaryMagnitude` 0.03 = 드론이 다 찬 뒤 스택당
  추가 피해)과 엘레나 전용 111 `EnhancedDroneStrength`(0.3, 1.5초). `PlayerEnhancedDrone`이 드론을 플레이어 주위에 돌리고,
  각 드론이 사거리 안의 가장 가까운 적에게 기본 탄 Prefab 1발을 쏜다(피해 출처 `PlayerDrone`).
- 원화: `Resources/UserArtwork/artifact-elena-enhanced-drone.png`(사용자 제공 `Art/Items/elena-enhanced-drone.png` 복사, PPU
  2000). 같은 스프라이트를 필드의 드론으로도 그린다.
- Setup: `Trickal Fan Game > Item > Setup Drone-0 Enhanced Drone`(에셋 GUID 유지, 선택 보상 풀에 한 번만 추가, 원화 가져오기
  설정, 글리프 보강).
- 단독 검사: `Trickal Fan Game > Item > Verify Drone-0 Enhanced Drone`. 배치:
  `TrickalFanGame.Editor.Drone0EnhancedDroneVerification.SetupAndVerifyBatch`(Setup 2회 후 검사, `-nographics` 가능). 회귀 묶음:
  `VerifyWithRegressionsBatch`(Pool-0·Stack-0·Exclusive-0·Artifact-2·Passive-3·Passive-4·Range-0·Reward-2·원화·개발 패널·Verify-0
  계약, `-nographics` 없이). 2026-12-08 둘 다 종료 코드 0.
- Play 확인: `F1 > — Artifact — > Drop 엘레나의 강화드론`을 주우면 드론 1대가 캐릭터 주위를 돌고, 적에게 다가가면 약 2초마다
  빨간 레이저 탄을 쏘고, 맞으면 레이저 원형 폭발이 퍼진다. 패널의 `Drone x1: 1 drone(s) dmg 20% every 2s` 줄을 본다(공격속도가 오르면 `every`가 짧아진다). 세 번 주우면 3대, 네 번째부터 `dmg`가 3%p씩
  오른다. `Drone: force Elena exclusive` 토글을 켜면 `every 1.5s`·`dmg 30%`(+성장)와 `[Elena]`가 보인다. 날씨는 맑음 카드·폭발
  머핀을 함께 들면 `drone lightning`·`drone muffin` 줄이 플레이어 카운터와 따로 오른다. 다중 투사체·샤샤의 항아리를 들어도
  드론은 1발만 쏜다.

### 엘프식 산탄총·시스트의 권총 (Shotgun-0·Pistol-0, 2026-12-08)

- 35번 §2.3·§2.4. `artifact-elf-shotgun`(희귀, 2발·탄당 80%·스택별 공속/탄속 대가·치명타 확률)과 `artifact-sist-pistol`(희귀,
  관통 1·탄속·치명타 피해). 둘 다 스택 제한 없음, 보물방 풀(Build)과 선택 보상 풀. 효과 120 `AttackSpeedFactor`·121
  `BasicShotDamageFactor`는 산탄총만 쓴다.
- 원화: `Resources/UserArtwork/artifact-elf-shotgun.png`·`artifact-sist-pistol.png`(사용자 제공 `Art/Items/elf-shotgun.png`·
  `sist-pistol.png` 복사, PPU 2000, `ArtifactSetupUtility.ConfigureItemArtwork`). 원화가 없으면 Setup이 실패한다.
- Setup: `Trickal Fan Game > Items > Setup Shotgun-0 Elf Shotgun`, `Setup Pistol-0 Sist Pistol`(에셋 GUID 유지, 선택 보상 풀에
  한 번만 추가, 원화 가져오기 설정, 글리프 보강, Game Scene 저장).
- 단독 검사: `Trickal Fan Game > Items > Verify Shotgun-0 Elf Shotgun`, `Verify Pistol-0 Sist Pistol`. 배치:
  `TrickalFanGame.Editor.Shotgun0ElfShotgunVerification.SetupAndVerifyBatch`, `Pistol0SistPistolVerification.SetupAndVerifyBatch`
  (Setup 2회 후 검사). 회귀 묶음: 각 `VerifyWithRegressionsBatch`(산탄총은 꿀단지·드론 포함, 권총은 원화 포함,
  `-nographics` 없이). 2026-12-08 단독·회귀 모두 종료 코드 0.
- Play 확인: `F1 > — Artifact — > Drop 엘프식 산탄총`을 주우면 기본 공격이 2발 부채꼴로 나가고, 패널의
  `Shot x2 dmg 80%  ASPD … (x0.7)  speed x0.8` 줄을 본다. 두 번째에 `x0.85`, 세 번째에 `x1`·`speed x0.9`, `crit`가 스택마다
  4%p 오른다. 강화드론과 함께 들면 `Drone` 줄의 `every`가 산탄총을 주워도 그대로다. `Drop 시스트의 권총`을 주우면 탄이 적
  1명을 뚫고 지나가며 `pierce 1`, 여러 번 주워도 `pierce 1`이고 `speed`·`crit` 피해 배율만 오른다.

### NPC·아이템 UI 외형 보정

- Edit Mode에서 `Trickal Fan Game > Menu > Setup NPC and Item UI Polish`: 기존 Game Scene과 상점 Prefab에 NPC 이름 숨김, 폭을 제한하고 대사 줄 수에 따라 세로로 늘어나는 기본 말풍선, 메뉴 원화 기반 재시작·나가기 확인창, 아이템 설명·획득 알림의 둥근 모서리를 적용한다. 기존 HUD를 재생성하지 않는다.
- 단독 검사: `Trickal Fan Game > Menu > Verify NPC and Item UI Polish` (`TrickalFanGame.Editor.InGameUiPolishVerification.Verify`).
- 배치 구성·검사: `TrickalFanGame.Editor.InGameUiPolishVerification.SetupAndVerifyBatch`. 렌더 참고 이미지: `CaptureBatch` (그래픽 필요), `output/menu-review/ingame-restart-confirmation-*.png`, `ingame-rounded-item-description-*.png`.
- Play 수동 확인: Game Scene에서 상점 NPC에 접근해 이름 없이 말풍선과 `[E]상점열기`가 보이는지 확인한다. `ESC > 처음부터 다시하기`에서 게임 가장자리까지 어두워지고 `계속 플레이`·`ESC`로 확인창만 닫히는지 확인한다. 창 비율을 가로·세로로 바꿔도 전체 화면 암전이 유지되어야 한다. `F1 > — Artifact — > Drop`으로 고급 아티팩트를 생성해 접근하면 `고급`만 표시되고, 획득 알림과 접근 설명창의 모서리가 둥글어야 한다. 실제 Play 미술·입력 확인은 자동 검사와 별도로 기록한다.

- 기본 말풍선 후속 확인: 위 Setup을 실행한 다음 Verify를 실행한다. 짧은 대사·긴 대사·여러 줄 대사에서 최대 폭 유지, 내용에 따른 높이 확장과 텍스트 잘림 여부를 검사한다. NPC 접근 시 작은 기본 말풍선과 `[E]상점열기`가 보이고 `E` 입력으로 상점이 열리는지 Play에서 확인한다. 배치 참고 렌더는 그래픽을 켠 `InGameUiPolishVerification.CaptureNpcBatch`로 `output/menu-review/npc-simple-bubble-{short,long}.png`에 저장한다. 이번 후속 수정은 열린 Editor의 프로젝트 잠금으로 자동 검증·렌더 미실행이다.

- 기본 인사 `뭐 하나 사시려구요?`는 한 줄에 들어가도록 최대 텍스트 폭을 2.0 월드 단위로 조정했다. 더 긴 대사는 계속 줄바꿈과 높이 확장을 사용한다.


### 인게임 진입·종료 로딩 화면 (Loading-0, 2026-11-21)

- 사용자 승인 배치는 `Assets/Resources/RunLoadingScreen/Layout.json`이다. 초상 121%, 내부 이동 X -14 / Y 60, 말풍선 `간식 더 없어? / 더 꺼내 봐!`, 수식어 `요정여왕`, 이름 `에르핀`을 사용한다. `Style.asset`은 기존 에르핀 원화와 `Week13FrontendSetup.FontPath`의 ONE Mobile POP TMP 글꼴을 참조한다. 별도 Scene Setup 없이 적용된다.
- `RunSceneLoader`가 게임 시작(캐릭터 선택 확정), ESC 메뉴의 인게임 재시작·홈 복귀, 게임 종료 후 결과창 진입을 `LoadSceneAsync`로 처리한다. 결과창은 Frontend Scene에 있으므로 결과창 → 홈/캐릭터 선택은 기존 패널 전환을 유지하며, 선택 확정 후 인게임에 다시 들어갈 때 로딩을 표시한다. 방·층 이동의 `RoomTransitionWipe`와는 별개다.
- 화면은 씬 사이에 유지된다. 클릭·키보드/패드 Submit은 EventSystem을 잠시 비활성화해 막고, 결과 연출도 로딩이 닫힐 때까지 기다린다. 새 씬의 Start 실행 후 100%를 0.15초 표시하고 게임/홈은 시간 1, 결과는 시간 0으로 복원한다. 씬 활성화 전 최소 표시 시간은 0.6초다. 네트워크 프로필 조회·결과 저장은 로딩 완료를 막지 않는다.
- Edit Mode 단독 검증: `Trickal Fan Game > Loading Screen > Verify` (`TrickalFanGame.Editor.RunLoadingScreenVerification.Verify`). 승인 배치·글꼴·초상 참조·원형 마스크·중복 생성 방지·진행률·오류 로그를 검사한다. Scene을 열거나 저장하지 않는다.
- 전환 전용 Play 배치: `TrickalFanGame.Editor.RunLoadingScreenPlayVerification.RunBatch`. `-batchmode -nographics`와 `-executeMethod`로 실행하며 **`-quit`는 사용하지 않는다**. 테스트가 Play를 켜고 종료 코드를 반환한다. 시작→재시작→홈 복귀→재진입→결과 복귀, 중복 전환 차단, 100% 표시·입력/시간 복원·결과 제출 한 번·결과 연출 대기를 검사한다. 테스트용 프로필/성장 캐시 키는 종료 시 복원한다.
- 실행 근거: 초기 Edit 배치에서 UI CanvasRenderer 누락 로그를 발견해 커스텀 Graphic의 RequireComponent로 수정했다. 수정본의 런타임·Editor Roslyn 컴파일과 승인 JSON/UTF-8/meta 검사 통과(`output/run-loading-compile/`). 다른 Unity 빌드 종료 후 `RunLoadingScreenPlayVerification.RunBatch`가 호출한 Edit Verify와 전환 Play 검증 모두 통과했다(`output/run-loading-screen-play-final.log`, 종료 0). 시작·재시작·홈 복귀·재진입·결과 복귀, 100% 표시, 입력/시간 복원, 단일 결과 제출과 결과 연출 대기를 확인했다. 실제 화면의 미술 검수는 별도다. 말풍선의 `꺼` 글자는 같은 기존 TMP 글꼴의 동적 아틀라스에 추가됐으며 GUID는 유지한다.
- 수동 Play 확인(1920×1080, 1280×720): Frontend Scene의 게임 시작 → 에르핀 선택·확정 / 인게임 ESC → 다시 시작·확인 / ESC → 홈으로·확인 / 사망 뒤 GAME OVER 확인 또는 최종 보스 클리어 → 결과. 모든 씬 전환에서 연두 체크·원형 초상·말풍선·이름표·하단 바가 보이고 새 화면에 입력이 새지 않아야 한다. 로딩 뒤 이동·ESC가 정상 동작하고 결과 경험치 연출의 첫 장면이 가려지지 않아야 한다. 결과에서 다시 하기는 캐릭터 선택으로, 홈은 홈 패널로 이동한다.

### 크레용사용 검흔 미리보기 (2026-11-23)

- Edit Mode 메뉴: `Trickal Fan Game > Effects > Preview Crayon Hero Rift` → `Open / reset Scene preview`.
- 별도 임시 Scene에서 작은 반투명 빨간 예고, 가는 검은 절단흔, 시안의 은백색 검광 원화, 바늘형 섬광, 직선 빛 파편을 표시한다(v3). 중앙이 벌어지는 연출과 소용돌이는 제거했다. `Loop playback`, `Playback speed`, 시간 슬라이더 및 `Warning`/`Cut`/`Peak`/`Fade`로 재생·정지·되감기가 가능하다. 공격 그림의 길이·폭·방향과 별도로 예고 크기를 조절하고, 5개 레이어·게임 바닥·캐릭터 원화를 비교한다. 값은 임시이며 에셋에 저장하지 않는다.
- 예고 0.35초 + 도약 0.17초 + 도착 후 0.1초 뒤 검흔이 발생한다. 캐릭터는 크기 참고용 정지 원화이며 도약 동작을 시뮬레이션하지 않는다. 실제 보스 공격·피해·판정·방 경계와는 아직 연결하지 않은 미술 검수용 시안이다.
- 배치: `TrickalFanGame.Editor.CrayonRiftPreview.VerifyAndExportBatch`는 셰이더 오류·시간 전환·되감기·작은 예고·레이어 독립 표시를 검사하고 `output/crayon-slash-v3/frame-000.png`부터 85장을 50fps로 출력한다. `-riftOutput <절대 경로>`로 출력 폴더를 바꿀 수 있다. 렌더링하므로 `-nographics`를 사용하지 않는다. 원화는 `Assets/Editor/CrayonSlashConcept-v1.png`에서 검수 도구가 주입한다.

### 크레용사용 회오리 미리보기 (2026-12-05)

- Edit Mode 메뉴: `Trickal Fan Game > Effects > Preview Crayon Whirlwind` → `Open / reset Scene preview`.
- 별도 임시 Scene에서 도약-회오리의 세 회오리(왼쪽부터 발사형 A, 장판형 B, 회전형 C)를 게임과 같은 `CrayonWhirlwindEffect`로
  그린다. 바닥·공중 보스·플레이어 원화를 크기 참고로 함께 둔다. `Golden phase`, 바닥·몸통 층 표시, C 깜빡임, 투명도,
  나이 슬라이더와 `Forming`/`Formed`/`Blinked out`, 반복 재생·속도를 조절한다. 피해·빨아들임·에셋 저장은 없다.
- 배치: `TrickalFanGame.Editor.CrayonWhirlwindPreview.ExportFramesBatch`는 기본·황금 각각 0.1~2.4초 8장을
  `output/crayon-whirlwind-v1/`에 PNG로 렌더한다. `-whirlwindOutput <절대 경로>`로 폴더를 바꾼다. 렌더링하므로
  `-nographics`를 쓰지 않는다.

### Blender Python 외부 이펙트 제작 (2026-11-23)

- 저장소 루트에서 `python tools/blender/run.py` 실행. Blender 4.5.9 LTS가 별도 프로세스에서 기술 샘플을 생성한다. `output/blender-smoke/preview.png`, `connection-sample.blend`, `manifest.json`, `blender.log`를 확인한다.
- 다른 작업: `python tools/blender/run.py --script <제작 스크립트.py> --output <출력 폴더>`. 스크립트는 Blender 안에서 실행되며 `--output` 인자를 받는다.
- 로컬 포터블 위치는 `tmp/blender/blender-4.5.9-windows-x64/blender.exe`. 다른 설치본은 `--blender <실행 파일>` 또는 `BLENDER_EXE`로 지정한다. `tmp/` 삭제 시 재설치가 필요하다.
- 편집은 Blender에서 `.blend` 파일을 열어 한다. 현재 연결은 Python 배치 방식이며 열린 UI의 실시간 제어 또는 MCP 등록은 하지 않았다. 유료 애드온이나 별도 AI API 호출은 필요하지 않다.
- 기본 명령의 실제 렌더·파일 생성·PNG 알파 확인을 통과했다. 게임 에셋 자동 임포트와 Unity 변경은 없다. 세부 설치·체크섬·작업 규칙은 `tools/blender/README.md`.

### Unity MCP 연결 (2026-12-05)

- 패키지: `com.coplaydev.unity-mcp`(`v10.3.0`, git 의존성). 서버는 uv가 `mcpforunityserver`를 받아 실행한다. uv는 `winget install astral-sh.uv`로 설치한다.
- Claude Code 등록(PC마다 한 번): `claude mcp add --transport http unityMCP http://localhost:8080/mcp`. 로컬 범위라 저장소에는 저장되지 않는다.
- 사용: Unity Hub에서 프로젝트를 연 뒤 `Window > MCP for Unity`에서 HTTP 서버를 시작한다. Claude Code에서 `/mcp`로 `unityMCP` 연결을 확인한다. Unity가 uv를 못 찾으면 uv 설치 후 Hub·Unity를 다시 시작한다.
- 주요 도구: `manage_editor`(play·stop·pause), `manage_camera` `screenshot`(`include_image=true`면 이미지를 바로 돌려줌), `read_console`, `manage_components`, `execute_menu_item`.
- Unity 배치 실행과 같은 프로젝트를 동시에 쓸 수 없다. 배치 검증 전에는 Editor를 닫거나 MCP로 Editor 안에서 실행한다.

### Effekseer 이펙트 에디터 (2026-12-05)

- 실행: `tmp/effekseer/Effekseer1.80.8/Effekseer1.80.8Win/Tool/Effekseer.exe`. 샘플은 같은 폴더의 `Sample/`. `tmp/` 삭제 시 <https://github.com/effekseer/Effekseer/releases/download/1808/Effekseer1.80.8Win.zip>을 다시 받는다.
- Unity 런타임 플러그인(`https://github.com/effekseer/EffekseerForUnity_Release.git?path=Assets/Effekseer`)은 URP 2D Renderer 호환 확인 전이라 미설치.
