# SheetLoader

Google 스프레드시트를 읽어 공통 데이터와 언어별 번역 CSV를 생성하는 .NET 콘솔 도구입니다. ProjectH TBL의 `LocalizeString` 및 언어별 키 사전 방식을 사용합니다.

## 준비

### 1. 공유 설정 폴더 (`env/`)

설정은 이 저장소가 아니라 상위 저장소(`word/`)의 `env/` 폴더에 둡니다. 다른 프로젝트에서도 같은 파일을 쓸 수 있습니다.

```
word/
├── env/
│   ├── sheet.json         # 스프레드시트 ID 목록, 출력 폴더
│   ├── credentials.json   # Google OAuth 클라이언트 (gitignore)
│   └── token.json/        # OAuth 토큰 캐시, 첫 실행 때 생성 (gitignore)
└── SheetLoader/
```

`env/` 위치는 `SHEET_CONFIG_DIR` 환경변수로 지정하거나, 없으면 현재 디렉터리에서 위로 올라가며 `env/sheet.json`이 있는 가장 가까운 폴더를 사용합니다.

### 2. `sheet.json`

```json
{
  "spreadsheetIds": [
    "데이터_스프레드시트ID"
  ],
  "localizationSpreadsheetIds": [
    "번역_스프레드시트ID"
  ],
  "output": "../Output"
}
```

| 키 | 설명 |
|----|------|
| `spreadsheetIds` | 읽을 스프레드시트 ID 배열 (필수). 예전 형식의 `"spreadsheetId": "..."` 문자열 하나도 인식합니다. |
| `localizationSpreadsheetIds` | 언어별 키 사전이 있는 스프레드시트 ID 배열 (선택). 각 탭 이름이 언어 코드(`ko`, `en`, `jp` 등)가 됩니다. |
| `output` | 출력 폴더 (선택). `env/` 폴더 기준 상대 경로입니다. |

스프레드시트 ID는 URL의 `/d/` 뒤 값입니다. `https://docs.google.com/spreadsheets/d/<ID>/edit`

### 3. `credentials.json`

Google Cloud Console에서 Sheets API를 켜고 OAuth 클라이언트(데스크톱 앱)를 만든 뒤 내려받은 JSON을 `env/credentials.json`으로 저장합니다. 읽기 전용 권한만 요청합니다.

## 실행

저장소 루트의 스크립트로 실행합니다. (.NET 9 SDK 필요)

```bash
./run.sh                            # 기본 출력 폴더 사용
./run.sh --output ./Tables          # 출력 폴더 지정 (-o 도 가능)
```

`run.sh`는 `SheetLoader/` 프로젝트 폴더에서 `dotnet run`을 실행하는 래퍼입니다.

첫 실행 때 브라우저가 열려 Google 계정 로그인과 동의를 요청하고, 토큰은 `env/token.json/`에 저장됩니다. 이후에는 바로 실행됩니다.

### 출력 폴더 우선순위

1. `--output` / `-o` 인자 (현재 디렉터리 기준)
2. `sheet.json`의 `output` (`env/` 기준)
3. 기본값 `../Output` (현재 디렉터리 기준, 저장소 루트의 `Output/`)

폴더가 없으면 만들어 줍니다.

## 시트 작성 규칙

- **첫 행은 헤더**입니다. 비어 있거나 `#`으로 시작하는 헤더의 열은 제외됩니다.
- **둘째 행은 타입**입니다. `int`, `long`, `float`, `double`, `bool`, `string`, `LocalizeString` 및 `array<타입>`을 인식하며 CSV에는 출력하지 않습니다. 타입 행이 없는 기존 시트도 읽습니다. 타입명은 대소문자를 구분하지 않습니다.
- `LocalizeString` 열의 값은 번역 키입니다. `array<LocalizeString>`은 셀 안의 쉼표로 구분된 키 목록을 각각 번역합니다. 배열을 여러 열에 나눠 작성한 경우에도 각 열의 타입을 지정합니다.
- **셋째 행은 선택적인 설명 행**입니다. 설명은 A열을 `#`으로 시작해 주석 처리합니다.
- **A열이 비었거나 `#`으로 시작하는 행은 건너뜁니다.** `#`을 A열에 써서 행을 주석 처리할 수 있습니다. A열만 검사하므로, A열이 비면 다른 열에 값이 있어도 그 행은 빠집니다.
- 탭 이름이 `#`으로 시작하면 전체 탭을 건너뜁니다.
- 빈 셀은 빈 값으로 저장되고, 모든 값은 문자열 그대로(형 변환 없음) 저장됩니다.
- 데이터 행이 없는 탭은 파일을 만들지 않습니다.

