# HomeHubWeb 테스트

## 구성

`HomeHubWeb.Tests`는 .NET 10을 대상으로 하며 xUnit 2.9.3, xunit.runner.visualstudio 3.1.4, Microsoft.NET.Test.Sdk 17.14.1, bUnit 2.9.0을 사용한다.

| 프로젝트 / 클래스 | 검증하는 동작 |
| --- | --- |
| HomeHubWeb.Tests / CalendarCalculatorTests | 월 길이와 윤년, 표시 주 범위, 날짜 경계의 요일 열, 주·월을 넘는 일정 분할, 겹침과 행 재사용 |
| HomeHubWeb.Tests / CalendarViewModelTests | 초기 상태, 연도 경계 월 이동, 날짜 선택과 주차 갱신, 변경 알림 및 명령 실행 가능 상태 |
| HomeHubWeb.Tests / ViewModelComponentBaseTests | 외부 변경, 명령 실행과 차단, 예외 복구, 구독 해제 |
| HomeHubWeb.Tests / MonthCalendarTests | 실제 컴포넌트의 월 이동, 선택 상태, 목업 일정 배치, 경계 월에서 버튼 비활성화 |

xUnit 러너는 `Fact`를 한 번씩, `Theory`를 각 입력 데이터별로 실행한다. 케이스별로 새 테스트 인스턴스를 만든다. ViewModel과 캘린더 컴포넌트 테스트는 내부 생성자에 각자의 고정 날짜를 전달해 실행 순서나 시스템 시간과 무관하게 상태를 검증한다.

bUnit은 테스트용 DI 컨테이너와 Blazor 렌더러를 제공한다. 버튼에 Blazor 이벤트를 전달하고 생성된 DOM을 검사한다. 기반 클래스는 최소한의 ProbeComponent와 ProbeViewModel로 직접 구현한 책임을 검증한다. 실제 버튼 이벤트는 최종 화면을 기준으로 검증하며 렌더링 횟수나 내부 초기화 순서에 의존하지 않는다. 날짜 경계와 일정 배치의 상세 검증은 단위 테스트에 집중하고 컴포넌트 테스트에서는 화면 연결을 확인한다.

소스 기준 테스트 케이스는 Calculator 11개, ViewModel 8개, 기반 컴포넌트 5개, MonthCalendar 5개로 총 29개다. Playwright E2E는 현재 범위에서 제외한다. 렌더링 억제 자체의 정량 검증, 초기화 훅 호출 순서, 개별 CanExecuteChanged 알림 순서는 별도 검증하지 않는다.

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

## API 연동이 생길 때 추가할 테스트

서비스의 요청 URL과 날짜 범위, 응답 역직렬화 및 일정 필드 매핑을 테스트한다. 빈 응답, 오류, 취소, 새 월로 빠르게 이동할 때 이전 요청의 응답이 현재 화면을 덮지 않는지 검증한다. 컴포넌트에서는 API 일정 표시, 로딩, 빈 결과, 오류 표시와 재시도를 검증한다.
