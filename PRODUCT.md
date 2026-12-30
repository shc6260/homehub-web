# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

HomeHub의 주 사용자는 집안 일정과 근무 일정을 함께 확인하고 관리하는 가족 구성원이다. 날짜를 잡기 전에 한 달의 일정을 훑고, 새 일정이나 바뀐 근무를 달력에 반영한다.

## Product Purpose

집안 일정과 근무 일정을 한국어 월간 캘린더 한 곳에서 관리한다. 가족 구성원이 두 종류의 일정을 같은 날짜 기준으로 확인하고, 새 근무표를 받으면 반영할 내용을 직접 확인할 수 있어야 한다.

## Positioning

가족 일정 관리에 근무표 이미지 등록을 결합한다. 이미지에서 가져온 근무 상태를 날짜별로 검토하고 수정한 뒤, 기존 일정에 생길 변경을 미리 보고 적용할 수 있다.

## Operating Context

- 자체 홈서버에서 운영한다.
- 가족은 브라우저에서 월을 이동하거나 오늘로 돌아가 일정을 확인한다. 근무표 이미지가 생기면 같은 캘린더에서 등록 절차를 시작한다.
- 일정 조회 및 변경과 근무표 가져오기는 HomeHub API를 사용한다. 운영 구성은 같은 출처의 `/api/` 경로를 사용한다.

## Capabilities and Constraints

- 월간 캘린더에서 일정을 조회하고 추가, 수정, 삭제하며 일정 유형을 관리한다.
- 근무표 이미지는 PNG, JPEG, 정지 WebP를 지원하며 최대 크기는 10 MiB다.
- 가져오기에서는 날짜별 근무 상태를 검토하고 수정하거나 제외할 수 있다. 신규 등록, 변경, 삭제와 충돌을 미리 확인하고 적용을 확정하는 흐름을 유지한다.
- 가족 구성원별 계정과 편집 권한 정책은 아직 확인되지 않았다.

## Brand Commitments

- 제품 이름은 HomeHub다. 현재 사용자 화면 제목은 `우리 집 캘린더`이며 인터페이스는 한국어다.

## Evidence on Hand

- `HomeHubWeb/Pages/MonthCalendar.razor`에 월간 캘린더와 일정 관리 진입점이 있다.
- `HomeHubWeb/Features/Calendar/Components/CalendarScheduleImport.razor`에 이미지 등록, 날짜별 검토, 변경 미리보기 및 적용 확인이 있다.
- `TESTING.md`에 로컬 API 연결과 홈서버 운영 구성이 기록되어 있다.
- `tests/HomeHubWeb.Tests/Components/CalendarScheduleImportTests.cs`에 근무표 가져오기 흐름의 컴포넌트 테스트가 있다.

## Product Principles

1. 집안 일정과 근무 일정을 한 달력에서 함께 확인할 수 있게 한다.
2. 이미지에서 가져온 근무 일정에는 검토와 적용 확인 절차를 둔다.
3. 가족이 자체 홈서버에서 계속 운영할 수 있게 한다.
