using System;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SheetLoader
{
    class Program
    {
        static string[] Scopes = { SheetsService.Scope.SpreadsheetsReadonly };
        static string ApplicationName = "Google Sheets API .NET Quickstart";

        static void Main(string[] args)
        {
            // Shared config (sheet.json, credentials.json, token.json/) lives in a parent directory
            var configDir = FindConfigDir();
            var spreadsheetIds = LoadSpreadsheetIds(Path.Combine(configDir, "sheet.json"));

            UserCredential credential;
            using (var stream = new FileStream(Path.Combine(configDir, "credentials.json"), FileMode.Open, FileAccess.Read))
            {
                string credPath = Path.Combine(configDir, "token.json");
                credential = GoogleWebAuthorizationBroker.AuthorizeAsync(
                    GoogleClientSecrets.FromStream(stream).Secrets,
                    Scopes,
                    "user",
                    CancellationToken.None,
                    new FileDataStore(credPath, true)).Result;
            }

            // Create Google Sheets API service.
            var service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName,
            });

            var tables = new Dictionary<string, List<List<string>>>();
            foreach (var spreadsheetId in spreadsheetIds)
            {
                var spreadsheet = service.Spreadsheets.Get(spreadsheetId).Execute();
                foreach (var sheet in spreadsheet.Sheets)
                {
                    var title = sheet.Properties.Title;
                    if (tables.ContainsKey(title))
                        throw new InvalidOperationException($"Duplicate tab name '{title}' (spreadsheet {spreadsheetId})");
                    var values = service.Spreadsheets.Values.Get(spreadsheetId, title).Execute().Values;
                    tables.Add(title, ToTable(values));
                }
            }

            // One CSV file per tab: <outputDir>/<tab>.csv
            var outputDir = Path.GetFullPath(ResolveOutputDir(args, configDir));
            Directory.CreateDirectory(outputDir);
            foreach (var kv in tables)
            {
                if (kv.Value == null)
                {
                    Console.WriteLine($"Skipped '{kv.Key}' (no data rows)");
                    continue;
                }
                var fileName = string.Concat(kv.Key.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".csv";
                var path = Path.Combine(outputDir, fileName);
                File.WriteAllText(path, ToCsv(kv.Value), new UTF8Encoding(false));
                Console.WriteLine($"Wrote {path}");
            }
        }

        // Output dir priority: --output/-o <dir> (relative to cwd) > "output" in sheet.json (relative to the
        // config dir) > ../Output (relative to cwd)
        static string ResolveOutputDir(string[] args, string configDir)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "--output" && args[i] != "-o") continue;
                if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} requires a path");
                return args[i + 1];
            }

            var configured = (string)JObject.Parse(File.ReadAllText(Path.Combine(configDir, "sheet.json")))["output"];
            if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured, configDir);

            return "../Output";
        }

        // sheet.json: { "spreadsheetIds": ["id1", "id2"] } (a single "spreadsheetId" string is also accepted)
        static List<string> LoadSpreadsheetIds(string path)
        {
            var json = JObject.Parse(File.ReadAllText(path));
            var ids = new List<string>();
            if (json["spreadsheetIds"] is JArray arr) ids.AddRange(arr.Select(t => (string)t));
            if (json["spreadsheetId"] != null) ids.Add((string)json["spreadsheetId"]);
            ids = ids.Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().ToList();
            if (ids.Count == 0) throw new InvalidDataException("sheet.json has no spreadsheetIds");
            return ids;
        }

        // Config dir: $SHEET_CONFIG_DIR if set, otherwise the nearest "env" folder (cwd upward) containing sheet.json
        static string FindConfigDir()
        {
            var env = Environment.GetEnvironmentVariable("SHEET_CONFIG_DIR");
            if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);

            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "env");
                if (File.Exists(Path.Combine(candidate, "sheet.json"))) return candidate;
            }
            throw new FileNotFoundException("env/sheet.json not found in any parent directory (or set SHEET_CONFIG_DIR)");
        }

        // First row = header (empty / '#' columns dropped); returns header + data rows, or null if no data rows.
        // Empty cells become empty strings so every row has the same columns.
        public static List<List<string>> ToTable(IList<IList<object>> data)
        {
            if (data == null || data.Count == 0) return null;

            var columns = new List<int>();
            var table = new List<List<string>> { new List<string>() };
            var rowIndex = 0;

            for (int i = 0; i < data[rowIndex].Count; i++)
            {
                var str = data[rowIndex][i]?.ToString();
                if (string.IsNullOrWhiteSpace(str) || str.StartsWith("#")) continue;
                columns.Add(i);
                table[0].Add(str);
            }

            rowIndex++;

            while (TrySkipRow(data, ref rowIndex))
            {
                var row = data[rowIndex];
                table.Add(columns.Select(c => c < row.Count ? row[c]?.ToString() ?? "" : "").ToList());
                rowIndex++;
            }

            return table.Count > 1 ? table : null;
        }

        public static string ToCsv(List<List<string>> table)
        {
            var sb = new StringBuilder();
            foreach (var row in table)
                sb.Append(string.Join(",", row.Select(Escape))).Append("\n");
            return sb.ToString();
        }

        static string Escape(string v) =>
            v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;

        public static bool TrySkipRow(IList<IList<object>> data, ref int index)
        {
            for (int i = index; i < data.Count; i++)
            {
                var row = data[i];
                var str = row.Count > 0 ? row[0]?.ToString() : null;
                if (string.IsNullOrWhiteSpace(str) || str.StartsWith("#")) continue;
                index = i;
                return true;
            }
            return false;
        }
    }
}
