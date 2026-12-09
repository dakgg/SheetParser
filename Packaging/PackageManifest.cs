using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SheetPackaging
{
    internal sealed record PackageFile(string Path, int Size, string Hash);

    internal sealed record PackageIndex(
        IReadOnlyDictionary<string, PackageFile> Sheets,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, PackageFile>> Langs,
        PackageFile Support);

    internal sealed record PackageManifest(
        DateTimeOffset Date,
        string Hash,
        IReadOnlyDictionary<string, PackageFile> Sheets,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, PackageFile>> Langs,
        PackageFile Support)
    {
        public const string FileName = "version.txt";
        public const string SupportFileName = "support.txt";

        private static readonly JsonSerializerOptions s_jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static JsonSerializerOptions JsonOptions => s_jsonOptions;

        public static string GetIndexHash(PackageIndex index) =>
            Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(index, JsonOptions)));
    }
}
