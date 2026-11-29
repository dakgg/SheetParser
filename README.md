# SheetLoader

Google 스프레드시트의 모든 탭을 읽어 탭마다 CSV 파일 하나로 저장하는 .NET 콘솔 도구입니다.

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
    "스프레드시트ID_1",
    "스프레드시트ID_2"
  ],
  "output": "../Output"
}
```

| 키 | 설명 |
|----|------|
| `spreadsheetIds` | 읽을 스프레드시트 ID 배열 (필수). 예전 형식의 `"spreadsheetId": "..."` 문자열 하나도 인식합니다. |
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
- **A열이 비었거나 `#`으로 시작하는 행은 건너뜁니다.** `#`을 A열에 써서 행을 주석 처리할 수 있습니다. A열만 검사하므로, A열이 비면 다른 열에 값이 있어도 그 행은 빠집니다.
- 빈 셀은 빈 값으로 저장되고, 모든 값은 문자열 그대로(형 변환 없음) 저장됩니다.
- 데이터 행이 없는 탭은 파일을 만들지 않습니다.

## 출력

- 탭마다 `<출력폴더>/<탭이름>.csv` 파일이 생깁니다. 파일명에 쓸 수 없는 문자는 `_`로 바뀝니다.
- UTF-8(BOM 없음), 줄바꿈은 `\n`이고, 쉼표·따옴표·줄바꿈이 있는 값은 따옴표로 감쌉니다.
- 여러 스프레드시트의 탭은 같은 폴더에 저장되므로 **탭 이름이 겹치면 오류**가 납니다.

예시 (`character` 탭):

```csv
id,value
1,a
2,b
```
