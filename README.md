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
./run.sh --strict --output ./Tables # 열 구조와 셀 타입 검사 후 출력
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
- 빈 셀은 빈 값으로 저장됩니다. Google Sheets에서 읽은 표시값을 문자열 그대로 저장합니다.
- 데이터 행이 없는 탭은 파일을 만들지 않습니다.

### 열 및 타입 검사 (`--strict`)

- 데이터 탭에서 이름이 있는 각 열에는 2행에 지원 타입을 지정합니다. 번역 탭의 타입 행은 선택 사항입니다.
- 중복 헤더, 헤더가 빈 열 또는 헤더 범위 오른쪽에 입력한 값은 오류입니다. `#` 주석 행과 열은 건너뜁니다. A열이 빈 행은 내보내지 않으며, 헤더가 없는 칸에 입력한 값은 검사합니다.
- 비어 있지 않은 값은 선언한 타입을 따라야 합니다. `int`와 `long`은 각각 32비트와 64비트 부호 있는 정수, `float`와 `double`은 유한한 숫자, `bool`은 대소문자를 구분하지 않는 `TRUE` 또는 `FALSE`를 받습니다. 숫자는 천 단위 구분자 없이 입력하며 소수점은 `.`을 사용합니다. 배열은 쉼표로 나눈 요소를 검사합니다.
- `string`과 `LocalizeString`은 숫자처럼 보이는 표시값도 텍스트로 받습니다. 선택 셀을 비워 둘 수 있으며 CSV에는 표시값을 그대로 저장합니다.
- 오류에는 `products!J14` 형식의 시트 이름과 셀 위치가 표시됩니다. 모든 탭이 검사를 통과한 뒤 파일을 씁니다.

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
└── support.txt       # ["ko","en","jp"]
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

이 출력은 평문 CSV이므로 Git에서 줄 단위로 변경 사항을 확인할 수 있습니다. 예를 들어 저장소 루트에서 `./run.sh --output ../Output`으로 생성하고 `Output/`에 있는 CSV를 추적할 수 있습니다.

## SheetEncryptor

`SheetEncryptor`는 로컬 CSV를 암호화해 배포용 패키지를 만드는 별도 .NET 콘솔입니다. 첫 번째 인자는 CSV 출력 폴더이고, 두 번째 인자는 생성할 패키지 폴더입니다. 패키지 경로는 입력 폴더 밖의 새 디렉터리여야 합니다.

```bash
SHEET_CSV_AES_KEY="$table_key" SHEET_CSV_AES_IV="$table_iv" \
  dotnet run --project SheetEncryptor/SheetEncryptor.csproj -- ./Output ./.sheet-encryptor-output/release
```

키와 IV에는 각각 16바이트를 나타내는 32자리 16진수 문자열을 지정합니다. 원본 CSV의 바이트를 ProjectH와 같은 순서인 `Base64 → gzip → Base64 → AES-128-CBC(PKCS#7) → Base64`로 변환합니다. 루트와 언어별 하위 폴더 구조가 유지됩니다.

```text
.sheet-encryptor-output/release/
├── base.dat
├── ko/base.dat
├── en/base.dat
├── jp/base.dat
├── support.txt
└── version.txt
```

입력 폴더에 `support.txt`가 있으면 패키지에 같은 이름으로 복사합니다.

`version.txt`는 평문 JSON입니다. `sheets`는 공통 테이블별 파일 정보, `langs`는 언어별 테이블별 파일 정보, `support`는 복사한 언어 목록 파일 정보입니다. 각 항목에는 패키지 기준 상대 경로, 바이트 크기, SHA-256이 들어갑니다. 최상위 `hash`는 생성 시각을 제외한 파일 목록의 SHA-256이고 `date`는 UTC 생성 시각입니다.

패키지는 로컬에 생성됩니다. 예제의 `.sheet-encryptor-output/`은 Git 추적에서 제외됩니다.

## SheetUploader

`SheetUploader`는 `SheetEncryptor`가 생성한 패키지를 기존 버킷 또는 컨테이너에 올립니다. `version.txt`와 각 파일의 크기 및 SHA-256을 먼저 검증하고, `.dat` 파일과 `support.txt`를 업로드한 뒤 마지막에 `version.txt`를 올립니다. 기본 저장 경로는 `tables/<패키지 hash>/`이며, 마지막 인자로 `tables` 대신 사용할 접두 경로를 지정할 수 있습니다.

| 대상 | 필요한 CLI와 인증 |
|---|---|
| AWS S3 (`s3`) | AWS CLI v2와 AWS 자격 증명. 예제의 `AWS_PROFILE`은 선택 사항입니다. [AWS CLI 문서](https://docs.aws.amazon.com/cli/latest/reference/s3/cp.html) |
| Azure Blob Storage (`azure`) | Azure CLI와 `az login`으로 인증한 Blob 쓰기 권한. `AZURE_STORAGE_ACCOUNT`에 스토리지 계정 이름을 지정합니다. [Azure 인증 문서](https://learn.microsoft.com/en-us/azure/storage/blobs/authorize-data-operations-cli) |
| Cloudflare R2 (`r2`) | AWS CLI v2와 R2 액세스 키가 설정된 AWS 프로필 또는 환경 변수. `CLOUDFLARE_ACCOUNT_ID`에 R2 계정 ID를 지정합니다. [Cloudflare R2 CLI 문서](https://developers.cloudflare.com/r2/get-started/cli/) |

```bash
package=./.sheet-encryptor-output/release

AWS_PROFILE=production dotnet run --project SheetUploader/SheetUploader.csproj -- \
  s3 "$package" my-s3-bucket

AZURE_STORAGE_ACCOUNT=myaccount dotnet run --project SheetUploader/SheetUploader.csproj -- \
  azure "$package" my-container game/tables

AWS_PROFILE=r2 CLOUDFLARE_ACCOUNT_ID="$r2_account_id" \
  dotnet run --project SheetUploader/SheetUploader.csproj -- r2 "$package" my-r2-bucket
```

같은 패키지를 다시 실행하면 같은 경로로 업로드합니다. 업로드 중 파일 전송에 실패하면 즉시 중단하고 오류 코드를 반환합니다.

## 검증

외부 테스트 패키지 없이 파서와 다국어 출력을 검증합니다.

```bash
dotnet build SheetLoader/SheetLoader.csproj
dotnet run --project SheetLoader.Tests/SheetLoader.Tests.csproj
dotnet build SheetEncryptor/SheetEncryptor.csproj
dotnet build SheetUploader/SheetUploader.csproj
```
