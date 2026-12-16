# 원료 규제 적합성 관리 (RaCompliance)

ASP.NET Core Razor Pages(.NET 10) · EF Core · MS SQL

## 개발 PC에서 실행
`RaCompliance.Web\run.bat` → http://localhost:5005

실행해도 DB 구조는 바뀌지 않습니다. 반영되지 않은 변경이 있으면 경고만 표시합니다.

## DB 구조 변경 반영
```powershell
powershell -ExecutionPolicy Bypass -File RaCompliance.Web\scripts\dev.ps1 -Mode db
```
실행할 SQL을 `logs\migration.sql`로 만들어 보여주고, `YES`를 입력한 경우에만 반영합니다.

## DB 연결 문자열
비밀번호가 들어 있으므로 소스나 Git에 저장하지 않습니다. 설정이 없으면 프로그램이 시작되지 않습니다.

- 개발 PC: user-secrets의 `ConnectionStrings:Default`
- 운영 서버: 환경 변수 `ConnectionStrings__Default`