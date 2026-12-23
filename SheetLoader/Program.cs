using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Google.Apis.Auth.OAuth2;

using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Util.Store;

using Newtonsoft.Json.Linq;

namespace SheetLoader
{
    internal class Program
    {
        private static string[] s_scopes = { SheetsService.Scope.SpreadsheetsReadonly };
        private static string s_applicationName = "Google Sheets API .NET Quickstart";

        private static int Main(string[] args)
        {
            // Shared config (sheet.json, credentials.json, token.json/) lives in a parent directory
            var configDir = FindConfigDir();
            var configPath = Path.Combine(configDir, "sheet.json");
            var spreadsheetIds = LoadSpreadsheetIds(configPath);
            var localizationIds = LoadSpreadsheetIds(configPath, true);
            if (spreadsheetIds.Intersect(localizationIds).Any())
            {
                throw new InvalidDataException("A spreadsheet cannot be both data and localization");
            }

            UserCredential credential;
            using (var stream = new FileStream(Path.Combine(configDir, "credentials.json"), FileMode.Open, FileAccess.Read))
            {
                string credPath = Path.Combine(configDir, "token.json");
                credential = GoogleWebAuthorizationBroker.AuthorizeAsync(
                    GoogleClientSecrets.FromStream(stream).Secrets,
                    s_scopes,
                    "user",
                    CancellationToken.None,
                    new FileDataStore(credPath, true)).Result;
            }

            // Create Google Sheets API service.
            var service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = s_applicationName,
            });

            var tables = new Dictionary<string, IList<IList<object>>>();
            var languages = new Dictionary<string, IList<IList<object>>>();
            foreach (var spreadsheetId in spreadsheetIds)
            {
                LoadTabs(service, spreadsheetId, tables);
            }
            foreach (var spreadsheetId in localizationIds)
            {
                LoadTabs(service, spreadsheetId, languages);
            }

            // Validate and build everything before writing any output.
            Dictionary<string, string> files;
            try
            {
                files = TableExporter.Build(tables, languages, args.Contains("--strict"));
            }
            catch (InvalidDataException error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }

            var outputDir = Path.GetFullPath(ResolveOutputDir(args, configDir));
            foreach (var file in files)
            {
                var path = Path.Combine(outputDir, file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, file.Value, new UTF8Encoding(false));
                Console.WriteLine($"Wrote {path}");
            }
            return 0;
        }

        private static void LoadTabs(SheetsService service, string spreadsheetId, Dictionary<string, IList<IList<object>>> tabs)
        {
            var spreadsheet = service.Spreadsheets.Get(spreadsheetId).Execute();
            foreach (var sheet in spreadsheet.Sheets)
            {
                var title = sheet.Properties.Title;
                if (title.StartsWith("#"))
                {
                    continue;
                }

                if (tabs.ContainsKey(title))
                {
                    throw new InvalidOperationException($"Duplicate tab name '{title}' (spreadsheet {spreadsheetId})");
                }

                var range = "'" + title.Replace("'", "''") + "'";
                tabs.Add(title, service.Spreadsheets.Values.Get(spreadsheetId, range).Execute().Values);
            }
        }

        // Output dir priority: --output/-o <dir> (relative to cwd) > "output" in sheet.json (relative to the
        // config dir) > ../Output (relative to cwd)
        private static string ResolveOutputDir(string[] args, string configDir)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "--output" && args[i] != "-o")
                {
                    continue;
                }

                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException($"{args[i]} requires a path");
                }

                return args[i + 1];
            }

            var configured = (string)JObject.Parse(File.ReadAllText(Path.Combine(configDir, "sheet.json")))["output"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return Path.GetFullPath(configured, configDir);
            }

            return "../Output";
        }

        // sheet.json: { "spreadsheetIds": ["id1", "id2"] } (a single "spreadsheetId" string is also accepted)
        private static List<string> LoadSpreadsheetIds(string path, bool localization = false)
        {
            var json = JObject.Parse(File.ReadAllText(path));
            var ids = new List<string>();
            var key = localization ? "localizationSpreadsheetIds" : "spreadsheetIds";
            if (json[key] is JArray arr)
            {
                ids.AddRange(arr.Select(t => (string)t));
            }

            if (!localization && json["spreadsheetId"] != null)
            {
                ids.Add((string)json["spreadsheetId"]);
            }

            ids = ids.Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().ToList();
            if (!localization && ids.Count == 0)
            {
                throw new InvalidDataException("sheet.json has no spreadsheetIds");
            }

            return ids;
        }

        // Config dir: $SHEET_CONFIG_DIR if set, otherwise the nearest "env" folder (cwd upward) containing sheet.json
        private static string FindConfigDir()
        {
            var env = Environment.GetEnvironmentVariable("SHEET_CONFIG_DIR");
            if (!string.IsNullOrEmpty(env))
            {
                return Path.GetFullPath(env);
            }

            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "env");
                if (File.Exists(Path.Combine(candidate, "sheet.json")))
                {
                    return candidate;
                }
            }
            throw new FileNotFoundException("env/sheet.json not found in any parent directory (or set SHEET_CONFIG_DIR)");
        }

    }
}
