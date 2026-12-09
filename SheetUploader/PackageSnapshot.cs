using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using SheetPackaging;

namespace SheetUploader
{
    internal sealed class PackageSnapshot : IDisposable
    {
        private const string JsonContentType = "application/json";
        private const string DataContentType = "application/octet-stream";

        private readonly DirectoryInfo _staging = Directory.CreateTempSubdirectory("sheet-uploader-");
        private readonly List<UploadFile> _files = new List<UploadFile>();
        private readonly HashSet<string> _paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public sealed record UploadFile(string LocalPath, string RelativePath, string ContentType);

        public string Hash
        {
            get;
        }

        public IReadOnlyList<UploadFile> Files => _files;

        public PackageSnapshot(string root)
        {
            try
            {
                var manifestBytes = File.ReadAllBytes(GetSourceFile(root, PackageManifest.FileName));
                var manifest = JsonSerializer.Deserialize<PackageManifest>(manifestBytes, PackageManifest.JsonOptions);
                if (manifest?.Sheets == null || manifest.Langs == null)
                {
                    throw new InvalidDataException("version.txt must contain sheets and langs.");
                }

                Hash = PackageManifest.GetIndexHash(new PackageIndex(manifest.Sheets, manifest.Langs, manifest.Support));
                if (manifest.Hash != Hash)
                {
                    throw new InvalidDataException("version.txt does not match the package index hash.");
                }

                AddTables(root, manifest.Sheets, null);
                foreach (var language in manifest.Langs)
                {
                    ValidateSegment(language.Key);
                    AddTables(root, language.Value, language.Key);
                }

                if (manifest.Support != null)
                {
                    AddFile(root, PackageManifest.SupportFileName, manifest.Support, JsonContentType);
                }

                var manifestPath = Path.Combine(_staging.FullName, PackageManifest.FileName);
                File.WriteAllBytes(manifestPath, manifestBytes);
                _files.Add(new UploadFile(manifestPath, PackageManifest.FileName, JsonContentType));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose() => _staging.Delete(recursive: true);

        public static void ValidateSegment(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.Contains('/') || name.Contains('\\') ||
                name.Contains(':') || name.Any(char.IsControl) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidDataException($"Invalid package path segment: {name}");
            }
        }

        private void AddTables(string root, IReadOnlyDictionary<string, PackageFile> tables, string language)
        {
            if (tables == null)
            {
                throw new InvalidDataException($"version.txt must contain a table list for {language}.");
            }

            foreach (var table in tables)
            {
                ValidateSegment(table.Key);
                var path = language == null ? $"{table.Key}.dat" : $"{language}/{table.Key}.dat";
                AddFile(root, path, table.Value, DataContentType);
            }
        }

        private void AddFile(string root, string path, PackageFile entry, string contentType)
        {
            if (entry?.Path != path || !_paths.Add(path))
            {
                throw new InvalidDataException($"Unexpected or duplicate path in version.txt: {path}");
            }

            var snapshot = Path.Combine(_staging.FullName, path);
            Directory.CreateDirectory(Path.GetDirectoryName(snapshot));
            File.Copy(GetSourceFile(root, path), snapshot);
            using var file = File.OpenRead(snapshot);
            if (file.Length != entry.Size || Convert.ToHexStringLower(SHA256.HashData(file)) != entry.Hash)
            {
                throw new InvalidDataException($"File does not match version.txt: {path}");
            }

            _files.Add(new UploadFile(snapshot, path, contentType));
        }

        private static string GetSourceFile(string root, string relativePath)
        {
            var path = root;
            foreach (var segment in relativePath.Split('/'))
            {
                path = Path.Combine(path, segment);
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException($"Package files must not be symbolic links: {relativePath}");
                }
            }

            return path;
        }
    }
}
