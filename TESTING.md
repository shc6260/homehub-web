# HomeHubWeb 테스트

## 구성

`HomeHubWeb.Tests`는 .NET 10을 대상으로 하며 xUnit 2.9.3, xunit.runner.visualstudio 3.1.4, Microsoft.NET.Test.Sdk 17.14.1, bUnit 2.9.0을 사용한다.

| 프로젝트 / 클래스 | 검증하는 동작 |
| --- | --- |
| HomeHubWeb.Tests / CalendarCalculatorTests | 월 길이와 윤년, 표시 주 범위, 날짜 경계의 요일 열, 주·월을 넘는 일정 분할, 겹침과 행 재사용 |
| HomeHubWeb.Tests / CalendarViewModelTests | 초기 상태, 연도 경계 월 이동, 날짜 선택과 변경 알림, 명령 실행 가능 상태, 취소 및 이전 응답 무시 |
| HomeHubWeb.Tests / ViewModelComponentBaseTests | 외부 변경, 명령 실행과 차단, 예외 복구, 구독 해제 |
| HomeHubWeb.Tests / MonthCalendarTests | 실제 컴포넌트의 월 이동, 선택 상태, 목업 일정 배치, 경계 월에서 버튼 비활성화 |
| HomeHubWeb.Tests / CalendarApiServiceTests | 요청 경로와 표시 주 전체 범위, 같은 달 날짜 선택 시 재호출 방지, 빈 배열, 일정 필드 매핑 |
| HomeHubWeb.Tests / CalendarApiComponentTests | 로딩 표시, HTTP 오류 표시, 같은 범위 재시도, API 일정의 여러 주 배치 및 색상 |

xUnit 러너는 `Fact`를 한 번씩, `Theory`를 각 입력 데이터별로 실행한다. 케이스별로 새 테스트 인스턴스를 만든다. ViewModel과 캘린더 컴포넌트 테스트는 내부 생성자에 각자의 고정 날짜를 전달해 실행 순서나 시스템 시간과 무관하게 상태를 검증한다.

bUnit은 테스트용 DI 컨테이너와 Blazor 렌더러를 제공한다. 버튼에 Blazor 이벤트를 전달하고 생성된 DOM을 검사한다. 기반 클래스는 최소한의 ProbeComponent와 ProbeViewModel로 직접 구현한 책임을 검증한다. 실제 버튼 이벤트는 최종 화면을 기준으로 검증하며 렌더링 횟수나 내부 초기화 순서에 의존하지 않는다. 날짜 경계와 일정 배치의 상세 검증은 단위 테스트에 집중하고 컴포넌트 테스트에서는 화면 연결을 확인한다.

전체 33개 케이스는 변경 전 29개 검증과 이번에 추가한 4개 검증을 포함한다. HTTP 서비스와 API 컴포넌트 테스트에는 가짜 HttpMessageHandler를 사용한다. 응답 순서 테스트는 취소를 무시하는 서비스로 늦은 성공과 실패를 재현한다. Playwright E2E는 현재 범위에서 제외한다. 렌더링 억제 자체의 정량 검증, 초기화 훅 호출 순서, 개별 CanExecuteChanged 알림 순서는 별도 검증하지 않는다.

## 복원, 빌드 및 단위·컴포넌트 실행

저장소 루트에서 .NET 10 SDK를 사용한다.

```sh
dotnet restore HomeHubWeb.slnx
dotnet build HomeHubWeb.slnx --no-restore
dotnet test tests/HomeHubWeb.Tests --no-build
# 단위 및 컴포넌트 테스트를 각각 실행
dotnet test tests/HomeHubWeb.Tests --no-build --filter 'FullyQualifiedName!~.Components.'
dotnet test tests/HomeHubWeb.Tests --no-build --filter 'FullyQualifiedName~.Components.'
```

## Jenkins 설정

Linux 에이전트에 .NET 10 SDK를 준비하고 솔루션을 복원·빌드한 뒤 단위·컴포넌트 테스트를 실행한다. TRX를 보존하고 Jenkins에서 결과를 게시할 때는 TRX를 읽을 수 있는 리포터를 사용한다.

```sh
dotnet test tests/HomeHubWeb.Tests --no-build --logger trx --results-directory "$WORKSPACE/TestResults"
```

## 실제 캘린더 API 확인

