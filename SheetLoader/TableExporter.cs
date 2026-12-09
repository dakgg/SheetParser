using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SheetLoader
{
    public static class TableExporter
    {
        private static readonly JsonSerializerOptions s_versionJson = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        };

        private sealed record ColumnInfo(string Name, string Type);
        private sealed record CsvInfo(string Path, int Size, string Hash);
        private sealed record SheetInfo(ColumnInfo[] Columns, int RowCount, CsvInfo File);

        private sealed class Table
        {
            public List<string> Headers = new List<string>();
            public List<string> Types = new List<string>();
            public List<List<string>> Rows = new List<List<string>>();
        }

        public static Dictionary<string, string> Build(
            IDictionary<string, IList<IList<object>>> sheets,
            IDictionary<string, IList<IList<object>>> localizationSheets)
        {
            var languages = new Dictionary<string, Dictionary<string, string>>();
            var langs = new SortedDictionary<string, SortedDictionary<string, CsvInfo>>(StringComparer.Ordinal);
            foreach (var sheet in localizationSheets)
            {
                if (sheet.Key.StartsWith("#"))
                {
                    continue;
                }

                ValidateLanguage(sheet.Key);
                var table = Parse(sheet.Value);
                if (table.Headers.Count != 2 ||
                    !(Matches(table.Headers, "key", "value") || Matches(table.Headers, "LocalizeKey", "LocalizeValue")))
                {
                    throw new InvalidDataException($"Language '{sheet.Key}' needs key/value or LocalizeKey/LocalizeValue columns");
                }

                var translations = new Dictionary<string, string>();
                foreach (var row in table.Rows)
                {
                    if (!translations.TryAdd(row[0], row[1]))
                    {
                        throw new InvalidDataException($"Duplicate translation key '{row[0]}' in '{sheet.Key}'");
                    }
                }
                languages.Add(sheet.Key, translations);
                langs.Add(sheet.Key, new SortedDictionary<string, CsvInfo>(StringComparer.Ordinal));
            }

            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sheetInfo = new SortedDictionary<string, SheetInfo>(StringComparer.Ordinal);
            foreach (var sheet in sheets)
            {
                if (sheet.Key.StartsWith("#"))
                {
                    continue;
                }

                var table = Parse(sheet.Value);
                if (table.Headers.Count == 0 || table.Rows.Count == 0)
                {
                    continue;
                }

                var localized = Enumerable.Range(0, table.Headers.Count)
                    .Where(c => IsLocalized(table.Types[c])).ToList();
                if (localized.Contains(0))
                {
                    throw new InvalidDataException($"First column of '{sheet.Key}' is the row key and cannot be localized");
                }

                if (localized.Count > 0 && languages.Count == 0)
                {
                    throw new InvalidDataException($"'{sheet.Key}' has localized columns but no localizationSpreadsheetIds/language tabs");
                }

                var fileName = FileName(sheet.Key) + ".csv";
                var common = Enumerable.Range(0, table.Headers.Count).Except(localized).ToList();
                var commonFile = AddCsv(files, fileName, Project(table, common));
                var schema = table.Headers.Select((header, index) => new ColumnInfo(header, table.Types[index])).ToArray();
                sheetInfo.Add(sheet.Key, new SheetInfo(schema, table.Rows.Count, commonFile));
                if (localized.Count == 0)
                {
                    continue;
                }

                var keys = new HashSet<string>();
                foreach (var row in table.Rows)
                {
                    if (string.IsNullOrWhiteSpace(row[0]) || !keys.Add(row[0]))
                    {
                        throw new InvalidDataException($"Empty or duplicate row key '{row[0]}' in '{sheet.Key}'");
                    }
                }
                var columns = new[] { 0 }.Concat(localized).ToList();
                foreach (var language in languages)
                {
                    var translated = Project(table, columns);
                    for (int r = 1; r < translated.Count; r++)
                    {
                        for (int c = 1; c < columns.Count; c++)
                        {
                            var value = translated[r][c];
                            translated[r][c] = table.Types[columns[c]] == "array<localizestring>"
                                ? string.Join(",", value.Split(',').Select(key => Translate(key.Trim(), language.Value)))
                                : Translate(value, language.Value);
                        }
                    }
                    var path = $"{language.Key}/{fileName}";
                    langs[language.Key].Add(sheet.Key, AddCsv(files, path, translated));
                }
            }
            if (languages.Count > 0)
            {
                AddFile(files, "_support_.txt", JsonSerializer.Serialize(languages.Keys.ToArray()));
            }

            var index = JsonSerializer.SerializeToUtf8Bytes(new
            {
                sheets = sheetInfo,
                langs,
            }, s_versionJson);
            AddFile(files, "_version_.txt", JsonSerializer.Serialize(new
            {
                date = DateTimeOffset.UtcNow,
                hash = GetHash(index),
                sheets = sheetInfo,
                langs,
            }, s_versionJson));
            return files;
        }

        private static bool Matches(List<string> headers, string key, string value) =>
            string.Equals(headers[0], key, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(headers[1], value, StringComparison.OrdinalIgnoreCase);

        private static string Translate(string key, Dictionary<string, string> translations) =>
            translations.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value) ? value : key;

        private static bool IsLocalized(string type) => type == "localizestring" || type == "array<localizestring>";

        private static bool IsType(string type)
        {
            if (type.StartsWith("array<") && type.EndsWith(">"))
            {
                type = type.Substring(6, type.Length - 7);
            }

            return new[] { "int", "long", "float", "double", "string", "bool", "localizestring" }.Contains(type);
        }

        private static string Cell(IList<object> row, int column) => column < row.Count ? row[column]?.ToString() ?? "" : "";

        private static Table Parse(IList<IList<object>> data)
        {
            var table = new Table();
            if (data == null || data.Count == 0)
            {
                return table;
            }

            var columns = new List<int>();
            for (int c = 0; c < data[0].Count; c++)
            {
                var header = Cell(data[0], c);
                if (string.IsNullOrWhiteSpace(header) || header.StartsWith("#"))
                {
                    continue;
                }

                columns.Add(c);
                table.Headers.Add(header);
            }
            if (columns.Count == 0)
            {
                return table;
            }

            var types = data.Count > 1
                ? columns.Select(c => Cell(data[1], c).Trim().ToLowerInvariant()).ToList()
                : new List<string>();
            var typed = types.Count > 0 && types.All(IsType);
            table.Types = typed ? types : columns.Select(c => "string").ToList();
            // A type row is metadata. Untyped legacy sheets still start data on row 2.
            for (int r = typed ? 2 : 1; r < data.Count; r++)
            {
                var first = Cell(data[r], 0);
                if (string.IsNullOrWhiteSpace(first) || first.StartsWith("#"))
                {
                    continue;
                }

                table.Rows.Add(columns.Select(c => Cell(data[r], c)).ToList());
            }
            return table;
        }

        private static List<List<string>> Project(Table table, List<int> columns)
        {
            var rows = new List<List<string>> { columns.Select(c => table.Headers[c]).ToList() };
            rows.AddRange(table.Rows.Select(row => columns.Select(c => row[c]).ToList()));
            return rows;
        }

        public static List<List<string>> ToTable(IList<IList<object>> data)
        {
            var table = Parse(data);
            return table.Rows.Count == 0 ? null : Project(table, Enumerable.Range(0, table.Headers.Count).ToList());
        }

        public static string ToCsv(List<List<string>> table)
        {
            var text = new StringBuilder();
            foreach (var row in table)
            {
                text.Append(string.Join(",", row.Select(Escape))).Append('\n');
            }

            return text.ToString();
        }

        private static string Escape(string value) => value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

        private static string FileName(string title) => string.Concat(title.Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c));

        private static void ValidateLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language) || language == "." || language == ".." || FileName(language) != language)
            {
                throw new InvalidDataException($"Invalid language tab name '{language}'");
            }
        }

        private static CsvInfo AddCsv(Dictionary<string, string> files, string path, List<List<string>> rows)
        {
            var csv = ToCsv(rows);
            AddFile(files, path.Replace('/', Path.DirectorySeparatorChar), csv);
            var bytes = Encoding.UTF8.GetBytes(csv);
            return new CsvInfo(path, bytes.Length, GetHash(bytes));
        }

        private static string GetHash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

        private static void AddFile(Dictionary<string, string> files, string path, string content)
        {
            if (!files.TryAdd(path, content))
            {
                throw new InvalidDataException($"Duplicate output path '{path}'");
            }
        }
    }
}
