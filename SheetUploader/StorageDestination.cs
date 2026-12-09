using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace SheetUploader
{
    internal sealed class StorageDestination
    {
        private readonly string _provider;
        private readonly string _account;

        public string Name
        {
            get;
        }

        private StorageDestination(string provider, string name, string account)
        {
            _provider = provider;
            Name = name;
            _account = account;
        }

        public static StorageDestination Create(string provider, string name)
        {
            if (name.Length is < 3 or > 63 || !IsNameCharacter(name[0]) || !IsNameCharacter(name[^1]) ||
                !name.All(character => IsNameCharacter(character) || character is '.' or '-'))
            {
                throw new ArgumentException("Invalid bucket or container name.");
            }

            return provider switch
            {
                "s3" => new StorageDestination(provider, name, null),
                "azure" => new StorageDestination(provider, name, ReadAccount("AZURE_STORAGE_ACCOUNT", 3, 24, IsNameCharacter)),
                "r2" => new StorageDestination(provider, name, ReadAccount("CLOUDFLARE_ACCOUNT_ID", 32, 32, Uri.IsHexDigit)),
                _ => throw new ArgumentException("Choose s3, azure, or r2 as the storage provider."),
            };
        }

        public void Upload(string localPath, string key, string contentType)
        {
            var command = _provider == "azure" ? "az" : "aws";
            var args = _provider == "azure" ? AzureArguments(localPath, key, contentType) : S3Arguments(localPath, key, contentType);
            var startInfo = new ProcessStartInfo(command)
            {
                UseShellExecute = false,
            };
            if (_provider == "r2")
            {
                startInfo.Environment["AWS_REQUEST_CHECKSUM_CALCULATION"] = "when_required";
                startInfo.Environment["AWS_RESPONSE_CHECKSUM_VALIDATION"] = "when_required";
            }

            foreach (var argument in args)
            {
                startInfo.ArgumentList.Add(argument);
            }

            Process process;
            try
            {
                process = Process.Start(startInfo);
            }
            catch (Win32Exception ex)
            {
                throw new IOException($"Could not run {command}. Make sure the provider CLI is executable on PATH. {ex.Message}", ex);
            }

            using (process)
            {
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new IOException($"{command} failed to upload {key} (exit code {process.ExitCode}).");
                }
            }
        }

        private string[] AzureArguments(string localPath, string key, string contentType) =>
        [
            "storage", "blob", "upload", "--auth-mode", "login", "--account-name", _account,
            "--container-name", Name, "--file", localPath, $"--name={key}", "--content-type", contentType,
            "--overwrite", "true", "--no-progress", "--only-show-errors", "--output", "none",
        ];

        private string[] S3Arguments(string localPath, string key, string contentType)
        {
            string[] args =
            [
                "s3", "cp", localPath, $"s3://{Name}/{key}", "--content-type", contentType,
                "--only-show-errors", "--no-cli-pager",
            ];
            return _provider == "r2"
                ? [.. args, "--region", "auto", "--endpoint-url", $"https://{_account}.r2.cloudflarestorage.com"]
                : args;
        }

        private static string ReadAccount(string variable, int min, int max, Func<char, bool> isValid)
        {
            var account = Environment.GetEnvironmentVariable(variable);
            if (account == null || account.Length < min || account.Length > max || !account.All(isValid))
            {
                throw new ArgumentException($"Set {variable} to a valid account identifier.");
            }

            return account;
        }

        private static bool IsNameCharacter(char character) => character is >= 'a' and <= 'z' or >= '0' and <= '9';
    }
}