조회 계약은 `GET /api/calendar-events?startDate=yyyy-MM-dd&endDate=yyyy-MM-dd`다. 캘린더의 첫 주 일요일부터 마지막 주 토요일까지 포함한다. 예를 들어 2026년 11월 화면의 범위는 11월 1일부터 12월 5일까지다. API는 범위와 겹치는 일정을 반환하며 종료일도 일정에 포함된다. `[]`는 정상적인 빈 결과다.

### 로컬 개발

HomeHub API 프로젝트에서 기존 User Secrets 또는 서버 측 환경 변수에 PostgreSQL 연결을 설정하고 실행한다.

```sh
dotnet run --project ../HomeHub/src/HomeHub.Api --launch-profile http
```

VS Code에서 `HomeHubWeb (Chrome, HTTP)`로 F5를 실행하거나, 터미널에서 `dotnet run --project HomeHubWeb --launch-profile http`를 실행한다. 로컬 API에 직접 연결하려면 개발 설정의 `CalendarApi:BaseAddress`를 `http://localhost:5158/api/`로 설정하고 `http://localhost:5113`에서 웹을 연다.

백엔드의 개발 환경 CORS 정책은 웹 출처 `http://localhost:5113`에서 오는 GET, POST, PUT, DELETE 요청과 `Content-Type` 헤더를 허용한다. 기존 API 프로세스가 실행 중이면 이 변경이 적용되도록 다시 빌드해 시작한다.

### 홈서버 일정의 로컬 미리보기

개발 설정에서 `CalendarApi:BaseAddress`는 기본값인 `/api/`를 사용한다. `scripts/homehub-lan-preview.local.json`에 홈서버 API의 주소와 포트를 넣는다. 이 파일은 Git에 포함되지 않는다.

```json
{
  "apiOrigin": "http://homehub.lan:5000"
}
```

웹을 5113에서 실행한 뒤 다른 터미널에서 `node scripts/homehub-lan-preview.mjs`를 실행하고 `http://localhost:5114/calendar`를 연다. 로컬 프록시는 화면을 5113에서 가져오고 일정 조회를 위 주소로 전달한다. 홈서버 데이터를 바꾸는 요청은 이 미리보기에서 차단한다.

### 홈서버와 환경별 주소

운영에서는 기존 HTTPS Caddy 사이트의 API 업스트림으로 브라우저의 `/api/calendar-events` 요청을 전달한다. 해당 경로를 SPA의 `index.html` 폴백보다 먼저 처리한다. 운영 기본 주소 `/api/`를 사용하고 서비스 요청 경로에는 `api/` 또는 선행 `/`를 넣지 않으면 브라우저에서 페이지와 API의 스킴, 호스트, 포트가 일치한다. Caddy와 업스트림 사이의 연결은 기존 배포 구성을 따른다.

배포 환경에 따라 주소를 바꿔야 하면 Blazor가 선택한 환경의 공개 `wwwroot/appsettings.{Environment}.json`에서 `CalendarApi:BaseAddress`를 덮어쓴다. 설정에는 브라우저에서 접근할 공개 API 주소만 넣는다. PostgreSQL 연결 문자열과 자격 증명은 API 서버에서 관리한다.

운영에서 브라우저가 다른 출처로 직접 요청해야 한다면 API에 해당 프런트엔드 출처를 허용하는 운영 정책이 필요하다. HTTPS 웹 페이지는 HTTPS API 주소를 사용해야 한다. 같은 출처 프록시에서는 브라우저가 내부 업스트림에 직접 접속하지 않는다.

### 확인 절차

1. 로컬 API 주소의 아래 URL을 호출해 HTTP 200 및 JSON 배열을 확인한다. 기존 일정이 있는 달에 맞춰 시작일과 종료일을 변경한다.
   ```sh
   curl -fsS 'http://localhost:5158/api/calendar-events?startDate=2026-11-01&endDate=2026-12-05'
   ```
2. 캘린더에서 같은 달로 이동해 해당 일정이 표시되는지 확인한다. 개발자 도구의 Network에서 앞뒤 달 이동 시 표시 범위가 바뀌고 같은 달 내 날짜 선택 시 요청이 추가되지 않는지 확인한다.
3. 개발 API를 중지한 상태에서 다른 달로 이동해 오류와 다시 시도 버튼을 확인한다. API를 시작하고 다시 시도해 일정을 확인한다.

현재 백엔드는 누락된 시작일을 검사할 때 `DateOnly.MinValue`도 거부한다. 따라서 0001년 1월까지 이동하면 그 달의 실제 표시 범위 요청이 실패 상태로 표시된다. 해당 월을 실제 API에서 지원하려면 백엔드가 쿼리 누락과 명시적인 최솟값을 구분해야 한다.
