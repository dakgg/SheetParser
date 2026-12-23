using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SheetLoader
{
    public static class TableExporter
    {
        private sealed class Table
        {
            public List<string> Headers = new List<string>();
            public List<string> Types = new List<string>();
            public List<List<string>> Rows = new List<List<string>>();
        }

        public static Dictionary<string, string> Build(
            IDictionary<string, IList<IList<object>>> sheets,
            IDictionary<string, IList<IList<object>>> localizationSheets) =>
            Build(sheets, localizationSheets, strict: false);

        public static Dictionary<string, string> Build(
            IDictionary<string, IList<IList<object>>> sheets,
            IDictionary<string, IList<IList<object>>> localizationSheets,
            bool strict)
        {
            var languages = new Dictionary<string, Dictionary<string, string>>();
            foreach (var sheet in localizationSheets)
            {
                if (sheet.Key.StartsWith("#"))
                {
                    continue;
                }

                ValidateLanguage(sheet.Key);
                var table = Parse(sheet.Value, sheet.Key, strict, requireTypes: false);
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
            }

            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sheet in sheets)
            {
                if (sheet.Key.StartsWith("#"))
                {
                    continue;
                }

                var table = Parse(sheet.Value, sheet.Key, strict, requireTypes: strict);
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
                AddFile(files, fileName, ToCsv(Project(table, common)));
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
                    AddFile(files, Path.Combine(language.Key, fileName), ToCsv(translated));
                }
            }
            if (languages.Count > 0)
            {
                AddFile(files, "support.txt", JsonSerializer.Serialize(languages.Keys.ToArray()));
            }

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

        private static Table Parse(IList<IList<object>> data, string sheetName, bool strict, bool requireTypes)
        {
            var table = new Table();
            if (data == null || data.Count == 0)
            {
                return table;
            }

            var columns = new List<int>();
            var headerPositions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < data[0].Count; c++)
            {
                var header = Cell(data[0], c);
                if (string.IsNullOrWhiteSpace(header) || header.StartsWith("#"))
                {
                    continue;
                }

                if (strict && !headerPositions.TryAdd(header.Trim(), c))
                {
                    throw new InvalidDataException(
                        $"{Address(sheetName, 0, c)}: duplicate header '{header}' first declared at {Address(sheetName, 0, headerPositions[header.Trim()])}.");
                }

                columns.Add(c);
                table.Headers.Add(header);
            }
            if (columns.Count == 0 && !strict)
            {
                return table;
            }

            var types = data.Count > 1
                ? columns.Select(c => Cell(data[1], c).Trim().ToLowerInvariant()).ToList()
                : new List<string>();
            var typed = types.Count > 0 && types.All(IsType);
            if (requireTypes && !typed)
            {
                for (int c = 0; c < columns.Count; c++)
                {
                    if (c >= types.Count || !IsType(types[c]))
                    {
                        throw new InvalidDataException(
                            $"{Address(sheetName, 1, columns[c])}: '{table.Headers[c]}' needs a supported type in row 2.");
                    }
                }
            }

            table.Types = typed ? types : columns.Select(c => "string").ToList();
            if (strict && typed)
            {
                ValidateColumns(data, sheetName, 1);
            }

            // A type row is metadata. Untyped legacy sheets still start data on row 2.
            for (int r = typed ? 2 : 1; r < data.Count; r++)
            {
                var first = Cell(data[r], 0);
                if (first.StartsWith("#"))
                {
                    continue;
                }

                if (strict)
                {
                    ValidateColumns(data, sheetName, r);
                }

                if (string.IsNullOrWhiteSpace(first))
                {
                    continue;
                }

                var row = columns.Select(c => Cell(data[r], c)).ToList();
                if (strict && typed)
                {
                    for (int c = 0; c < row.Count; c++)
                    {
                        if (row[c].Length > 0 && !MatchesType(row[c], types[c]))
                        {
                            throw new InvalidDataException(
                                $"{Address(sheetName, r, columns[c])}: '{table.Headers[c]}' expects a value of type {types[c]}.");
                        }
                    }
                }

                table.Rows.Add(row);
            }
            return table;
        }

        private static void ValidateColumns(IList<IList<object>> data, string sheetName, int row)
        {
            for (int c = 0; c < data[row].Count; c++)
            {
                if (Cell(data[row], c).Length > 0 && string.IsNullOrWhiteSpace(Cell(data[0], c)))
                {
                    throw new InvalidDataException(
                        $"{Address(sheetName, row, c)}: value has no column header at {Address(sheetName, 0, c)}.");
                }
            }
        }

        private static bool MatchesType(string value, string type)
        {
            if (type.StartsWith("array<"))
            {
                var elementType = type.Substring(6, type.Length - 7);
                return value.Split(',').All(element => MatchesType(element.Trim(), elementType));
            }

            return type switch
            {
                "int" => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
                "long" => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
                "float" => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var single)
                    && float.IsFinite(single),
                "double" => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var real)
                    && double.IsFinite(real),
                "bool" => bool.TryParse(value, out _),
                "string" or "localizestring" => true,
                _ => false,
            };
        }

        private static string Address(string sheetName, int row, int column)
        {
            var letters = new StringBuilder();
            for (int number = column + 1; number > 0; number = (number - 1) / 26)
            {
                letters.Insert(0, (char)('A' + (number - 1) % 26));
            }

            return $"{sheetName}!{letters}{row + 1}";
        }

        private static List<List<string>> Project(Table table, List<int> columns)
        {
            var rows = new List<List<string>> { columns.Select(c => table.Headers[c]).ToList() };
            rows.AddRange(table.Rows.Select(row => columns.Select(c => row[c]).ToList()));
            return rows;
        }

        public static List<List<string>> ToTable(IList<IList<object>> data)
        {
            var table = Parse(data, "", strict: false, requireTypes: false);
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

        private static void AddFile(Dictionary<string, string> files, string path, string content)
        {
            if (!files.TryAdd(path, content))
            {
                throw new InvalidDataException($"Duplicate output path '{path}'");
            }
        }
    }
}
