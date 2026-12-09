using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace SheetEncryptor
{
    internal sealed class CsvEncryption
    {
        private readonly byte[] _key = ReadHex("SHEET_CSV_AES_KEY");
        private readonly byte[] _iv = ReadHex("SHEET_CSV_AES_IV");

        public byte[] Encrypt(byte[] csv)
        {
            var base64Csv = Encoding.ASCII.GetBytes(Convert.ToBase64String(csv));
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                gzip.Write(base64Csv);
            }

            var compressed = output.ToArray();
            // Match ProjectH's platform-independent gzip OS field.
            compressed[9] = 0xFF;
            var plaintext = Encoding.ASCII.GetBytes(Convert.ToBase64String(compressed));
            using var aes = Aes.Create();
            aes.Key = _key;
            var ciphertext = aes.EncryptCbc(plaintext, _iv, PaddingMode.PKCS7);
            return Encoding.ASCII.GetBytes(Convert.ToBase64String(ciphertext));
        }

        private static byte[] ReadHex(string variable)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            var bytes = new byte[16];
            if (value?.Length != 32 || Convert.FromHexString(value.AsSpan(), bytes, out _, out _) != OperationStatus.Done)
            {
                throw new ArgumentException($"{variable} must contain 32 hexadecimal characters.");
            }

            return bytes;
        }
    }
}
