# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

A .NET console tool (target `net9.0`) that reads configured Google Spreadsheets via the Sheets API (read-only scope). `Program.cs` handles configuration/authentication/downloads; `TableExporter.cs` parses and splits common/localized CSVs using ProjectH's `LocalizeString` convention. `SheetLoader.Tests` is a dependency-free console regression suite. C# style is defined in `CODING_CONVENTIONS.md` and enforced by `.editorconfig`.

## Commands

Run `./run.sh [-o <dir>]` from the repo root. It `cd`s into `SheetLoader/` (the inner project directory — paths in the code are relative to the working directory) and runs `dotnet run -- "$@"`.

- Output directory priority: `./run.sh --output <dir>` (or `-o`, relative to cwd) > `"output"` in `env/sheet.json` (relative to the config dir) > default `../Output` (relative to cwd, i.e. the repo root). Missing directories are created.
- First run opens a browser for Google OAuth consent; the token is cached in `token.json/` (a `FileDataStore` directory).
- Build: `dotnet build SheetLoader/SheetLoader.csproj`; tests: `dotnet run --project SheetLoader.Tests/SheetLoader.Tests.csproj`.

## Shared config (outside this repo)

`sheet.json`, `credentials.json` and `token.json/` live in the **parent repo's `env/` folder** (`word/env/`), not here, so other projects can reuse them. `FindConfigDir()` uses `$SHEET_CONFIG_DIR` if set, otherwise the nearest `env/` folder (cwd upward) containing `sheet.json`.

- `sheet.json`: `{ "spreadsheetIds": ["id1", "id2"], "output": "optional/dir" }` — tabs from all listed spreadsheets are written to the same output dir (a legacy single `"spreadsheetId"` string is also accepted). Tab names must be unique across spreadsheets; a duplicate throws.
- Optional `localizationSpreadsheetIds` lists separate translation workbooks. Each tab name is a language code; headers must be `key,value` or `LocalizeKey,LocalizeValue`. The same ID cannot be in both lists.
- `credentials.json` / `token.json/` are gitignored in the parent repo.

## How it works

- Each data tab becomes `<outputDir>/<tabTitle>.csv` with common columns. Localized columns are split into `<outputDir>/<language>/<tabTitle>.csv`, keeping the first retained column as the shared row key. Translation tabs are not exported themselves. `_support_.txt` contains a JSON array of language codes, including header-only language tabs. Missing/empty translations retain the key. UTF-8 without BOM, `\n` line endings, RFC 4180 quoting. Files are not automatically deleted.
- Tabs beginning with `#` are ignored. Duplicate translation/row keys and output paths fail before files are written; localized columns require at least one language tab.
- `ToTable` parsing rules (the sheet's conventions):
  - The first row is the header row. Header cells that are empty or start with `#` are dropped, so those columns are ignored; the CSV's first line is the remaining headers.
  - The optional second row is a type row if all retained cells are supported type names (`int`, `long`, `float`, `double`, `bool`, `string`, `LocalizeString`, or `array<T>`). It is metadata, not output data. Type names are case-insensitive.
  - `LocalizeString` marks a translation key. `array<LocalizeString>` translates comma-separated keys within each cell (trimming key whitespace); repeated array columns can each carry that type. Description rows must have `#` in column A.
  - Data rows whose first cell (column A) is empty or starts with `#` are skipped (`TrySkipRow`) — `#` in column A comments out a row. Because only column A is checked, a row with an empty column A is skipped even if other columns have data.
  - Empty/missing cells are written as empty fields so every row has the same columns.
  - All values are raw strings from the API, no type conversion.
  - A tab that is empty or has no data rows is skipped (no file written; a message is printed).


## Notes

- Older commits of this repo still contain `credentials.json` and the cached OAuth token; consider rotating them.
- This is the same sheet → data idea as `project/sync` in the parent personal workspace, but a standalone repo with its own git history.

## Coding conventions

Follow [CODING_CONVENTIONS.md](CODING_CONVENTIONS.md) for all C# source and tests. Imported code uses the same convention. Run `dotnet format whitespace SheetLoader/SheetLoader.csproj --no-restore --verify-no-changes` and `dotnet format whitespace SheetLoader.Tests/SheetLoader.Tests.csproj --no-restore --verify-no-changes` from this repository root before validation.
