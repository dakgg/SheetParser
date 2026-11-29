# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

A single-file .NET console tool (`SheetLoader/Program.cs`, target `net9.0`) that reads every tab of the configured Google Spreadsheet(s) via the Sheets API (read-only scope) and writes one CSV file per tab into an output directory (default `Output/` in the repo root). There are no tests or lint config.

## Commands

Run `./run.sh [-o <dir>]` from the repo root. It `cd`s into `SheetLoader/` (the inner project directory — paths in the code are relative to the working directory) and runs `dotnet run -- "$@"`.

- Output directory priority: `./run.sh --output <dir>` (or `-o`, relative to cwd) > `"output"` in `env/sheet.json` (relative to the config dir) > default `../Output` (relative to cwd, i.e. the repo root). Missing directories are created.
- First run opens a browser for Google OAuth consent; the token is cached in `token.json/` (a `FileDataStore` directory).

## Shared config (outside this repo)

`sheet.json`, `credentials.json` and `token.json/` live in the **parent repo's `env/` folder** (`word/env/`), not here, so other projects can reuse them. `FindConfigDir()` uses `$SHEET_CONFIG_DIR` if set, otherwise the nearest `env/` folder (cwd upward) containing `sheet.json`.

- `sheet.json`: `{ "spreadsheetIds": ["id1", "id2"], "output": "optional/dir" }` — tabs from all listed spreadsheets are written to the same output dir (a legacy single `"spreadsheetId"` string is also accepted). Tab names must be unique across spreadsheets; a duplicate throws.
- `credentials.json` / `token.json/` are gitignored in the parent repo.

## How it works

- Each tab becomes `<outputDir>/<tabTitle>.csv` (invalid filename chars in the title become `_`). UTF-8 without BOM, `\n` line endings, RFC 4180 quoting.
- `ToTable` parsing rules (the sheet's conventions):
  - The first row is the header row. Header cells that are empty or start with `#` are dropped, so those columns are ignored; the CSV's first line is the remaining headers.
  - Data rows whose first cell (column A) is empty or starts with `#` are skipped (`TrySkipRow`) — `#` in column A comments out a row. Because only column A is checked, a row with an empty column A is skipped even if other columns have data.
  - Empty/missing cells are written as empty fields so every row has the same columns.
  - All values are raw strings from the API, no type conversion.
  - A tab that is empty or has no data rows is skipped (no file written; a message is printed).


## Notes

- Older commits of this repo still contain `credentials.json` and the cached OAuth token; consider rotating them.
- This is the same sheet → data idea as `project/sync` in the parent personal workspace, but a standalone repo with its own git history.
