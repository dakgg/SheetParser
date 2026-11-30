# Repository guidelines

All C# code and tests follow [CODING_CONVENTIONS.md](CODING_CONVENTIONS.md) and `.editorconfig`, including imported source. Use the same C# convention as the parent Word project. Preserve CSV/JSON contracts and Google authentication behavior when formatting or renaming code.

Run `dotnet format whitespace SheetLoader/SheetLoader.csproj --no-restore --verify-no-changes` and `dotnet format whitespace SheetLoader.Tests/SheetLoader.Tests.csproj --no-restore --verify-no-changes`, `dotnet build SheetLoader/SheetLoader.csproj`, and `dotnet run --project SheetLoader.Tests/SheetLoader.Tests.csproj` from this repository root after changes.
