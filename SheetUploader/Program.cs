using System;
using System.IO;
using System.Text.Json;
using SheetPackaging;

namespace SheetUploader
{
    internal static class Program
    {
        private const string Usage = "Usage: SheetUploader <s3|azure|r2> <package-directory> <bucket-or-container> [prefix]";

        private static int Main(string[] args)
        {
            if (args is ["--help"] or ["-h"])
            {
                Console.WriteLine(Usage);
                return 0;
            }

            if (args.Length is < 3 or > 4)
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }

            try
            {
                var destination = StorageDestination.Create(args[0], args[2]);
                var prefix = args.Length == 4 ? args[3].Trim('/') : "tables";
                foreach (var segment in prefix.Split('/'))
                {
                    PackageSnapshot.ValidateSegment(segment);
                }

                using var package = new PackageSnapshot(Path.GetFullPath(args[1]));
                var release = $"{prefix}/{package.Hash}";
                foreach (var file in package.Files)
                {
                    destination.Upload(file.LocalPath, $"{release}/{file.RelativePath}", file.ContentType);
                }

                Console.WriteLine($"Published {destination.Name}/{release}/{PackageManifest.FileName}");
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }
    }
}
