using CommonLibs.Utils;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CommonLibs.Migrations;

/// <summary>
/// Đọc và kiểm tra hợp lệ các file migration trong thư mục Migrations/.
/// </summary>
public static partial class MigrationScriptLoader
{
    [GeneratedRegex(@"^V(\d{3})__([a-z0-9_]+)\.sql$", RegexOptions.CultureInvariant)]
    private static partial Regex FileNameRegex();

    public static IReadOnlyList<MigrationScript> Load(string migrationsDirectory)
    {
        if (string.IsNullOrWhiteSpace(migrationsDirectory) || !Directory.Exists(migrationsDirectory))
        {
            return Array.Empty<MigrationScript>();
        }

        string[] files = Directory.GetFiles(migrationsDirectory, "*.sql", SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
            return Array.Empty<MigrationScript>();
        }

        var scripts = new List<MigrationScript>(files.Length);
        var seenVersions = new Dictionary<int, string>();

        foreach (string filePath in files)
        {
            string fileName = Path.GetFileName(filePath);
            Match match = FileNameRegex().Match(fileName);
            if (!match.Success)
            {
                throw new AppException(
                    $"[Migration_Loader_Load-01] Invalid migration file name '{fileName}'. Expected pattern 'V###__slug.sql' (lowercase snake_case).",
                    HttpStatusCode.InternalServerError);
            }

            int version = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            string name = match.Groups[2].Value;

            if (seenVersions.TryGetValue(version, out string? existingFileName))
            {
                throw new AppException(
                    $"[Migration_Loader_Load-02] Duplicate migration version V{version:D3}: '{existingFileName}' and '{fileName}'.",
                    HttpStatusCode.InternalServerError);
            }

            seenVersions[version] = fileName;

            string rawContent = File.ReadAllText(filePath, Encoding.UTF8);
            // Bỏ BOM và chuẩn hóa CRLF -> LF để checksum không lệch giữa các hệ điều hành / cấu hình git autocrlf
            string normalizedContent = rawContent
                .TrimStart('\uFEFF')
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal);

            string checksum = ComputeSha256Hex(normalizedContent);

            scripts.Add(new MigrationScript(version, name, fileName, normalizedContent, checksum));
        }

        scripts.Sort((a, b) => a.Version.CompareTo(b.Version));
        return scripts;
    }

    private static string ComputeSha256Hex(string content)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