### 번역 시트

`localizationSpreadsheetIds`에 지정한 스프레드시트의 각 언어 탭은 다음처럼 작성합니다. ProjectH의 `LocalizeKey`, `LocalizeValue` 헤더도 지원합니다.

| key | value |
|-----|-------|
| string | string |
| # | 설명 |
| question1 | 문제 내용 |
| answer1-1 | 정답 |
| hint1 | 힌트 |

번역 키가 없거나 번역 값이 비어 있으면 ProjectH처럼 원래 키를 유지합니다. 다른 언어의 번역을 대신 사용하지 않습니다. 데이터가 없는 언어 탭도 헤더가 있으면 지원 언어로 포함됩니다.

## 출력

`base` 탭의 `id,group,question,answer,hint` 중 뒤 세 열이 번역 타입이면:

```text
<출력폴더>/
├── base.csv          # id,group
├── ko/base.csv       # id,question,answer,hint (한국어)
├── en/base.csv       # id,question,answer,hint (영어)
├── jp/base.csv       # id,question,answer,hint (일본어)
├── _support_.txt     # ["ko","en","jp"]
└── _version_.txt     # 이번 실행에서 생성한 시트와 CSV의 메타데이터
```

- 공통 CSV는 번역 열을 제외하고, 언어별 CSV는 첫 유효 열(행 키)과 번역 열만 포함합니다. 행 키는 번역 타입을 사용할 수 없고, 번역 테이블 내에서 비어 있거나 중복되면 오류가 납니다.
- 번역 열이 없는 탭은 기존처럼 공통 CSV 하나만 생성합니다.
- 번역 사전 탭 자체는 CSV로 내보내지 않습니다.
- UTF-8(BOM 없음), 줄바꿈은 `\n`이고, 쉼표·따옴표·줄바꿈이 있는 값은 따옴표로 감쌉니다.
- 데이터 탭 이름, 언어 탭 이름, 언어별 번역 키, 실제 출력 경로가 겹치면 오류가 납니다. 데이터와 번역 스프레드시트에 같은 ID를 지정할 수 없습니다.
- 번역 열은 있지만 번역 스프레드시트/언어 탭이 없으면 오류가 납니다.
- 기존 출력 파일을 자동 삭제하지 않습니다. 예전 형식에서 전환할 때 남아 있는 최상위 `ko.csv`, `en.csv`, `jp.csv`는 제거합니다.

예시 (`ko/base.csv`, 답변 목록은 CSV 한 필드):

```csv
id,question,answer,hint
1,문제 내용,"정답,오답1,오답2",힌트
```

FlatBuffers/C# 코드 생성, 암호화, 버전 배포는 포함하지 않으며 CSV 출력 형식을 유지합니다.

### `_version_.txt`

UTF-8 JSON으로 이번 실행에서 생성한 CSV를 찾고 내용이 바뀌었는지 확인할 수 있습니다.

| 키 | 내용 |
|---|---|
| `date` | UTC 생성 시각 (ISO 8601) |
| `hash` | `sheets`와 `langs` 메타데이터의 SHA-256. 시트 스키마나 CSV 내용이 바뀌면 달라집니다. 생성 시각과 탭 나열 순서는 해시에 영향을 주지 않습니다. |
| `sheets` | 원본 탭 이름별 전체 열 이름과 타입(`columns`), 헤더를 제외한 행 수(`rowCount`), 공통 CSV 정보(`file`) |
| `langs` | 언어 코드별, 원본 탭 이름별 번역 CSV 정보 |

각 CSV 정보에는 출력 폴더 기준 상대 경로(`path`, `/` 구분), UTF-8 바이트 크기(`size`), 파일의 SHA-256(`hash`)이 들어갑니다. 위 예시에서 `sheets.base.file.path`는 `base.csv`, `langs.ko.base.path`는 `ko/base.csv`입니다. `sheets.base.columns`에는 공통 열과 번역 열이 원본 순서대로 들어갑니다.

출력할 CSV가 없어도 매번 `_version_.txt`를 갱신합니다. 이전 실행에서 남은 CSV는 이번 실행의 목록에 포함되지 않습니다.

## 검증

외부 테스트 패키지 없이 파서와 다국어 출력을 검증합니다.

```bash
dotnet build SheetLoader/SheetLoader.csproj
dotnet run --project SheetLoader.Tests/SheetLoader.Tests.csproj
```
