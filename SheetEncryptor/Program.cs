using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using SheetPackaging;

namespace SheetEncryptor
{
    internal static class Program
    {
        private const string Usage = "Usage: SheetEncryptor <csv-directory> <package-directory>";

        private static readonly EnumerationOptions s_enumeration = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
        };

        private static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }

            try
            {
                var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[0]));
                var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[1]));
                if (!Directory.Exists(source))
                {
                    throw new DirectoryNotFoundException($"CSV directory does not exist: {source}");
                }

                if (IsWithin(target, source) || Directory.Exists(target) || File.Exists(target))
                {
                    throw new ArgumentException("The package directory must be a new directory outside the CSV directory.");
                }

                var encryption = new CsvEncryption();
                var index = BuildPackage(source, target, encryption);
                Console.WriteLine($"Wrote {index.Sheets.Count} common and {index.Langs.Values.Sum(files => files.Count)} localized tables to {target}");
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        private static PackageIndex BuildPackage(string source, string target, CsvEncryption encryption)
        {
            var staging = Path.Combine(Path.GetDirectoryName(target), $".sheet-encryptor-{Guid.NewGuid():N}");
            Directory.CreateDirectory(staging);
            try
            {
                var sheets = WriteTables(source, staging, null, encryption);
                var langs = new SortedDictionary<string, IReadOnlyDictionary<string, PackageFile>>(StringComparer.Ordinal);
                var languageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var directory in Directory.EnumerateDirectories(source, "*", s_enumeration))
                {
                    var lang = Path.GetFileName(directory);
                    var tables = WriteTables(directory, staging, lang, encryption);
                    if (tables.Count > 0)
                    {
                        if (!languageNames.Add(lang))
                        {
                            throw new InvalidDataException($"Duplicate language directory: {lang}");
                        }

                        langs.Add(lang, tables);
                    }
                }

                var support = CopySupportFile(source, staging, langs);
                var index = new PackageIndex(sheets, langs, support);
                var manifest = new PackageManifest(DateTimeOffset.UtcNow, PackageManifest.GetIndexHash(index), sheets, langs, support);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, PackageManifest.JsonOptions);
                File.WriteAllBytes(Path.Combine(staging, PackageManifest.FileName), bytes);
                Directory.Move(staging, target);
                return index;
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, recursive: true);
                }
            }
        }

        private static SortedDictionary<string, PackageFile> WriteTables(string source, string staging, string lang, CsvEncryption encryption)
        {
            var tables = new SortedDictionary<string, PackageFile>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(source, "*", s_enumeration))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (!Path.GetExtension(file).Equals(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!names.Add(name))
                {
                    throw new InvalidDataException($"Duplicate table name in {source}: {name}");
                }

                var path = lang == null ? $"{name}.dat" : $"{lang}/{name}.dat";
                tables.Add(name, WriteFile(staging, path, encryption.Encrypt(File.ReadAllBytes(file))));
            }

            return tables;
        }

        private static PackageFile CopySupportFile(string source, string staging,
            SortedDictionary<string, IReadOnlyDictionary<string, PackageFile>> langs)
        {
            var file = Path.Combine(source, PackageManifest.SupportFileName);
            if (!File.Exists(file))
            {
                return null;
            }

            var bytes = File.ReadAllBytes(file);
            var languages = JsonSerializer.Deserialize<string[]>(bytes);
            if (languages == null || languages.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException($"{PackageManifest.SupportFileName} must contain an array of language codes.");
            }

            foreach (var lang in languages)
            {
                langs.TryAdd(lang, new SortedDictionary<string, PackageFile>(StringComparer.Ordinal));
            }

            return WriteFile(staging, PackageManifest.SupportFileName, bytes);
        }

        private static PackageFile WriteFile(string directory, string relativePath, byte[] bytes)
        {
            var path = Path.Combine(directory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            stream.Write(bytes);
            return new PackageFile(relativePath, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }

        private static bool IsWithin(string target, string source) =>
            target.Equals(source, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(Path.EndsInDirectorySeparator(source) ? source : source + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }
}
