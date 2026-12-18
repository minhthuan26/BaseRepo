namespace CommonLibs.Migrations;

/// <summary>
/// Đại diện cho một file script migration đã được đọc và chuẩn hóa checksum.
/// </summary>
public sealed record MigrationScript(
    int Version,
    string Name,
    string FileName,
    string Content,
    string Checksum);
