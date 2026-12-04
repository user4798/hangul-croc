# 한글 악어 (hangul-croc)

한국어 Windows 사용자를 위한 텍스트 확장 앱입니다. ("약어"를 재치 있게 바꾼 이름)
약어를 입력하면 미리 정해 둔 문장·날짜·기호로 바꿔 줍니다.
현재 사용 중인 Breevy 4를 대체하는 것이 목표입니다.

> 상태: **7단계 진행 중 — 단일 설치 파일·자동 업데이트·온보딩 시험 배포 (v0.8.0)** (앱 코드 `src/`, 시험판 `spike/`)
>
> 코드 이름·폴더는 `HangulExpander` / `hangul-expander`(앱 데이터 폴더)를 그대로 쓰고, 화면에 보이는 이름만 "한글 악어"다.

## 버전과 변경 기록

- 버전 숫자는 `src/HangulExpander.App/HangulExpander.App.csproj`의 `<Version>` 한 곳에서만 고친다. 화면(제목 줄·트레이·설정)은 그 값을 읽어 보여 준다.
- 규칙: 오류 수정은 뒷자리(0.5.0 → 0.5.1), 기능 추가는 가운데 자리(0.5 → 0.6). 6단계 실사용을 마치면 1.0.
- 버전을 올릴 때마다 아래에 한 줄씩 적는다.

| 버전 | 날짜 | 바뀐 것 |
|---|---|---|
| 0.8.0 | 2026-12-04 | 편집 화면 디자인 개편: 카드형 미리보기·배지·경고 띠, 어두운 바탕에 맞춘 파스텔 칩 색, 켜기/끄기 알약형 토글 스위치, 설정·복사·확인·지우기 아이콘 |
| 0.7.0 | 2026-12-02 | Velopack 단일 설치 파일(`Setup.exe`) 및 GitHub Releases 자동 업데이트, 최초 실행 환영 화면·예시 약어 4개·바로 체험 칸, 자동 실행 경로 보강(`Environment.ProcessPath`) |
| 0.6.0 | 2026-11-23 | 약어 목록 오른쪽 클릭 메뉴(편집·켜기/끄기·폴더 이동·복제·삭제), Windows 시작 메뉴 바로가기 설정, 실행 파일(`.exe`) 악어 아이콘 |
| 0.5.0 | 2026-11-23 | 첫 버전 표시. 그때까지의 MVP 전체: 한글 모드 약어 바꾸기(빠른 길·HWP 느린 길), 어두운 3열 편집 화면, 설정(클라우드 약어 파일·자동 실행), "한글 악어" 이름·악어 아이콘, 민감 정보 경고 |

## 왜 만드나

- Breevy 4는 더 이상 업데이트되지 않고, 시작할 때마다 후속작(aBreevy8) 홍보 창이 뜹니다.
- 한글 입력 모드에서 약어 인식이 불안정해 같은 약어를 여러 형태로 겹쳐 등록해 쓰고 있습니다.
  (예: `;sdate` / `sdate`, `;rpip` / `rrpip`)
- 한국어 사용 습관(두벌식 키 순서 약어, `yymmdd(요일)` 날짜, 마크다운 노트)에 맞춘 도구가 필요합니다.

## 목표

1. 한글 입력 모드에서도 약어가 영문 키 순서대로 정확히 인식된다.
2. 긴 한글·기호·이모지가 깨지지 않고 입력된다.
3. 기존 Breevy 약어(수천 개)를 손실 없이 가져온다.
4. 업데이트 강요·광고 없이 조용히 안정적으로 동작한다.

## 사용 범위와 제약

| 항목 | 내용 |
|---|---|
| 사용자 | 본인 1명 (배포 계획 없음) |
| 사용 PC | 집 PC + 회사 PC → 두 PC가 약어를 공유하는 방법 필요 |
| 회사 PC 제약 | 아직 모름. 설치 권한·보안 프로그램(백신, DRM) 차단 여부 확인 필요 |
| 민감 데이터 | Breevy `pws` 폴더에 비밀번호·계정 정보 있음 → 평문 저장 금지, 저장소에 절대 커밋 금지 |

## 진행 단계

| 단계 | 내용 | 상태 |
|---|---|---|
| 0 | 목표·제약 정리, git 저장소 준비 | 완료 |
| 1 | 약어 목록 + Breevy 설정 분석 (사용 통계, 매크로 종류, 필수 기능) → [docs/01-usage-analysis.md](docs/01-usage-analysis.md) | 완료 |
| 2 | 경쟁 앱 조사 (기간 제한, 한글 모드 직접 시험) → [docs/02-market-research.md](docs/02-market-research.md) | 완료 → **새로 만들기** 결정 |
| 3 | 한글 입력 처리 시험판 (C# .NET 10) → [docs/03-spike-plan.md](docs/03-spike-plan.md), [spike/](spike/) | 완료 (Notepad++·Chrome·Word·HWP 통과) |
| 4 | 최소 기능(MVP) 목록과 스펙 문서 작성 → [docs/04-mvp-spec.md](docs/04-mvp-spec.md) | 완료 (확정) |
| 5 | 기능 단위로 개발 → 매일 직접 사용 → 커밋 | 완료 (5-1~5-4: 핵심 로직, 키보드 엔진, 3열 편집 화면·오른쪽 클릭 메뉴, 설정·자동 실행) |
| 6 | Breevy 완전 교체 후 1~2주 사용하며 수정·버전 업 | 진행 중 |
| 7 | 설치 파일, 자동 업데이트, 최초 사용자 온보딩, 자동 시작 시험 | **진행 중** (v0.7.0 Velopack `Setup.exe` 첫 릴리스, v0.8.0 편집 화면 개편) |

## 폴더 구성과 명령

| 폴더 | 내용 |
|---|---|
| `src/HangulExpander.App` | 트레이 앱: 키보드 감시, 빠른 길·느린 길로 약어 바꾸기, 약어 파일 자동 다시 읽기, 편집 화면 (트레이 아이콘 더블클릭, 또는 `HangulExpander.exe --edit`) |
| `src/HangulExpander.Core` | 핵심 로직: 한글 키 변환·조합 계산, 약어 데이터(JSON), 매크로, Breevy 가져오기, 충돌 검사 |
| `tests/HangulExpander.Core.Tests` | 핵심 로직 자동 시험 (xUnit) |
| `tools/ImportCheck` | Breevy 약어를 가져와 보고서와 새 약어 파일을 `private/`에 만드는 도구 |
| `spike/` | 3단계 시험판 (참고용) |

```
dotnet test                                   # 자동 시험
dotnet build src/HangulExpander.App -c Release   # 앱 빌드 → src/HangulExpander.App/bin/Release/net10.0-windows/HangulExpander.exe
powershell -ExecutionPolicy Bypass -File tools/build-release.ps1   # Velopack 단일 설치 파일 + 자동 업데이트 패키지 → releases/
dotnet run --project tools/ImportCheck        # Breevy 가져오기 보고서 → private/import-report.md
dotnet run --project tools/ImportCheck -- --include ";약어1,;약어2"   # 비밀번호 의심 중 확인한 약어 포함
```

앱 데이터 위치: `%APPDATA%\hangul-expander\` (`abbreviations.json` 약어, `settings.json` 설정)

## 데이터 원칙

- 약어 원본(`*.bvy`), Breevy 설정(`prefs.lt`), 백업, 비밀번호는 git에 기록하지 않습니다 (`.gitignore` 참고).
- 분석용으로 내보낸 개인 데이터는 `private/` 폴더에만 둡니다 (이 폴더도 기록 제외).
