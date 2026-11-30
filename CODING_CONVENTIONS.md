# C# 코딩 컨벤션

SheetLoader의 모든 C# 코드는 Microsoft의 일반적인 C# 코딩 컨벤션을 사용합니다. 기존 코드나 외부에서 가져온 코드도 수정 시 같은 기준을 적용합니다. 편집기 설정은 각 저장소 루트의 `.editorconfig`를 사용합니다.

기준 문서:

- [Microsoft C# 코딩 컨벤션](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions)
- [Microsoft C# 식별자 명명 규칙](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names)

## 서식

- 들여쓰기는 공백 4칸이며 탭을 사용하지 않습니다.
- 형식·메서드·제어문 블록의 중괄호는 여는 괄호와 닫는 괄호를 각각 별도 줄에 쓰는 Allman 스타일을 사용합니다. 짧은 배열·컬렉션 초기화와 자동 프로퍼티는 한 줄로 쓸 수 있습니다.
- `if`, `else`, 반복문 등의 본문은 한 문장이더라도 중괄호를 사용합니다.
- 한 줄에는 문장 하나만 작성하고, 여러 지역 변수를 한 선언으로 묶지 않습니다.
- 접근 제한자는 명시합니다. 인터페이스 멤버, 명시적 인터페이스 구현, 정적 생성자 등 C# 문법에 따른 예외는 유지합니다.
- `using`은 파일 상단에 두고 `System` 네임스페이스를 먼저 정렬합니다. 사용하지 않는 `using`은 제거합니다.
- 짧고 명확한 메서드·프로퍼티는 식 본문(`=>`)을 사용할 수 있습니다.
- UTF-8(BOM 없음), LF 줄바꿈을 사용하고 줄 끝 공백을 제거합니다.

## 명명

| 대상 | 규칙 | 예시 |
| --- | --- | --- |
| 네임스페이스·타입·메서드·지역 함수·프로퍼티·공개 필드 | `PascalCase` | `TableData`, `ReadCsv`, `GetId` |
| 인터페이스 | `I` + `PascalCase` | `IDeserializeCallback` |
| 형식 매개변수 | `T` 또는 `T` + 설명 | `T`, `TTable`, `TSubKey` |
| 매개변수·지역 변수 | `camelCase` | `fileName`, `tableRows` |
| 비공개·내부 인스턴스 필드 | `_camelCase` | `_serializer`, `_csvFiles` |
| 비공개·내부 정적 필드 | `s_camelCase` | `s_memberNames` |
| 스레드별 정적 필드 | `t_camelCase` | `t_context` |
| 상수 | `PascalCase` | `DefaultOutputDirectory` |

`m_` 접두사와 헝가리안 표기법은 사용하지 않습니다. 의미를 드러내는 이름을 사용하며 단순 반복문의 인덱스에는 `i`, `j` 등을 허용합니다. Unity 생명주기 메서드와 외부 API를 재정의하는 멤버의 이름은 해당 계약을 유지합니다.

## 코드 및 외부 계약

- 기본 형식은 `string`, `int`, `bool` 등의 C# 키워드로 표기합니다.
- `var`는 우변이나 주변 문맥에서 형식이 명확할 때 사용합니다.
- 공개 API는 필드보다 프로퍼티를 우선 고려하되, 컨벤션 정리만을 위해 기존 API나 데이터 구조를 바꾸지 않습니다.
- 파일 이름은 주된 타입 이름과 맞추고, 부분 클래스는 `TableData.Definition.cs`와 같이 역할을 덧붙입니다.
- 기존 CSV 헤더·JSON 키·Unity 직렬화 필드 이름은 외부 데이터 계약입니다. 코드의 이름을 바꿀 때 문자열 계약을 함께 바꾸지 않습니다. Unity 직렬화 필드를 바꿔야 한다면 `FormerlySerializedAs`로 기존 데이터를 보존합니다.
- 서드파티 저작권·라이선스 고지를 보존합니다. Unity 생성 파일과 `Library`, `PackageCache`, `bin`, `obj` 등 생성·캐시 파일은 변경 대상에서 제외합니다.

## 적용 범위와 검증

`SheetLoader/**/*.cs`와 `SheetLoader.Tests/**/*.cs`의 모든 C# 소스에 적용합니다. 상위 Word 프로젝트와 동일한 규칙이며 이 저장소를 단독으로 사용할 때도 적용합니다.

저장소 루트에서 서식을 검사합니다.

```sh
dotnet format whitespace SheetLoader/SheetLoader.csproj --no-restore --verify-no-changes
dotnet format whitespace SheetLoader.Tests/SheetLoader.Tests.csproj --no-restore --verify-no-changes
```

식별자와 제어문은 `.editorconfig`의 명명 규칙 및 중괄호 규칙에 맞춰 확인합니다. 수정 후 `dotnet build SheetLoader/SheetLoader.csproj`와 `dotnet run --project SheetLoader.Tests/SheetLoader.Tests.csproj`를 실행합니다. 컨벤션 변경에 기능 변경을 섞지 않습니다.
